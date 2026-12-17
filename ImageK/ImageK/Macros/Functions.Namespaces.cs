using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin;
using ImageK.Plugin.Filter;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ImageK.Util;
using static ImageK.Macros.MacroConstants;

namespace ImageK.Macros
{
    public partial class Functions
    {
        private static readonly Dictionary<string, ResultsTable> tables = new(StringComparer.Ordinal);
        private static string defaultFileDir = "";
        private static string currentDialogTitle = "Dialog";

        public static bool isStringFunction(string name, int type)
        {
            return type switch
            {
                TABLE => name is "getString" or "title" or "headings" or "allHeadings",
                ROI => name is "getStrokeColor" or "getDefaultColor" or "getFillColor" or "getName"
                    or "getProperty" or "getProperties" or "getGroupNames" or "getType",
                PROPERTY => name is "getProperty" or "getProperties" or "get" or "getInfo"
                    or "getList" or "getSliceLabel" or "getDicomTag",
                ROI_MANAGER2 => name == "getName",
                IMAGE => name is "title" or "name",
                COLOR => name is "foreground" or "background" or "toString" or "wavelengthToColor",
                _ => false,
            };
        }

        private string readMethodName()
        {
            interp.getToken();
            if (interp.token != '.')
                interp.error("'.' expected");
            interp.getToken();
            if (interp.token != WORD && !(interp.token >= PREDEFINED_FUNCTION && interp.token <= VARIABLE_FUNCTION))
                interp.error("Function name expected");
            return interp.tokenString ?? "";
        }

        private List<object?> readDotArgs()
        {
            var args = new List<object?>();
            if (interp.nextToken() != '(')
                return args;
            interp.getLeftParen();
            if (interp.nextToken() == ')')
            {
                interp.getRightParen();
                return args;
            }
            while (true)
            {
                int next = interp.nextToken();
                if (next == ARRAY_FUNCTION)
                {
                    args.Add(getArray());
                }
                else if (next == WORD && (interp.pgm.code[interp.pc + 2] & 0xff) is (',' or ')'))
                {
                    int savePC = interp.pc;
                    interp.getToken();
                    Variable? v = interp.lookupVariable(interp.tokenAddress);
                    if (v != null && v.getType() == Variable.ARRAY)
                    {
                        args.Add(v.getArray() ?? Array.Empty<Variable>());
                    }
                    else if (v != null && v.getType() == Variable.STRING)
                    {
                        interp.pc = savePC;
                        args.Add(getString());
                    }
                    else
                    {
                        interp.pc = savePC;
                        args.Add(interp.getExpression());
                    }
                }
                else if (next == STRING_CONSTANT || next == STRING_FUNCTION || interp.isString(interp.pc + 1))
                {
                    args.Add(getString());
                }
                else
                {
                    args.Add(interp.getExpression());
                }

                if (interp.nextToken() == ',')
                    interp.getComma();
                else
                    break;
            }
            interp.getRightParen();
            return args;
        }

        private static double asNum(object? obj, double def = 0.0)
        {
            if (obj is double d) return d;
            if (obj is string s) return Tools.parseDouble(s, def);
            return def;
        }

        private static string asStr(object? obj, string def = "")
        {
            if (obj is string s) return s;
            if (obj is double d)
                return !double.IsNaN(d) && !double.IsInfinity(d) && d == (long)d
                    ? ((long)d).ToString(CultureInfo.InvariantCulture)
                    : d.ToString(CultureInfo.InvariantCulture);
            return def;
        }

        private double doMath()
        {
            string name = readMethodName();
            var args = readDotArgs();
            double a = args.Count > 0 ? asNum(args[0]) : 0.0;
            double b = args.Count > 1 ? asNum(args[1]) : 0.0;
            double c = args.Count > 2 ? asNum(args[2]) : 0.0;
            switch (name)
            {
                case "abs": return Math.Abs(a);
                case "acos": return Math.Acos(a);
                case "asin": return Math.Asin(a);
                case "atan": return Math.Atan(a);
                case "atan2": return Math.Atan2(a, b);
                case "ceil": return Math.Ceiling(a);
                case "cos": return Math.Cos(a);
                case "exp": return Math.Exp(a);
                case "floor": return Math.Floor(a);
                case "log": return Math.Log(a);
                case "log10": return Math.Log10(a);
                case "max": return Math.Max(a, b);
                case "min": return Math.Min(a, b);
                case "pow": return Math.Pow(a, b);
                case "round": return Math.Round(a, MidpointRounding.AwayFromZero);
                case "sin": return Math.Sin(a);
                case "sqr": return a * a;
                case "sqrt": return Math.Sqrt(a);
                case "tan": return Math.Tan(a);
                case "toRadians": return a * Math.PI / 180.0;
                case "toDegrees": return a * 180.0 / Math.PI;
                case "constrain": return Math.Clamp(a, b, c);
                case "map": return c == b ? a : (args.Count >= 5 ? asNum(args[3]) + (a - b) * (asNum(args[4]) - asNum(args[3])) / (c - b) : a);
                default:
                    // shortcut: uncommon Math.* functions unsupported; add case if macro uses them
                    interp.error("Unsupported Math." + name + " function");
                    return double.NaN;
            }
        }

