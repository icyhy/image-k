using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using ImageK.Text;

namespace ImageK.Plugin
{
    /** Displays active threads in the current process in a TextWindow. */
    public class ThreadLister : PlugIn
    {
        public void run(string arg)
        {
            var sb = new StringBuilder();
            using (var sw = new StringWriter(sb))
            {
                listAllThreads(sw);
            }
            new TextWindow("Threads", "", sb.ToString(), 500, 400);
        }

        /** Writes information about the current managed thread and OS process threads to output. */
        public static void listAllThreads(System.IO.TextWriter output)
        {
            if (output == null) return;

            Thread current = Thread.CurrentThread;
            output.WriteLine(
                $"Current Managed Thread: Id={current.ManagedThreadId}, " +
                $"Name={current.Name ?? "<unnamed>"}, " +
                $"Priority={current.Priority}, " +
                $"State={current.ThreadState}, " +
                $"Background={current.IsBackground}");

            try
            {
                using var proc = System.Diagnostics.Process.GetCurrentProcess();
                ProcessThreadCollection threads = proc.Threads;
                output.WriteLine($"Process Threads ({proc.ProcessName}, PID={proc.Id}, Count={threads.Count}):");
                for (int i = 0; i < threads.Count; i++)
                {
                    ProcessThread pt = threads[i];
                    try
                    {
                        output.WriteLine(
                            $"  Thread Id={pt.Id}, State={pt.ThreadState}, " +
                            $"Priority={pt.PriorityLevel}, CpuTime={pt.TotalProcessorTime}");
                    }
                    catch (Exception ex)
                    {
                        output.WriteLine($"  Thread Id={pt.Id} (unavailable: {ex.Message})");
                    }
                }
            }
            catch (Exception ex)
            {
                output.WriteLine($"Process thread enumeration unavailable: {ex.Message}");
            }
        }
    }
}
