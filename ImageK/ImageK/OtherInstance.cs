using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using ImageK.IO;

namespace ImageK
{
    /*
     * This class tries to contact another instance on the same machine, started
     * by the current user. If such an instance is found, the arguments are
     * sent to that instance. If no such an instance is found, listen for clients.
     */
    public class OtherInstance
    {
        private const string DELIMETER = "~!~"; // Separates macro name and argument
        private const string OPTIONS = "prefs.options";
        private const int RUN_SOCKET_LISTENER = 1 << 22;

        private static readonly object SyncLock = new object();
        private static TcpListener? listener;
        private static Thread? serverThread;
        private static volatile bool serverRunning;
        private static string? serverToken;
        private static int serverBoundPort;
        private static string? activeStubPath;

        public interface ImageJInstance
        {
            void sendArgument(string arg);
        }

        internal class Implementation : ImageJInstance
        {
            internal int counter = 0;

            public void sendArgument(string cmd)
            {
                dispatchCommand(cmd);
            }
        }

        internal static string? dispatchCommand(string cmd)
        {
            if (cmd == null) return null;
            if (IJ.debugMode) IJ.log("SocketServer.sendArgument: \"" + cmd + "\"");
            if (cmd.StartsWith("open ", StringComparison.Ordinal))
            {
                new Opener().openAndAddToRecent(cmd.Substring(5));
            }
            else if (cmd.StartsWith("macro ", StringComparison.Ordinal))
            {
                string name = cmd.Substring(6);
                string name2 = name;
                string? arg = null;
                int index = name2.IndexOf(DELIMETER, StringComparison.Ordinal);
                if (index != -1)
                {
                    name = name2.Substring(0, index);
                    arg = name2.Substring(index + DELIMETER.Length);
                }
                IJ.runMacroFile(name, arg);
            }
            else if (cmd.StartsWith("run ", StringComparison.Ordinal))
            {
                IJ.run(cmd.Substring(4));
            }
            else if (cmd.StartsWith("eval ", StringComparison.Ordinal))
            {
                string rtn = IJ.runMacro(cmd.Substring(5));
                if (rtn != null)
                    return rtn;
            }
            else if (cmd.StartsWith("user.dir ", StringComparison.Ordinal))
            {
                string dir = cmd.Substring(9);
                OpenDialog.setDefaultDirectory(dir);
            }
            return null;
        }

        public static string getStubPath()
        {
            string? display = Environment.GetEnvironmentVariable("DISPLAY");
            if (!string.IsNullOrEmpty(display))
            {
                display = display.Replace(':', '_').Replace('/', '_');
            }
            string tmpDir = IJ.addSeparator(Path.GetTempPath());
            string userName = Environment.UserName ?? "user";
            return tmpDir + "ImageJ-"
                + userName + "-"
                + (string.IsNullOrEmpty(display) ? "" : display + "-")
                + ImageK.getPort() + ".stub";
        }