        private Variable[] doArray()
        {
            string name = readMethodName();
            switch (name)
            {
                case "getSequence":
                    {
                        int n = (int)getArg();
                        var res = new Variable[Math.Max(0, n)];
                        for (int i = 0; i < res.Length; i++) res[i] = new Variable(i);
                        return res;
                    }
                case "copy":
                    {
                        Variable[] src = getFirstArrayRaw();
                        interp.getRightParen();
                        return src.Select(v => v.clone()).ToArray();
                    }
                case "reverse":
                    {
                        interp.getLeftParen();
                        if (interp.nextToken() == WORD)
                        {
                            Variable v = getArrayVariable();
                            interp.getRightParen();
                            Variable[] arr = v.getArray() ?? Array.Empty<Variable>();
                            int sz = v.getArraySize();
                            Array.Reverse(arr, 0, sz);
                            return arr;
                        }
                        Variable[] src = getArray();
                        interp.getRightParen();
                        Array.Reverse(src, 0, src.Length);
                        return src;
                    }
                case "sort":
                    {
                        Variable[] arr = getFirstArrayRaw();
                        interp.getRightParen();
                        bool hasStrings = arr.Any(x => x.getType() == Variable.STRING);
                        Array.Sort(arr, (x, y) => hasStrings
                            ? string.Compare(x.getString() ?? x.ToString(), y.getString() ?? y.ToString(), StringComparison.Ordinal)
                            : x.getValue().CompareTo(y.getValue()));
                        return arr;
                    }
                case "concat":
                    {
                        var list = new List<Variable>();
                        interp.getLeftParen();
                        if (interp.nextToken() != ')')
                        {
                            while (true)
                            {
                                Variable[] a = getArray();
                                foreach (var item in a) list.Add(item.clone());
                                if (interp.nextToken() == ',') interp.getComma();
                                else break;
                            }
                        }
                        interp.getRightParen();
                        return list.ToArray();
                    }
                case "slice":
                    {
                        Variable[] src = getFirstArrayRaw();
                        int start = (int)getNextArg();
                        int end = interp.nextToken() == ',' ? (int)getNextArg() : src.Length;
                        interp.getRightParen();
                        start = Math.Clamp(start, 0, src.Length);
                        end = Math.Clamp(end, start, src.Length);
                        var slice = new Variable[end - start];
                        for (int i = 0; i < slice.Length; i++) slice[i] = src[start + i].clone();
                        return slice;
                    }
                case "trim":
                    {
                        Variable[] src = getFirstArrayRaw();
                        int n = (int)getLastArg();
                        n = Math.Clamp(n, 0, src.Length);
                        return src.Take(n).Select(x => x.clone()).ToArray();
                    }
                case "fill":
                    {
                        interp.getLeftParen();
                        if (interp.nextToken() == WORD)
                        {
                            Variable v = getArrayVariable();
                            double val = getLastArg();
                            Variable[] arr = v.getArray() ?? Array.Empty<Variable>();
                            for (int i = 0; i < v.getArraySize(); i++) arr[i].setValue(val);
                            return arr;
                        }
                        Variable[] src = getArray();
                        double v2 = getLastArg();
                        for (int i = 0; i < src.Length; i++) src[i].setValue(v2);
                        return src;
                    }
                case "deleteIndex":
                    {
                        Variable[] src = getFirstArrayRaw();
                        int idx = (int)getLastArg();
                        return src.Where((_, i) => i != idx).Select(x => x.clone()).ToArray();
                    }
                case "deleteValue":
                    {
                        Variable[] src = getFirstArrayRaw();
                        interp.getComma();
                        if (interp.isString(interp.pc + 1) || interp.nextToken() == STRING_CONSTANT)
                        {
                            string s = getString();
                            interp.getRightParen();
                            return src.Where(x => x.getString() != s).Select(x => x.clone()).ToArray();
                        }
                        double d = interp.getExpression();
                        interp.getRightParen();
                        return src.Where(x => x.getValue() != d).Select(x => x.clone()).ToArray();
                    }
                case "getStatistics":
                    {
                        double[] arr = getFirstArray();
                        Variable minV = getNextVariable();
                        Variable maxV = getNextVariable();
                        Variable meanV = getNextVariable();
                        Variable stdV = getLastVariable();
                        if (arr.Length == 0)
                        {
                            minV.setValue(double.NaN); maxV.setValue(double.NaN); meanV.setValue(double.NaN); stdV.setValue(double.NaN);
                            return Array.Empty<Variable>();
                        }
                        double min = arr[0], max = arr[0], sum = 0;
                        foreach (double x in arr)
                        {
                            if (x < min) min = x;
                            if (x > max) max = x;
                            sum += x;
                        }
                        double mean = sum / arr.Length;
                        double ss = 0;
                        foreach (double x in arr) ss += (x - mean) * (x - mean);
                        double std = arr.Length > 1 ? Math.Sqrt(ss / (arr.Length - 1)) : 0.0;
                        minV.setValue(min); maxV.setValue(max); meanV.setValue(mean); stdV.setValue(std);
                        return Array.Empty<Variable>();
                    }
                case "print":
                    {
                        Variable[] arr = getFirstArrayRaw();
                        interp.getRightParen();
                        var sb = new StringBuilder();
                        for (int i = 0; i < arr.Length; i++)
                        {
                            if (i > 0) sb.Append(", ");
                            sb.Append(arr[i].getString() ?? arr[i].ToString());
                        }
                        interp.log(sb.ToString());
                        return arr;
                    }
                case "rankPositions":
                    {
                        Variable[] arr = getFirstArrayRaw();
                        interp.getRightParen();
                        var ranked = arr.Select((v, i) => (v.getValue(), i)).OrderBy(t => t.Item1).Select(t => new Variable(t.i)).ToArray();
                        return ranked;
                    }
                case "resample":
                    {
                        double[] src = getFirstArray();
                        int len = Math.Max(1, (int)getLastArg());
                        var res = new Variable[len];
                        if (src.Length == 0) return Array.Empty<Variable>();
                        for (int i = 0; i < len; i++)
                        {
                            double pos = len == 1 ? 0 : i * (src.Length - 1.0) / (len - 1.0);
                            int i0 = (int)Math.Floor(pos);
                            int i1 = Math.Min(i0 + 1, src.Length - 1);
                            double f = pos - i0;
                            res[i] = new Variable(src[i0] * (1.0 - f) + src[i1] * f);
                        }
                        return res;
                    }
                case "rotate":
                    {
                        interp.getLeftParen();
                        Variable[] arr;
                        int n;
                        if (interp.nextToken() == WORD)
                        {
                            Variable v = getArrayVariable();
                            int shift = (int)getLastArg();
                            arr = v.getArray() ?? Array.Empty<Variable>();
                            n = v.getArraySize();
                            if (n > 0)
                            {
                                shift = ((shift % n) + n) % n;
                                var copy = new Variable[n];
                                for (int i = 0; i < n; i++) copy[(i + shift) % n] = arr[i];
                                Array.Copy(copy, arr, n);
                            }
                            return arr;
                        }
                        arr = getArray();
                        int s = (int)getLastArg();
                        n = arr.Length;
                        if (n > 0)
                        {
                            s = ((s % n) + n) % n;
                            var copy = new Variable[n];
                            for (int i = 0; i < n; i++) copy[(i + s) % n] = arr[i];
                            Array.Copy(copy, arr, n);
                        }
                        return arr;
                    }
                default:
                    // shortcut: remaining Array.* helpers can be added here when needed
                    interp.error("Unsupported Array." + name + " function");
                    return Array.Empty<Variable>();
            }

            Variable[] getFirstArrayRaw()
            {
                interp.getLeftParen();
                return getArray();
            }
        }