        public static void makeFilePrivate(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                if (File.Exists(path))
                    File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.Hidden);
            }
            catch
            {
                // Best effort on platforms that restrict attributes
            }
        }

        public static bool isServerRunning() => serverRunning;

        public static bool sendArguments(string[]? args)
        {
            if (!isRMIEnabled())
                return false;
            args ??= Array.Empty<string>();
            string file = getStubPath();
            try
            {
                if (File.Exists(file))
                {
                    string[] lines = File.ReadAllLines(file, Encoding.UTF8);
                    if (lines.Length >= 2 && int.TryParse(lines[0].Trim(), out int targetPort))
                    {
                        string token = lines[1].Trim();
                        using var client = new TcpClient();
                        client.ReceiveTimeout = 5000;
                        client.SendTimeout = 5000;
                        client.Connect(IPAddress.Loopback, targetPort);
                        using var stream = client.GetStream();
                        using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                        using var reader = new StreamReader(stream, Encoding.UTF8);

                        void SendOne(string c)
                        {
                            writer.WriteLine(token);
                            writer.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(c)));
                            _ = reader.ReadLine();
                        }

                        SendOne("user.dir " + Directory.GetCurrentDirectory());
                        int macros = 0;
                        for (int i = 0; i < args.Length; i++)
                        {
                            string? arg = args[i];
                            if (arg == null)
                                continue;
                            string? cmd = null;
                            if (macros == 0 && arg.EndsWith(".ijm", StringComparison.Ordinal))
                            {
                                cmd = "macro " + arg;
                                macros++;
                            }
                            else if (arg.StartsWith("-macro", StringComparison.Ordinal) && i + 1 < args.Length)
                            {
                                string macroArg = i + 2 < args.Length ? DELIMETER + args[i + 2] : "";
                                cmd = "macro " + args[i + 1] + macroArg;
                                SendOne(cmd);
                                break;
                            }
                            else if (arg.StartsWith("-eval", StringComparison.Ordinal) && i + 1 < args.Length)
                            {
                                cmd = "eval " + args[i + 1];
                                args[i + 1] = null!;
                            }
                            else if (arg.StartsWith("-run", StringComparison.Ordinal) && i + 1 < args.Length)
                            {
                                cmd = "run " + args[i + 1];
                                args[i + 1] = null!;
                            }
                            else if (!arg.Contains("ij.ImageJ", StringComparison.Ordinal) && !arg.StartsWith("-", StringComparison.Ordinal))
                            {
                                cmd = "open " + arg;
                            }
                            if (cmd != null)
                                SendOne(cmd);
                        }
                        return true;
                    }
                }
            }
            catch (Exception e)
            {
                if (IJ.debugMode)
                    IJ.log("OtherInstance client exception: " + e.Message);
                try { if (File.Exists(file)) File.Delete(file); } catch { }
            }

            if (!File.Exists(file))
                startServer();
            return false;
        }

        public static void startServer()
        {
            lock (SyncLock)
            {
                if (serverRunning)
                    return;
                try
                {
                    byte[] tokenBytes = new byte[16];
                    RandomNumberGenerator.Fill(tokenBytes);
                    serverToken = Convert.ToHexString(tokenBytes);

                    listener = new TcpListener(IPAddress.Loopback, 0);
                    listener.Start();
                    serverBoundPort = ((IPEndPoint)listener.LocalEndpoint).Port;

                    string path = getStubPath();
                    activeStubPath = path;
                    File.WriteAllText(path, serverBoundPort + "\n" + serverToken + "\n", new UTF8Encoding(false));
                    makeFilePrivate(path);

                    serverRunning = true;
                    serverThread = new Thread(ServerLoop)
                    {
                        Name = "ImageK-OtherInstance",
                        IsBackground = true
                    };
                    serverThread.Start();
                }
                catch (Exception e)
                {
                    serverRunning = false;
                    if (IJ.debugMode)
                        IJ.log("OtherInstance server exception: " + e.Message);
                }
            }
        }

        public static void stopServer()
        {
            lock (SyncLock)
            {
                serverRunning = false;
                try { listener?.Stop(); } catch { }
                listener = null;
                try
                {
                    if (!string.IsNullOrEmpty(activeStubPath) && File.Exists(activeStubPath))
                        File.Delete(activeStubPath);
                }
                catch { }
                activeStubPath = null;
                serverToken = null;
                serverBoundPort = 0;
            }
        }

        private static void ServerLoop()
        {
            while (serverRunning && listener != null)
            {
                try
                {
                    using TcpClient client = listener.AcceptTcpClient();
                    client.ReceiveTimeout = 5000;
                    client.SendTimeout = 5000;
                    using var stream = client.GetStream();
                    using var reader = new StreamReader(stream, Encoding.UTF8);
                    using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                    while (true)
                    {
                        string? tokenLine = reader.ReadLine();
                        string? cmdBase64 = reader.ReadLine();
                        if (tokenLine == null || cmdBase64 == null)
                            break;
                        if (!string.Equals(tokenLine.Trim(), serverToken, StringComparison.Ordinal))
                        {
                            writer.WriteLine("ERR");
                            break;
                        }
                        string cmd = Encoding.UTF8.GetString(Convert.FromBase64String(cmdBase64));
                        string? rtn = dispatchCommand(cmd);
                        writer.WriteLine(rtn != null ? "OK:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(rtn)) : "OK");
                    }
                }
                catch (SocketException)
                {
                    if (!serverRunning) break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception e)
                {
                    if (IJ.debugMode)
                        IJ.log("OtherInstance loop error: " + e.Message);
                }
            }
        }

        public static bool isRMIEnabled()
        {
            if (OperatingSystem.IsMacOS())
                return true;
            Dictionary<string, string>? ijProps = loadPrefs();
            if (ijProps == null)
                return true;
            int options = getInt(ijProps, OPTIONS);
            if (options == -1)
                return true;
            return (options & RUN_SOCKET_LISTENER) != 0;
        }

        protected static int getInt(Dictionary<string, string> props, string key)
        {
            if (props != null && props.TryGetValue(key, out string? s) && !string.IsNullOrEmpty(s))
            {
                try
                {
                    if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                        return Convert.ToInt32(s.Substring(2), 16);
                    if (int.TryParse(s, out int v))
                        return v;
                }
                catch (Exception e) { IJ.log(e.ToString()); }
            }
            return -1;
        }

        protected static Dictionary<string, string> loadPrefs()
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string file = Path.Combine(getPrefsDirectory() ?? "", "IJ_Prefs.txt");
            try
            {
                if (File.Exists(file))
                {
                    foreach (string line in File.ReadAllLines(file))
                    {
                        if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                            continue;
                        int eq = line.IndexOf('=');
                        if (eq > 0)
                            result[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                    }
                }
            }
            catch (IOException) { }
            return result;
        }

        protected static string? getPrefsDirectory()
        {
            string? env = Environment.GetEnvironmentVariable("IJ_PREFS_DIR");
            return !string.IsNullOrEmpty(env) ? env : Prefs.getPrefsDir();
        }
    }
}