        private string doString()
        {
            string name = readMethodName();
            switch (name)
            {
                case "buffer":
                    interp.getParens();
                    buffer = new StringBuilder();
                    return "";
                case "resetBuffer":
                    interp.getParens();
                    buffer = new StringBuilder();
                    return "";
                case "append":
                    buffer ??= new StringBuilder();
                    buffer.Append(getStringArg());
                    return buffer.ToString();
                case "pad":
                    {
                        int n = (int)getFirstArg();
                        int len = (int)getLastArg();
                        return n.ToString(CultureInfo.InvariantCulture).PadLeft(Math.Max(0, len), '0');
                    }
                case "trim":
                    return getStringArg().Trim();
                case "join":
                    {
                        Variable[] arr = getFirstArrayRaw();
                        string delim = interp.nextToken() == ',' ? getLastString() : ", ";
                        if (interp.token != ')') interp.getRightParen();
                        return string.Join(delim, arr.Select(v => v.getString() ?? v.ToString()));
                    }
                case "format":
                    {
                        var args = readDotArgs();
                        if (args.Count == 0) return "";
                        string fmt = asStr(args[0]);
                        var sb = new StringBuilder();
                        int ai = 1;
                        for (int i = 0; i < fmt.Length; i++)
                        {
                            if (fmt[i] == '%' && i + 1 < fmt.Length && ai < args.Count)
                            {
                                int j = i + 1;
                                while (j < fmt.Length && "0123456789.-+".Contains(fmt[j])) j++;
                                if (j < fmt.Length)
                                {
                                    char spec = fmt[j];
                                    string widthSpec = fmt.Substring(i + 1, j - i - 1);
                                    if (spec is 'd' or 'i')
                                        sb.Append(((long)asNum(args[ai++])).ToString(CultureInfo.InvariantCulture));
                                    else if (spec is 'f' or 'g')
                                    {
                                        int prec = widthSpec.Contains('.') && int.TryParse(widthSpec.Split('.').Last(), out int p) ? p : 6;
                                        sb.Append(asNum(args[ai++]).ToString("F" + prec, CultureInfo.InvariantCulture));
                                    }
                                    else if (spec == 's')
                                        sb.Append(asStr(args[ai++]));
                                    else
                                        sb.Append(fmt[i..j]);
                                    i = j;
                                    continue;
                                }
                            }
                            sb.Append(fmt[i]);
                        }
                        return sb.ToString();
                    }
                case "copy":
                    {
                        string s = getStringArg();
                        System.Windows.Forms.Clipboard.SetText(s);
                        return s;
                    }
                case "paste":
                    interp.getParens();
                    return System.Windows.Forms.Clipboard.ContainsText() ? System.Windows.Forms.Clipboard.GetText() : "";
                default:
                    interp.error("Unsupported String." + name + " function");
                    return "";
            }

            Variable[] getFirstArrayRaw()
            {
                interp.getLeftParen();
                return getArray();
            }
        }

        private string doFile()
        {
            string name = readMethodName();
            if (name == "separator")
            {
                interp.getParens();
                return Path.DirectorySeparatorChar.ToString();
            }
            if (name == "directory")
            {
                interp.getParens();
                return defaultFileDir;
            }
            var args = readDotArgs();
            string p1 = args.Count > 0 ? asStr(args[0]) : "";
            string p2 = args.Count > 1 ? asStr(args[1]) : "";
            switch (name)
            {
                case "exists": return (File.Exists(p1) || Directory.Exists(p1)) ? "1" : "0";
                case "isDirectory": return Directory.Exists(p1) ? "1" : "0";
                case "length":
                case "getLength":
                    return File.Exists(p1) ? new FileInfo(p1).Length.ToString(CultureInfo.InvariantCulture) : "0";
                case "getName": return Path.GetFileName(p1);
                case "getNameWithoutExtension": return Path.GetFileNameWithoutExtension(p1);
                case "getParent": return Path.GetDirectoryName(p1.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? "";
                case "getDirectory":
                    string d = Path.GetDirectoryName(p1) ?? "";
                    return string.IsNullOrEmpty(d) ? "" : d + Path.DirectorySeparatorChar;
                case "makeDirectory":
                    Directory.CreateDirectory(p1);
                    return "1";
                case "delete":
                    if (File.Exists(p1)) { File.Delete(p1); return "1"; }
                    if (Directory.Exists(p1)) { Directory.Delete(p1, true); return "1"; }
                    return "0";
                case "rename":
                    if (File.Exists(p1)) { File.Move(p1, p2, true); return "1"; }
                    if (Directory.Exists(p1)) { Directory.Move(p1, p2); return "1"; }
                    return "0";
                case "copy":
                    File.Copy(p1, p2, true);
                    return "1";
                case "openAsString":
                case "openAsRawString":
                    return IJ.openAsString(p1) ?? "";
                case "saveString":
                    IJ.saveString(p1, p2);
                    return "";
                case "append":
                    File.AppendAllText(p2, p1 + Environment.NewLine);
                    return "";
                case "setDefaultDir":
                    defaultFileDir = p1;
                    return defaultFileDir;
                default:
                    // shortcut: uncommon File.* methods unsupported until requested
                    interp.error("Unsupported File." + name + " function");
                    return "";
            }
        }

        private ResultsTable getTable(string? title = null, bool createIfMissing = false)
        {
            if (string.IsNullOrEmpty(title))
            {
                if (currentTable != null) return currentTable;
                return Analyzer.getResultsTable();
            }
            if (title == "Results")
                return Analyzer.getResultsTable();
            if (tables.TryGetValue(title, out ResultsTable? found))
            {
                currentTable = found;
                return found;
            }
            ResultsTable? existing = ResultsTable.getResultsTable(title);
            if (existing != null)
            {
                tables[title] = existing;
                currentTable = existing;
                return existing;
            }
            if (createIfMissing)
            {
                var created = new ResultsTable();
                tables[title] = created;
                currentTable = created;
                return created;
            }
            return Analyzer.getResultsTable();
        }

        private Variable doTable()
        {
            string name = readMethodName();
            var args = readDotArgs();
            switch (name)
            {
                case "create":
                    {
                        string title = args.Count > 0 ? asStr(args[0]) : "Table";
                        var rt = new ResultsTable();
                        tables[title] = rt;
                        currentTable = rt;
                        return new Variable(1);
                    }
                case "size":
                    {
                        string? title = args.Count > 0 ? asStr(args[0]) : null;
                        return new Variable(getTable(title).size());
                    }
                case "title":
                    {
                        if (currentTable != null)
                        {
                            var match = tables.FirstOrDefault(kv => ReferenceEquals(kv.Value, currentTable));
                            if (!string.IsNullOrEmpty(match.Key)) return new Variable(match.Key);
                        }
                        return new Variable("Results");
                    }
                case "set":
                    {
                        string col = asStr(args[0]);
                        int row = (int)asNum(args[1]);
                        object? val = args[2];
                        string? title = args.Count > 3 ? asStr(args[3]) : null;
                        ResultsTable rt = getTable(title, true);
                        while (rt.size() <= row) rt.incrementCounter();
                        if (val is string sv) rt.setValue(col, row, sv);
                        else rt.setValue(col, row, asNum(val));
                        unUpdatedTable = rt;
                        return new Variable(1);
                    }
                case "get":
                    {
                        string col = asStr(args[0]);
                        int row = (int)asNum(args[1]);
                        string? title = args.Count > 2 ? asStr(args[2]) : null;
                        return new Variable(getTable(title).getValue(col, row));
                    }
                case "getString":
                    {
                        string col = asStr(args[0]);
                        int row = (int)asNum(args[1]);
                        string? title = args.Count > 2 ? asStr(args[2]) : null;
                        return new Variable(getTable(title).getStringValue(col, row) ?? "");
                    }
                case "getColumn":
                    {
                        string col = asStr(args[0]);
                        string? title = args.Count > 1 ? asStr(args[1]) : null;
                        ResultsTable rt = getTable(title);
                        int ci = rt.getColumnIndex(col);
                        if (ci == ResultsTable.COLUMN_NOT_FOUND)
                            return new Variable(Array.Empty<Variable>());
                        double[] vals = rt.getColumnAsDoubles(ci);
                        return new Variable(vals);
                    }
                case "setColumn":
                    {
                        string col = asStr(args[0]);
                        Variable[] arr = args[1] as Variable[] ?? Array.Empty<Variable>();
                        string? title = args.Count > 2 ? asStr(args[2]) : null;
                        ResultsTable rt = getTable(title, true);
                        while (rt.size() < arr.Length) rt.incrementCounter();
                        for (int i = 0; i < arr.Length; i++)
                        {
                            if (arr[i].getString() != null)
                                rt.setValue(col, i, arr[i].getString()!);
                            else
                                rt.setValue(col, i, arr[i].getValue());
                        }
                        return new Variable(arr.Length);
                    }
                case "headings":
                    {
                        string? title = args.Count > 0 ? asStr(args[0]) : null;
                        return new Variable(string.Join("\t", getTable(title).getHeadings()));
                    }
                case "deleteRows":
                    {
                        int r1 = (int)asNum(args[0]);
                        int r2 = (int)asNum(args[1]);
                        string? title = args.Count > 2 ? asStr(args[2]) : null;
                        ResultsTable rt = getTable(title);
                        for (int r = r2; r >= r1; r--) rt.deleteRow(r);
                        return new Variable(1);
                    }
                case "deleteColumn":
                    {
                        string col = asStr(args[0]);
                        string? title = args.Count > 1 ? asStr(args[1]) : null;
                        getTable(title).deleteColumn(col);
                        return new Variable(1);
                    }
                case "rename":
                    {
                        string oldName = asStr(args[0]);
                        string newName = asStr(args[1]);
                        if (tables.TryGetValue(oldName, out var rt))
                        {
                            tables.Remove(oldName);
                            tables[newName] = rt;
                        }
                        return new Variable(1);
                    }
                case "reset":
                    {
                        string? title = args.Count > 0 ? asStr(args[0]) : null;
                        getTable(title).reset();
                        return new Variable(1);
                    }
                case "update":
                    {
                        string? title = args.Count > 0 ? asStr(args[0]) : null;
                        if (IJ.GetInstance() != null)
                            getTable(title).show(title ?? "Results");
                        unUpdatedTable = null;
                        return new Variable(1);
                    }
                case "applyMacro":
                    {
                        string macro = asStr(args[0]);
                        string? title = args.Count > 1 ? asStr(args[1]) : null;
                        bool ok = getTable(title).applyMacro(macro);
                        return new Variable(ok ? 1 : 0);
                    }
                case "save":
                    {
                        string path = asStr(args[0]);
                        string? title = args.Count > 1 ? asStr(args[1]) : null;
                        return new Variable(getTable(title).save(path) ? 1 : 0);
                    }
                case "open":
                    {
                        string path = asStr(args[0]);
                        var rt = openDelimitedTable(path);
                        string title = Path.GetFileName(path);
                        tables[title] = rt;
                        currentTable = rt;
                        return new Variable(rt.size());
                    }
                case "sort":
                    {
                        string col = asStr(args[0]);
                        string? title = args.Count > 1 ? asStr(args[1]) : null;
                        getTable(title).sort(col);
                        return new Variable(1);
                    }
                default:
                    interp.error("Unsupported Table." + name + " function");
                    return new Variable(double.NaN);
            }
        }

        private static ResultsTable openDelimitedTable(string path)
        {
            var rt = new ResultsTable();
            if (!File.Exists(path)) return rt;
            string[] lines = File.ReadAllLines(path);
            if (lines.Length == 0) return rt;
            char sep = path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? ',' : '\t';
            string[] heads = lines[0].Split(sep);
            for (int r = 1; r < lines.Length; r++)
            {
                if (string.IsNullOrWhiteSpace(lines[r])) continue;
                rt.incrementCounter();
                string[] cells = lines[r].Split(sep);
                for (int c = 0; c < Math.Min(heads.Length, cells.Length); c++)
                {
                    string h = heads[c].Trim();
                    if (string.IsNullOrEmpty(h)) h = "C" + (c + 1);
                    if (double.TryParse(cells[c], NumberStyles.Float, CultureInfo.InvariantCulture, out double dv))
                        rt.setValue(h, r - 1, dv);
                    else
                        rt.setValue(h, r - 1, cells[c]);
                }
            }
            return rt;
        }

        private Variable doRoi()
        {
            string name = readMethodName();
            var args = readDotArgs();
            ImagePlus? imp = WindowManager.getCurrentImage();
            Roi? roi = imp?.getRoi();
            switch (name)
            {
                case "exists": return new Variable(roi != null ? 1.0 : 0.0);
                case "getName": return new Variable(roi?.getName() ?? "");
                case "setName": if (roi != null && args.Count > 0) roi.setName(asStr(args[0])); return new Variable(1);
                case "getType": return new Variable(roi?.getTypeAsString() ?? "");
                case "contains": return new Variable(roi != null && args.Count >= 2 && roi.contains((int)asNum(args[0]), (int)asNum(args[1])) ? 1.0 : 0.0);
                case "size": return new Variable(roi?.size() ?? 0);
                case "move": if (roi != null && args.Count >= 2) roi.setLocation(asNum(args[0]), asNum(args[1])); return new Variable(1);
                case "remove": imp?.deleteRoi(); return new Variable(1);
                case "setStrokeColor": if (roi != null && args.Count > 0) roi.setStrokeColor(Colors.decode(asStr(args[0]), Color.Yellow)); return new Variable(1);
                case "setFillColor": if (roi != null && args.Count > 0) roi.setFillColor(Colors.decode(asStr(args[0]), Color.Empty)); return new Variable(1);
                case "setStrokeWidth": if (roi != null && args.Count > 0) roi.setStrokeWidth(asNum(args[0])); return new Variable(1);
                case "getStrokeWidth": return new Variable(roi?.getStrokeWidth() ?? 0.0);
                case "getStrokeColor": return new Variable(roi != null ? Colors.colorToString(roi.getStrokeColor()) : "");
                case "getFillColor": return new Variable(roi != null ? Colors.colorToString(roi.getFillColor()) : "");
                case "setPosition":
                    if (roi != null && args.Count == 1) roi.setPosition((int)asNum(args[0]));
                    else if (roi != null && args.Count >= 3) roi.setPosition((int)asNum(args[0]), (int)asNum(args[1]), (int)asNum(args[2]));
                    return new Variable(1);
                case "getProperty": return new Variable(roi?.getProperty(asStr(args[0])) ?? "");
                case "setProperty": if (roi != null && args.Count >= 2) roi.setProperty(asStr(args[0]), asStr(args[1])); return new Variable(1);
                case "copy": if (roi != null) roiClipboard = (Roi)roi.clone(); return new Variable(1);
                case "paste": if (imp != null && roiClipboard != null) imp.setRoi((Roi)roiClipboard.clone()); return new Variable(1);
                default:
                    interp.error("Unsupported Roi." + name + " function");
                    return new Variable(double.NaN);
            }
        }

        private Variable doRoiManager()
        {
            string name = readMethodName();
            var args = readDotArgs();
            RoiManager rm = roiManager ?? RoiManager.getInstance2() ?? new RoiManager(true);
            switch (name)
            {
                case "size": return new Variable(rm.getCount());
                case "selected": return new Variable(rm.getSelectedIndexes()?.Length ?? 0);
                case "getName":
                    {
                        int idx = (int)asNum(args[0]);
                        var rois = rm.getRoisAsArray();
                        return new Variable(idx >= 0 && idx < rois.Length ? (rois[idx].getName() ?? "") : "");
                    }
                case "select":
                    {
                        int idx = (int)asNum(args[0]);
                        var rois = rm.getRoisAsArray();
                        if (idx >= 0 && idx < rois.Length)
                            WindowManager.getCurrentImage()?.setRoi(rois[idx]);
                        return new Variable(1);
                    }
                default:
                    // shortcut: additional RoiManager.* commands delegate via runCommand where available
                    return new Variable(rm.runCommand(name) ? 1.0 : 0.0);
            }
        }

        private double roiManagerCall()
        {
            string cmd = getFirstString().ToLowerInvariant();
            string? arg1 = interp.nextToken() == ',' ? getNextString() : null;
            interp.getRightParen();
            RoiManager rm = roiManager ?? RoiManager.getInstance2() ?? new RoiManager(true);
            if (cmd == "count") return rm.getCount();
            if (cmd == "index")
            {
                int[] sel = rm.getSelectedIndexes();
                return sel != null && sel.Length > 0 ? sel[0] : -1;
            }
            if (cmd == "select" && arg1 != null && int.TryParse(arg1, out int idx))
            {
                var rois = rm.getRoisAsArray();
                if (idx >= 0 && idx < rois.Length)
                    WindowManager.getCurrentImage()?.setRoi(rois[idx]);
                return 1.0;
            }
            return rm.runCommand(cmd) ? 1.0 : 0.0;
        }

        private double doStack()
        {
            string name = readMethodName();
            var args = readDotArgs();
            ImagePlus imp = getImage();
            switch (name)
            {
                case "getDimensions":
                    return imp.getStackSize();
                case "setChannel": imp.setC((int)asNum(args[0])); return 1.0;
                case "setSlice": imp.setZ((int)asNum(args[0])); return 1.0;
                case "setFrame": imp.setT((int)asNum(args[0])); return 1.0;
                case "setPosition":
                    imp.setPosition((int)asNum(args[0]), (int)asNum(args[1]), (int)asNum(args[2]));
                    return 1.0;
                case "isHyperstack":
                    return imp.isHyperStack() ? 1.0 : 0.0;
                default:
                    interp.error("Unsupported Stack." + name + " function");
                    return 0.0;
            }
        }

        private double doOverlay()
        {
            string name = readMethodName();
            var args = readDotArgs();
            ImagePlus imp = getImage();
            Overlay ov = imp.getOverlay() ?? new Overlay();
            switch (name)
            {
                case "size": return imp.getOverlay()?.size() ?? 0;
                case "clear": imp.setOverlay((Overlay?)null); return 1.0;
                case "addSelection":
                    if (imp.getRoi() != null)
                    {
                        ov.add((Roi)imp.getRoi().clone());
                        imp.setOverlay(ov);
                    }
                    return 1.0;
                case "removeSelection":
                    if (args.Count > 0) ov.remove((int)asNum(args[0]));
                    return 1.0;
                case "show": imp.setHideOverlay(false); return 1.0;
                case "hide": imp.setHideOverlay(true); return 1.0;
                default:
                    // shortcut: drawing subcommands on Overlay.* can be added incrementally
                    return 0.0;
            }
        }

        private Variable doProperty()
        {
            string name = readMethodName();
            var args = readDotArgs();
            ImagePlus imp = getImage();
            switch (name)
            {
                case "get":
                    return new Variable(imp.getProp(asStr(args[0])) ?? "");
                case "set":
                    imp.setProp(asStr(args[0]), args.Count > 1 ? asStr(args[1]) : null);
                    return new Variable(1);
                case "getSliceLabel":
                    int slice = args.Count > 0 ? (int)asNum(args[0]) : imp.getCurrentSlice();
                    return new Variable(imp.getStack().getSliceLabel(slice) ?? "");
                case "setSliceLabel":
                    string lbl = asStr(args[0]);
                    int s = args.Count > 1 ? (int)asNum(args[1]) : imp.getCurrentSlice();
                    imp.getStack().setSliceLabel(lbl, s);
                    return new Variable(1);
                default:
                    return new Variable("");
            }
        }

        private Variable doImage()
        {
            string name = readMethodName();
            _ = readDotArgs();
            ImagePlus imp = getImage();
            return name switch
            {
                "width" => new Variable(imp.getWidth()),
                "height" => new Variable(imp.getHeight()),
                "title" or "name" => new Variable(imp.getTitle() ?? ""),
                "nSlices" => new Variable(imp.getStackSize()),
                "bitDepth" => new Variable(imp.getBitDepth()),
                _ => new Variable(double.NaN)
            };
        }

        private Variable doColor()
        {
            string name = readMethodName();
            var args = readDotArgs();
            return name switch
            {
                "foreground" => new Variable(Colors.colorToString(ToolBar.getForegroundColor())),
                "background" => new Variable(Colors.colorToString(ToolBar.getBackgroundColor())),
                "setForeground" when args.Count > 0 => setFg(asStr(args[0])),
                "setBackground" when args.Count > 0 => setBg(asStr(args[0])),
                _ => new Variable("")
            };

            static Variable setFg(string c) { ToolBar.setForegroundColor(Colors.decode(c, Color.Black)); return new Variable(1); }
            static Variable setBg(string c) { ToolBar.setBackgroundColor(Colors.decode(c, Color.White)); return new Variable(1); }
        }

        private string doIJ()
        {
            string name = readMethodName();
            var args = readDotArgs();
            switch (name)
            {
                case "getDir":
                case "getDirectory": return IJ.getDirectory(args.Count > 0 ? asStr(args[0]) : "") ?? "";
                case "log": IJ.log(args.Count > 0 ? asStr(args[0]) : ""); return "";
                case "getToolName": return ToolBar.getToolName();
                case "currentMemory": return GC.GetTotalMemory(false).ToString(CultureInfo.InvariantCulture);
                case "freeMemory": return "0";
                default: return "";
            }
        }

        private double doFit()
        {
            string name = readMethodName();
            var args = readDotArgs();
            if (name == "doFit" && args.Count >= 3)
            {
                string eq = asStr(args[0]);
                double[] xs = (args[1] as Variable[] ?? Array.Empty<Variable>()).Select(v => v.getValue()).ToArray();
                double[] ys = (args[2] as Variable[] ?? Array.Empty<Variable>()).Select(v => v.getValue()).ToArray();
                int fitType = CurveFitter.getFitCode(eq);
                if (fitType < 0) fitType = CurveFitter.STRAIGHT_LINE;
                fitter = new CurveFitter(xs, ys);
                fitter.doFit(fitType);
                return fitter.getRSquared();
            }
            if (fitter != null)
            {
                if (name == "rSquared") return fitter.getRSquared();
                if (name == "p" && args.Count > 0) return fitter.getParams()[(int)asNum(args[0])];
                if (name == "f" && args.Count > 0) return fitter.f(asNum(args[0]));
            }
            return double.NaN;
        }

        private double doPlot()
        {
            string name = readMethodName();
            var args = readDotArgs();
            switch (name)
            {
                case "create":
                    plot = new Plot(asStr(args.ElementAtOrDefault(0), "Plot"),
                        asStr(args.ElementAtOrDefault(1), "X"),
                        asStr(args.ElementAtOrDefault(2), "Y"));
                    return 1.0;
                case "add":
                    if (plot != null && args.Count >= 3)
                    {
                        double[] xs = (args[1] as Variable[] ?? Array.Empty<Variable>()).Select(v => v.getValue()).ToArray();
                        double[] ys = (args[2] as Variable[] ?? Array.Empty<Variable>()).Select(v => v.getValue()).ToArray();
                        plot.addPoints(xs, ys, Plot.LINE);
                    }
                    return 1.0;
                case "show":
                    plot?.show();
                    plot = null;
                    return 1.0;
                default:
                    // shortcut: additional Plot.* styling subcommands omitted until requested
                    return 1.0;
            }
        }

        private string doDialog()
        {
            string name = readMethodName();
            var args = readDotArgs();
            switch (name)
            {
                case "create":
                    currentDialogTitle = asStr(args.ElementAtOrDefault(0), "Dialog");
                    gd = new GenericDialog(currentDialogTitle);
                    return "";
                case "addMessage": gd?.addMessage(asStr(args.ElementAtOrDefault(0))); return "";
                case "addNumber": gd?.addNumericField(asStr(args.ElementAtOrDefault(0)), asNum(args.ElementAtOrDefault(1)), 2); return "";
                case "addString": gd?.addStringField(asStr(args.ElementAtOrDefault(0)), asStr(args.ElementAtOrDefault(1))); return "";
                case "addCheckbox": gd?.addCheckbox(asStr(args.ElementAtOrDefault(0)), asNum(args.ElementAtOrDefault(1)) != 0.0); return "";
                case "show": if (IJ.GetInstance() != null) gd?.showDialog(); return "";
                case "getNumber": return gd != null ? gd.getNextNumber().ToString(CultureInfo.InvariantCulture) : "0";
                case "getString": return gd != null ? (gd.getNextString() ?? "") : "";
                case "getCheckbox": return gd != null && gd.getNextBoolean() ? "1" : "0";
                default: return "";
            }
        }

        private string doList()
        {
            string name = readMethodName();
            var args = readDotArgs();
            switch (name)
            {
                case "clear": listMap.Clear(); return "";
                case "set": listMap[asStr(args[0])] = asStr(args[1]); return "";
                case "get":
                case "getValue": return listMap.TryGetValue(asStr(args[0]), out var v) ? v : "";
                case "size": return listMap.Count.ToString(CultureInfo.InvariantCulture);
                case "getList": return string.Join("\n", listMap.Select(kv => $"{kv.Key}={kv.Value}"));
                default: return "";
            }
        }

        private string doExt()
        {
            string name = readMethodName();
            if (pgm.extensionRegistry != null && pgm.extensionRegistry[name] is ExtensionDescriptor ed)
                return ed.dispatch(this) ?? "";
            interp.error("Unrecognized Ext." + name + " function");
            return "";
        }

        private string callExtensionOrStatic()
        {
            var args = readDotArgs();
            // shortcut: arbitrary Java class static reflection calls omitted on .NET runtime
            return args.Count > 0 ? asStr(args[0]) : "";
        }

        private string execCommand()
        {
            var args = readDotArgs();
            if (args.Count == 0) return "";
            string file = asStr(args[0]);
            var psi = new ProcessStartInfo(file)
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            for (int i = 1; i < args.Count; i++)
                psi.ArgumentList.Add(asStr(args[i]));
            using var proc = System.Diagnostics.Process.Start(psi);
            if (proc == null) return "";
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit();
            return output;
        }

        private string debugCommand()
        {
            _ = readDotArgs();
            return "";
        }

        private double isCommand()
        {
            string key = getStringArg().ToLowerInvariant();
            ImagePlus? imp = WindowManager.getCurrentImage();
            return key switch
            {
                "batch mode" => Interpreter.isBatchMode() ? 1.0 : 0.0,
                "composite" => imp != null && imp.isComposite() ? 1.0 : 0.0,
                "hyperstack" => imp != null && imp.isHyperStack() ? 1.0 : 0.0,
                "binary" => imp != null && imp.getProcessor().isBinary() ? 1.0 : 0.0,
                "inverted lut" => imp != null && imp.isInvertedLut() ? 1.0 : 0.0,
                "virtual stack" => imp != null && imp.getStack().isVirtual() ? 1.0 : 0.0,
                "locked" => imp != null && imp.isLocked() ? 1.0 : 0.0,
                "changes" => imp != null && imp.changes ? 1.0 : 0.0,
                "area" => imp?.getRoi()?.isArea() == true ? 1.0 : 0.0,
                "line" => imp?.getRoi()?.isLine() == true ? 1.0 : 0.0,
                _ => 0.0
            };
        }
    }
}
