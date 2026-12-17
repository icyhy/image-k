using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ImageK.Gui;
using ImageK.IO;
using ImageK.Java;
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
        private GeneralPath? overlayPath;
        private bool overlayDrawLabels;
        private bool nonScalableText;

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
                case "round": return Math.Floor(a + 0.5);
                case "sin": return Math.Sin(a);
                case "sqr": return a * a;
                case "sqrt": return Math.Sqrt(a);
                case "tan": return Math.Tan(a);
                case "toRadians": return a * Math.PI / 180.0;
                case "toDegrees": return a * 180.0 / Math.PI;
                case "constrain": return Math.Min(Math.Max(a, b), c);
                case "map":
                    {
                        // value, fromLow, fromHigh, toLow, toHigh
                        double toLow = args.Count > 3 ? asNum(args[3]) : 0.0;
                        double toHigh = args.Count > 4 ? asNum(args[4]) : 0.0;
                        return (a - b) * (toHigh - toLow) / (c - b) + toLow;
                    }
                case "erf": return IJMath.erf(a);
                default:
                    interp.error("Unrecognized Math." + name + " function");
                    return double.NaN;
            }
        }

        private bool isStringArg()
        {
            int nextToken = pgm.code[interp.pc + 1];
            int tok = nextToken & TOK_MASK;
            if (tok == STRING_CONSTANT || tok == STRING_FUNCTION) return true;
            if (tok == VARIABLE_FUNCTION && interp.isString(interp.pc + 1)) return true;
            if (tok != WORD) return false;
            Variable? v = interp.lookupVariable(nextToken >> TOK_SHIFT);
            if (v == null) return false;
            int type = v.getType();
            if (type != Variable.ARRAY)
                return type == Variable.STRING;
            Variable[]? array = v.getArray();
            if (array == null || array.Length == 0 || interp.nextNextToken() == '.') return false;
            return array[0].getType() == Variable.STRING;
        }

        private bool isArrayArg()
        {
            int nextToken = pgm.code[interp.pc + 1];
            int tok = nextToken & TOK_MASK;
            if (tok == ARRAY_FUNCTION) return true;
            if (tok != WORD) return false;
            Variable? v = interp.lookupVariable(nextToken >> TOK_SHIFT);
            if (v == null) return false;
            int nextNextToken = interp.nextNextToken();
            return v.getType() == Variable.ARRAY && nextNextToken != '[';
        }

        private Variable[] doArray()
        {
            string name = readMethodName();
            switch (name)
            {
                case "sequence":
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
                case "invert":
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
                                if (isArrayArg())
                                {
                                    Variable[] a = getArray();
                                    foreach (var item in a) list.Add(item.clone());
                                }
                                else if (isStringArg())
                                {
                                    list.Add(new Variable(getString()));
                                }
                                else
                                {
                                    list.Add(new Variable(interp.getExpression()));
                                }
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
                        checkIndex(idx, 0, src.Length - 1);
                        return src.Where((_, i) => i != idx).Select(x => x.clone()).ToArray();
                    }
                case "delete":
                case "deleteValue":
                    {
                        Variable[] src = getFirstArrayRaw();
                        interp.getComma();
                        string? stringValue = null;
                        double numValue = double.MaxValue;
                        if (isStringArg())
                            stringValue = getString();
                        else
                            numValue = interp.getExpression();
                        interp.getRightParen();
                        var res = new List<Variable>(src.Length);
                        foreach (var item in src)
                        {
                            bool remove = false;
                            int type = item.getType();
                            if (stringValue != null)
                            {
                                if (type == Variable.STRING)
                                    remove = string.Equals(stringValue, item.getString(), StringComparison.Ordinal);
                            }
                            else if (type == Variable.VALUE)
                            {
                                double val = item.getValue();
                                remove = val == numValue || (double.IsNaN(val) && double.IsNaN(numValue));
                            }
                            if (!remove)
                                res.Add(item.clone());
                        }
                        return res.ToArray();
                    }
                case "filter":
                    {
                        var list = new List<Variable>();
                        interp.getLeftParen();
                        Variable[] a1 = getArray();
                        string filter = getLastString();
                        bool isRegex = filter.StartsWith("(", StringComparison.Ordinal) && filter.EndsWith(")", StringComparison.Ordinal);
                        for (int i = 0; i < a1.Length; i++)
                        {
                            string? str = a1[i].getString();
                            if (str != null)
                            {
                                bool contains = isRegex
                                    ? FolderOpener.containsRegex(str, filter, false)
                                    : str.Contains(filter, StringComparison.Ordinal);
                                if (contains)
                                    list.Add(a1[i].clone());
                            }
                        }
                        return list.ToArray();
                    }
                case "findMaxima":
                case "findMinima":
                    {
                        bool minima = name == "findMinima";
                        int edgeMode = 0;
                        interp.getLeftParen();
                        double[] d = getNumericArray();
                        double tolerance = getNextArg();
                        if (interp.nextToken() == ',')
                        {
                            interp.getComma();
                            edgeMode = (int)interp.getExpression();
                        }
                        interp.getRightParen();
                        int[] maxima = minima
                            ? MaximumFinder.findMinima(d, tolerance, edgeMode)
                            : MaximumFinder.findMaxima(d, tolerance, edgeMode);
                        var res = new Variable[maxima.Length];
                        for (int i = 0; i < maxima.Length; i++)
                            res[i] = new Variable(maxima[i]);
                        return res;
                    }
                case "fourier":
                    {
                        interp.getLeftParen();
                        double[] a = getNumericArray();
                        int windowType = FHT.NO_WINDOW;
                        if (interp.nextToken() == ',')
                        {
                            interp.getComma();
                            string windowS = getString().ToLowerInvariant();
                            if (windowS == "hamming")
                                windowType = FHT.HAMMING;
                            else if (windowS.StartsWith("hann", StringComparison.Ordinal))
                                windowType = FHT.HANN;
                            else if (windowS.StartsWith("flat", StringComparison.Ordinal))
                                windowType = FHT.FLATTOP;
                            else if (!windowS.StartsWith("no", StringComparison.Ordinal))
                                interp.error("Invalid Fourier window '" + windowS + "'");
                        }
                        interp.getRightParen();
                        float[] data = new float[a.Length];
                        for (int i = 0; i < a.Length; i++) data[i] = (float)a[i];
                        float[] result = new FHT().fourier1D(data, windowType);
                        var res = new Variable[result.Length];
                        for (int i = 0; i < result.Length; i++) res[i] = new Variable(result[i]);
                        return res;
                    }
                case "getVertexAngles":
                    {
                        interp.getLeftParen();
                        double[] x = getNumericArray();
                        interp.getComma();
                        double[] y = getNumericArray();
                        interp.getComma();
                        int arm = (int)interp.getExpression();
                        interp.getRightParen();
                        int len = x.Length;
                        if (y.Length != len)
                            interp.error("Same size expected");
                        var res = new Variable[len];
                        if (len == 0) return res;
                        for (int mid = 0; mid < len; mid++)
                        {
                            int left = (mid + 10 * len - arm) % len;
                            int right = (mid + arm) % len;
                            double dotprod = (x[right] - x[mid]) * (x[left] - x[mid]) + (y[right] - y[mid]) * (y[left] - y[mid]);
                            double crossprod = (x[right] - x[mid]) * (y[left] - y[mid]) - (y[right] - y[mid]) * (x[left] - x[mid]);
                            double phi = 180.0 - 180.0 / Math.PI * Math.Atan2(crossprod, dotprod);
                            while (phi >= 180.0) phi -= 360.0;
                            res[mid] = new Variable(phi);
                        }
                        return res;
                    }
                case "show":
                    {
                        int maxLength = 0;
                        string title = "Arrays";
                        var arrays = new List<Variable[]>();
                        var names = new List<string>();
                        interp.getLeftParen();
                        do
                        {
                            if (isStringArg() && !isArrayArg())
                                title = getString();
                            else
                            {
                                int symbolTableAddress = pgm.code[interp.pc + 1] >> TOK_SHIFT;
                                names.Add(pgm.table[symbolTableAddress].str ?? "Value");
                                Variable[] a = getArray();
                                arrays.Add(a);
                                if (a.Length > maxLength) maxLength = a.Length;
                            }
                            interp.getToken();
                        } while (interp.token == ',');
                        if (interp.token != ')')
                            interp.error("')' expected");
                        int n = arrays.Count;
                        if (n == 1)
                        {
                            if (title == "Arrays")
                                title = names[0];
                            names[0] = "Value";
                        }
                        var rt = new ResultsTable();
                        int openParenIndex = title.IndexOf('(');
                        bool showRowNumbers = false;
                        if (openParenIndex >= 0)
                        {
                            string options = title.Substring(openParenIndex);
                            title = title.Substring(0, openParenIndex).Trim();
                            showRowNumbers = options.Contains("row", StringComparison.Ordinal) || options.Contains('1');
                            if (!showRowNumbers && options.Contains("index", StringComparison.Ordinal))
                            {
                                for (int i = 0; i < maxLength; i++)
                                    rt.setValue("Index", i, i.ToString(CultureInfo.InvariantCulture));
                            }
                        }
                        if (showRowNumbers)
                            rt.showRowNumbers(true);
                        for (int arrIdx = 0; arrIdx < n; arrIdx++)
                        {
                            Variable[] a = arrays[arrIdx];
                            string heading = names[arrIdx];
                            for (int i = 0; i < maxLength; i++)
                            {
                                if (i >= a.Length)
                                {
                                    rt.setValue(heading, i, "");
                                    continue;
                                }
                                string? s = a[i].getString();
                                if (s != null)
                                    rt.setValue(heading, i, s);
                                else
                                    rt.setValue(heading, i, a[i].getValue());
                            }
                        }
                        tables[title] = rt;
                        currentTable = rt;
                        rt.show(title);
                        return Array.Empty<Variable>();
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
                        string? prefix = null;
                        interp.getLeftParen();
                        if (!isArrayArg() && isStringArg())
                        {
                            prefix = getString();
                            interp.getComma();
                        }
                        Variable[] arr = getArray();
                        interp.getRightParen();
                        var sb = new StringBuilder();
                        for (int i = 0; i < arr.Length; i++)
                        {
                            if (i > 0) sb.Append(", ");
                            sb.Append(arr[i].getString() ?? arr[i].ToString());
                        }
                        string text = sb.ToString();
                        if (prefix != null) text = prefix + " " + text;
                        interp.log(text);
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
                    interp.error("Unrecognized Array." + name + " function");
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
                string? lastDir = OpenDialog.getLastDirectory();
                return !string.IsNullOrEmpty(lastDir) ? lastDir : defaultFileDir;
            }
            if (name == "name")
            {
                interp.getParens();
                return OpenDialog.getLastName() ?? "";
            }
            if (name == "nameWithoutExtension")
            {
                interp.getParens();
                string lastName = OpenDialog.getLastName() ?? "";
                int dot = lastName.LastIndexOf('.');
                if (dot >= 0 && (lastName.Length - dot) <= 5)
                    lastName = lastName.Substring(0, dot);
                return lastName;
            }
            if (name.StartsWith("getDefaultDir", StringComparison.Ordinal))
            {
                interp.getParens();
                string dir = OpenDialog.getDefaultDirectory();
                return !string.IsNullOrEmpty(dir) ? dir : defaultFileDir;
            }
            if (name == "open")
            {
                if (writer != null)
                {
                    interp.error("Currently, only one file can be open at a time");
                    return "";
                }
                string path = getFirstString();
                string? defaultName = null;
                if (interp.nextToken() == ')')
                    interp.getRightParen();
                else
                    defaultName = getLastString();
                if (string.IsNullOrEmpty(path) || defaultName != null)
                {
                    string title = defaultName != null ? path : "openFile";
                    defaultName ??= "log.txt";
                    var sd = new SaveDialog(title, defaultName, ".txt");
                    string? fName = sd.getFileName();
                    if (fName == null) return "";
                    path = sd.getDirectory() + fName;
                }
                try
                {
                    string? dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read), Encoding.UTF8);
                }
                catch (Exception e)
                {
                    interp.error("File open error \n\"" + e.Message + "\"\n");
                    return "";
                }
                return "~0~";
            }
            if (name == "close")
            {
                string f = getStringArg();
                if (f != "~0~")
                    interp.error("Invalid file variable");
                if (writer != null)
                {
                    writer.Dispose();
                    writer = null;
                }
                return "";
            }
            if (name == "openSequence")
            {
                string path = getFirstString();
                string options = interp.nextToken() == ',' ? getNextString() : "";
                interp.getRightParen();
                ImagePlus? imp = FolderOpener.open(path, options);
                imp?.Show();
                return "";
            }
            if (name == "openUrlAsString")
                return IJ.openUrlAsString(getStringArg());
            if (name == "openDialog")
            {
                string title = getStringArg();
                var od = new OpenDialog(title, null);
                string? fName = od.getFileName();
                return fName == null ? "" : od.getDirectory() + fName;
            }
            if (name == "openAsRawString")
            {
                int max = 5000;
                string path = getFirstString();
                bool specifiedMax = false;
                if (interp.nextToken() == ',')
                {
                    max = (int)getNextArg();
                    specifiedMax = true;
                }
                interp.getRightParen();
                if (string.IsNullOrEmpty(path))
                {
                    var od = new OpenDialog("Open As String", "");
                    string? fn = od.getFileName();
                    if (fn == null) return "";
                    path = od.getDirectory() + fn;
                }
                if (!File.Exists(path))
                {
                    interp.error("File not found");
                    return "";
                }
                long fileLen = new System.IO.FileInfo(path).Length;
                if (max > fileLen || (path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) && !specifiedMax))
                    max = (int)fileLen;
                byte[] buf = new byte[Math.Max(0, max)];
                using var fs = File.OpenRead(path);
                int read = fs.Read(buf, 0, buf.Length);
                char[] chars = new char[read];
                for (int i = 0; i < read; i++) chars[i] = (char)(buf[i] & 0xff);
                return new string(chars);
            }

            var args = readDotArgs();
            string p1 = args.Count > 0 ? asStr(args[0]) : "";
            string p2 = args.Count > 1 ? asStr(args[1]) : "";
            switch (name)
            {
                case "exists": return (File.Exists(p1) || Directory.Exists(p1)) ? "1" : "0";
                case "isDirectory": return Directory.Exists(p1) ? "1" : "0";
                case "isFile": return File.Exists(p1) ? "1" : "0";
                case "length":
                case "getLength":
                    return File.Exists(p1) ? new System.IO.FileInfo(p1).Length.ToString(CultureInfo.InvariantCulture) : "0";
                case "getName": return Path.GetFileName(p1);
                case "getNameWithoutExtension": return Path.GetFileNameWithoutExtension(p1);
                case "getAbsolutePath": return Path.GetFullPath(p1);
                case "getParent": return Path.GetDirectoryName(p1.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? "";
                case "getDirectory":
                    string d = Path.GetDirectoryName(p1) ?? "";
                    return string.IsNullOrEmpty(d) ? "" : d.Replace('\\', '/') + "/";
                case "mkdir":
                case "makeDirectory":
                    Directory.CreateDirectory(p1);
                    return "1";
                case "lastModified":
                    {
                        if (!File.Exists(p1) && !Directory.Exists(p1)) return "0";
                        DateTimeOffset dto = File.Exists(p1) ? File.GetLastWriteTimeUtc(p1) : Directory.GetLastWriteTimeUtc(p1);
                        return dto.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
                    }
                case "dateLastModified":
                    {
                        if (!File.Exists(p1) && !Directory.Exists(p1)) return "";
                        DateTime dt = File.Exists(p1) ? File.GetLastWriteTime(p1) : Directory.GetLastWriteTime(p1);
                        return dt.ToString("ddd MMM dd HH:mm:ss zzz yyyy", CultureInfo.InvariantCulture);
                    }
                case "delete":
                    if (File.Exists(p1)) { File.Delete(p1); return "1"; }
                    if (Directory.Exists(p1)) { Directory.Delete(p1, true); return "1"; }
                    return "0";
                case "rename":
                    if (p1 is "0" or "NaN" || p2 is "0" or "NaN") { interp.error("Invalid path"); return "0"; }
                    if (File.Exists(p1)) { File.Move(p1, p2, true); return "1"; }
                    if (Directory.Exists(p1)) { Directory.Move(p1, p2); return "1"; }
                    return "0";
                case "copy":
                    {
                        string err = Tools.copyFile(p1, p2);
                        if (!string.IsNullOrEmpty(err)) interp.error(err);
                        return "";
                    }
                case "openAsString":
                    {
                        string? s = IJ.openAsString(p1);
                        if (s != null && s.StartsWith("Error: ", StringComparison.Ordinal))
                            interp.error(s);
                        return s ?? "";
                    }
                case "saveString":
                    IJ.saveString(p1, p2);
                    return "";
                case "append":
                    {
                        string? err = IJ.append(p1, p2);
                        if (err != null) interp.error(err);
                        return "";
                    }
                default:
                    if (name.StartsWith("setDefaultDir", StringComparison.Ordinal))
                    {
                        defaultFileDir = p1;
                        OpenDialog.setDefaultDirectory(p1);
                        return "";
                    }
                    interp.error("Unrecognized File." + name + " function");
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
            if (name == "associateROIsWithSlices")
            {
                Prefs.showAllSliceOnly = getBooleanArg();
                return new Variable(double.NaN);
            }
            if (name == "restoreCentered")
            {
                RoiManager.restoreCentered(getBooleanArg());
                return new Variable(double.NaN);
            }
            if (name == "useNamesAsLabels")
            {
                Prefs.useNamesAsLabels = getBooleanArg();
                return new Variable(double.NaN);
            }
            roiManager ??= RoiManager.getInstance2() ?? new RoiManager(true);
            RoiManager rm = roiManager;
            switch (name)
            {
                case "size":
                    interp.getParens();
                    return new Variable(rm.getCount());
                case "selected":
                    interp.getParens();
                    return new Variable(rm.selected());
                case "select":
                    rm.select((int)getArg());
                    return new Variable(double.NaN);
                case "selectByName":
                    rm.select(rm.getIndex(getStringArg()));
                    return new Variable(double.NaN);
                case "setGroup":
                    {
                        int group = (int)getArg();
                        if (group < 0 || group > 255)
                            interp.error("Group out of range");
                        rm.setGroup(group);
                        return new Variable(double.NaN);
                    }
                case "selectGroup":
                    rm.selectGroup((int)getArg());
                    return new Variable(double.NaN);
                case "selectPosition":
                    rm.selectPosition((int)getFirstArg(), (int)getNextArg(), (int)getLastArg());
                    return new Variable(double.NaN);
                case "getName":
                    return new Variable(rm.getName((int)getArg()) ?? "");
                case "getIndex":
                    return new Variable(rm.getIndex(getStringArg()));
                case "setPosition":
                    {
                        int channel = (int)getFirstArg();
                        if (interp.nextToken() == ')')
                        {
                            interp.getRightParen();
                            rm.setPosition(channel);
                        }
                        else
                        {
                            int slice = (int)getNextArg();
                            int frame = (int)getLastArg();
                            rm.setPosition(channel, slice, frame);
                        }
                        return new Variable(double.NaN);
                    }
                case "multiCrop":
                    rm.multiCrop(getFirstString(), getLastString());
                    return new Variable(double.NaN);
                case "scale":
                    rm.scale(getFirstArg(), getNextArg(), getLastArg() == 1);
                    return new Variable(double.NaN);
                case "rotate":
                    {
                        double angle = getFirstArg();
                        if (interp.nextToken() == ')')
                        {
                            interp.getRightParen();
                            rm.rotate(angle);
                        }
                        else
                        {
                            rm.rotate(angle, getNextArg(), getLastArg());
                        }
                        return new Variable(double.NaN);
                    }
                case "translate":
                    rm.translate(getFirstArg(), getLastArg());
                    return new Variable(double.NaN);
                case "delete":
                    rm.delete((int)getArg());
                    return new Variable(double.NaN);
                default:
                    interp.error("Unrecognized RoiManager function: " + name);
                    return new Variable(double.NaN);
            }
        }

        private double roiManagerCall()
        {
            string cmd = getFirstString().ToLowerInvariant();
            string? arg1 = interp.nextToken() == ',' ? getNextString() : null;
            interp.getRightParen();
            roiManager ??= RoiManager.getInstance2() ?? new RoiManager(true);
            RoiManager rm = roiManager;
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

        private Color readMacroColor()
        {
            if (isStringArg())
                return Colors.decode(getString(), Color.Black);
            int rgb = (int)interp.getExpression();
            return Color.FromArgb(255, (rgb >> 16) & 0xff, (rgb >> 8) & 0xff, rgb & 0xff);
        }

        private double doOverlay()
        {
            string name = readMethodName();
            ImagePlus imp = getImage();
            switch (name)
            {
                case "lineTo":
                    {
                        if (overlayPath == null)
                        {
                            overlayPath = new GeneralPath();
                            overlayPath.moveTo(0, 0);
                        }
                        interp.getLeftParen();
                        float x = (float)interp.getExpression();
                        interp.getComma();
                        float y = (float)interp.getExpression();
                        interp.getRightParen();
                        overlayPath.lineTo(x, y);
                        return double.NaN;
                    }
                case "moveTo":
                    {
                        overlayPath ??= new GeneralPath();
                        interp.getLeftParen();
                        float x = (float)interp.getExpression();
                        interp.getComma();
                        float y = (float)interp.getExpression();
                        interp.getRightParen();
                        overlayPath.moveTo(x, y);
                        return double.NaN;
                    }
                case "drawLine":
                    {
                        overlayPath ??= new GeneralPath();
                        interp.getLeftParen();
                        float x1 = (float)interp.getExpression();
                        interp.getComma();
                        float y1 = (float)interp.getExpression();
                        interp.getComma();
                        float x2 = (float)interp.getExpression();
                        interp.getComma();
                        float y2 = (float)interp.getExpression();
                        interp.getRightParen();
                        overlayPath.moveTo(x1, y1);
                        overlayPath.lineTo(x2, y2);
                        return double.NaN;
                    }
                case "drawRect":
                case "drawEllipse":
                    {
                        addDrawingToOverlay(imp);
                        float x = (float)Math.Round(getFirstArg(), MidpointRounding.AwayFromZero);
                        float y = (float)Math.Round(getNextArg(), MidpointRounding.AwayFromZero);
                        float w = (float)Math.Round(getNextArg(), MidpointRounding.AwayFromZero);
                        float h = (float)Math.Round(getLastArg(), MidpointRounding.AwayFromZero);
                        Shape shape = name == "drawEllipse" ? new Ellipse2D.Double(x, y, w, h) : new Rectangle2D.Double(x, y, w, h);
                        addRoiToOverlay(imp, new ShapeRoi(shape));
                        return double.NaN;
                    }
                case "drawString":
                    {
                        addDrawingToOverlay(imp);
                        string text = getFirstString();
                        int x = (int)getNextArg();
                        int y = (int)getNextArg();
                        double angle = interp.nextToken() == ',' ? getLastArg() : 0.0;
                        if (interp.token != ')') interp.getRightParen();
                        Font? f = this.font ?? imp.getProcessor().getFont();
                        var roi = new TextRoi(text, x, y, f);
                        if (this.font != null && !antialiasedText)
                            roi.setAntiAlias(false);
                        roi.setAngle(angle);
                        roi.setJustification(justification);
                        if (nonScalableText)
                            roi.setNonScalable(true);
                        addRoiToOverlay(imp, roi);
                        return double.NaN;
                    }
                case "add":
                    interp.getParens();
                    addDrawingToOverlay(imp);
                    return double.NaN;
                case "show":
                    interp.getParens();
                    addDrawingToOverlay(imp);
                    if (offscreenOverlay != null)
                    {
                        imp.setOverlay(offscreenOverlay);
                        offscreenOverlay = null;
                    }
                    else
                    {
                        imp.setHideOverlay(false);
                    }
                    return double.NaN;
                case "hide":
                    interp.getParens();
                    imp.setHideOverlay(true);
                    return double.NaN;
                case "selectable":
                    {
                        bool selectable = getBooleanArg();
                        imp.getOverlay()?.selectable(selectable);
                        return double.NaN;
                    }
                case "remove":
                    interp.getParens();
                    imp.setOverlay((Overlay?)null);
                    offscreenOverlay = null;
                    return double.NaN;
                case "clear":
                    interp.getParens();
                    offscreenOverlay = null;
                    imp.getOverlay()?.clear();
                    return double.NaN;
                case "paste":
                    interp.getParens();
                    if (overlayClipboard == null)
                        interp.error("Overlay clipboard empty");
                    imp.setOverlay(overlayClipboard?.duplicate());
                    return double.NaN;
                case "pasteAndMerge":
                    // No separate merge API on Overlay in current core; replace overlay when present
                    if (interp.nextToken() == '(') interp.getParens();
                    if (overlayClipboard != null) imp.setOverlay(overlayClipboard.duplicate());
                    return double.NaN;
                case "drawLabels":
                    {
                        overlayDrawLabels = getBooleanArg();
                        Overlay? ov = imp.getOverlay();
                        if (ov != null) { ov.drawLabels(overlayDrawLabels); imp.draw(); }
                        return double.NaN;
                    }
                case "useNamesAsLabels":
                    {
                        bool useNames = getBooleanArg();
                        Overlay? ov = imp.getOverlay();
                        if (ov != null) { ov.drawNames(useNames); imp.draw(); }
                        return double.NaN;
                    }
            }

            Overlay? overlay = imp.getOverlay();
            int size = overlay != null ? overlay.size() : 0;
            switch (name)
            {
                case "size" when overlay == null:
                    interp.getParens();
                    return 0.0;
                case "hidden":
                    if (interp.nextToken() == '(') interp.getParens();
                    return overlay != null && imp.getHideOverlay() ? 1.0 : 0.0;
                case "addSelection":
                case "addRoi":
                    {
                        string? strokeColor = null;
                        double strokeWidth = double.NaN;
                        string? fillColor = null;
                        if (interp.nextToken() == '(')
                        {
                            interp.getLeftParen();
                            if (isStringArg())
                            {
                                strokeColor = getString();
                                if (interp.nextToken() == ',')
                                {
                                    interp.getComma();
                                    strokeWidth = interp.getExpression();
                                    if (interp.nextToken() == ',')
                                    {
                                        interp.getComma();
                                        fillColor = getString();
                                    }
                                }
                            }
                            interp.getRightParen();
                        }
                        Roi? roi = imp.getRoi();
                        if (roi == null)
                        {
                            interp.error("No selection");
                            return double.NaN;
                        }
                        if (offscreenOverlay != null)
                        {
                            imp.setOverlay(offscreenOverlay);
                            offscreenOverlay = null;
                            overlay = imp.getOverlay();
                        }
                        overlay ??= new Overlay();
                        if (!string.IsNullOrEmpty(strokeColor))
                        {
                            roi.setFillColor(Color.Empty);
                            roi.setStrokeColor(Colors.decode(strokeColor, Color.Black));
                        }
                        if (!double.IsNaN(strokeWidth))
                            roi.setStrokeWidth(strokeWidth);
                        if (!string.IsNullOrEmpty(fillColor))
                            roi.setFillColor(Colors.decode(fillColor, Color.Black));
                        overlay.add(roi);
                        imp.setOverlay(overlay);
                        return double.NaN;
                    }
                case "setPosition":
                    {
                        addDrawingToOverlay(imp);
                        int c = 0, z = 0, t = 0, nargs = 1;
                        int n = (int)getFirstArg();
                        if (interp.nextToken() == ',')
                        {
                            nargs = 3;
                            c = n;
                            z = (int)getNextArg();
                            t = (int)getLastArg();
                        }
                        else
                        {
                            interp.getRightParen();
                        }
                        Overlay? ov = overlay ?? offscreenOverlay;
                        if (ov == null) { interp.error("No overlay"); return double.NaN; }
                        if (ov.size() == 0) return double.NaN;
                        if (nargs == 1) ov.get(ov.size() - 1).setPosition(n);
                        else ov.get(ov.size() - 1).setPosition(c, z, t);
                        return double.NaN;
                    }
                case "setFillColor":
                    {
                        interp.getLeftParen();
                        Color color = readMacroColor();
                        interp.getRightParen();
                        Overlay? ov = overlay ?? offscreenOverlay;
                        if (ov == null) { interp.error("No overlay"); return double.NaN; }
                        if (ov.size() > 0) ov.get(ov.size() - 1).setFillColor(color);
                        return double.NaN;
                    }
                case "indexAt":
                    {
                        int x = (int)getFirstArg();
                        int y = (int)getLastArg();
                        return overlay != null ? overlay.indexAt(x, y) : -1;
                    }
                case "getType":
                    {
                        int index = (int)getArg();
                        if (overlay == null || index == -1) return -1;
                        checkIndex(index, 0, size - 1);
                        return overlay.get(index).getType();
                    }
            }

            if (overlay == null)
            {
                interp.error("No overlay");
                return double.NaN;
            }

            switch (name)
            {
                case "size":
                case "getSize":
                    interp.getParens();
                    return size;
                case "copy":
                    interp.getParens();
                    overlayClipboard = imp.getOverlay()?.duplicate();
                    return double.NaN;
                case "update":
                    {
                        int index = (int)getArg();
                        checkIndex(index, 0, size - 1);
                        overlay.set(imp.getRoi(), index);
                        return double.NaN;
                    }
                case "removeSelection":
                case "removeRoi":
                    {
                        int index = (int)getArg();
                        checkIndex(index, 0, size - 1);
                        overlay.remove(index);
                        imp.draw();
                        return double.NaN;
                    }
                case "activateSelection":
                case "activateSelectionAndWait":
                case "activateRoi":
                    {
                        int index = (int)getArg();
                        checkIndex(index, 0, size - 1);
                        Roi roi = overlay.get(index);
                        if (roi == null) return double.NaN;
                        if (imp.getStackSize() > 1)
                        {
                            if (imp.isHyperStack() && roi.hasHyperStackPosition())
                            {
                                int c = roi.getCPosition();
                                int z = roi.getZPosition();
                                int t = roi.getTPosition();
                                imp.setPosition(c > 0 ? c : imp.getChannel(), z > 0 ? z : imp.getSlice(), t > 0 ? t : imp.getFrame());
                            }
                            else if (roi.getPosition() > 0)
                            {
                                imp.setSlice(roi.getPosition());
                            }
                        }
                        imp.setRoi(roi, !Interpreter.isBatchMode());
                        return double.NaN;
                    }
                case "moveSelection":
                    {
                        int index = (int)getFirstArg();
                        int x = (int)getNextArg();
                        int y = (int)getLastArg();
                        checkIndex(index, 0, size - 1);
                        overlay.get(index).setLocation(x, y);
                        imp.draw();
                        return double.NaN;
                    }
                case "measure":
                    {
                        if (interp.nextToken() == '(') interp.getParens();
                        ResultsTable rt = overlay.measure(imp);
                        if (IJ.GetInstance() == null) Analyzer.setResultsTable(rt);
                        else rt.show("Results");
                        return double.NaN;
                    }
                case "fill":
                    {
                        interp.getLeftParen();
                        Color fg = readMacroColor();
                        Color? bg = null;
                        if (interp.nextToken() != ')')
                        {
                            interp.getComma();
                            bg = readMacroColor();
                        }
                        interp.getRightParen();
                        overlay.fill(imp, fg, bg ?? Color.Empty);
                        return double.NaN;
                    }
                case "flatten":
                    if (interp.nextToken() == '(') interp.getParens();
                    IJ.runPlugIn("ij.plugin.OverlayCommands", "flatten");
                    return double.NaN;
                case "setLabelFontSize":
                    {
                        int fontSize = (int)getFirstArg();
                        string? options = interp.nextToken() != ')' ? getLastString() : null;
                        if (options == null) interp.getRightParen();
                        overlay.setLabelFontSize(fontSize, options);
                        return double.NaN;
                    }
                case "setLabelColor":
                    {
                        interp.getLeftParen();
                        Color color = readMacroColor();
                        if (interp.nextToken() == ',')
                        {
                            interp.getComma();
                            _ = readMacroColor();
                            overlay.drawBackgrounds(true);
                        }
                        interp.getRightParen();
                        overlay.setLabelColor(color);
                        overlay.drawLabels(true);
                        return double.NaN;
                    }
                case "setStrokeColor":
                    {
                        interp.getLeftParen();
                        Color color = readMacroColor();
                        interp.getRightParen();
                        overlay.setStrokeColor(color);
                        return double.NaN;
                    }
                case "setStrokeWidth":
                    overlay.setStrokeWidth(getArg());
                    return double.NaN;
                case "removeRois":
                    overlay.remove(getStringArg());
                    return double.NaN;
                case "getBounds":
                    {
                        int index = (int)getFirstArg();
                        Variable xVar = getNextVariable();
                        Variable yVar = getNextVariable();
                        Variable wVar = getNextVariable();
                        Variable hVar = getLastVariable();
                        checkIndex(index, 0, size - 1);
                        Roi roi = overlay.get(index);
                        if (roi == null) return double.NaN;
                        RectangleF r = roi.getFloatBounds();
                        xVar.setValue(r.X);
                        yVar.setValue(r.Y);
                        wVar.setValue(r.Width);
                        hVar.setValue(r.Height);
                        return double.NaN;
                    }
                case "cropAndSave":
                    imp.cropAndSave(overlay.toArray(), getFirstString(), getLastString());
                    return double.NaN;
                case "xor":
                    {
                        double[] arg = getFirstArray();
                        interp.getRightParen();
                        int[] indexes = new int[arg.Length];
                        for (int i = 0; i < arg.Length; i++) indexes[i] = (int)arg[i];
                        imp.setRoi(Roi.xor(overlay.toArray(indexes)));
                        return double.NaN;
                    }
                default:
                    interp.error("Unrecognized Overlay function name: " + name);
                    return double.NaN;
            }
        }

        private void addDrawingToOverlay(ImagePlus imp)
        {
            if (overlayPath == null) return;
            Roi roi = new ShapeRoi(overlayPath);
            overlayPath = null;
            addRoiToOverlay(imp, roi);
        }

        private void addRoiToOverlay(ImagePlus imp, Roi roi)
        {
            Overlay? ov = imp.getOverlay();
            if (ov == null)
            {
                offscreenOverlay ??= new Overlay();
                ov = offscreenOverlay;
            }
            if (globalColor != Color.Empty)
                roi.setStrokeColor(globalColor);
            roi.setStrokeWidth(getProcessor().getLineWidth());
            ov.add(roi);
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
            switch (name)
            {
                case "pad":
                    {
                        int intArg = 0;
                        string? stringArg = null;
                        interp.getLeftParen();
                        if (isStringArg())
                            stringArg = getString();
                        else
                            intArg = (int)interp.getExpression();
                        int digits = (int)getLastArg();
                        return stringArg != null ? IJ.pad(stringArg, digits) : IJ.pad(intArg, digits);
                    }
                case "deleteRows":
                    {
                        int row1 = (int)getFirstArg();
                        int row2 = (int)getLastArg();
                        IJ.deleteRows(row1, row2);
                        return "";
                    }
                case "renameResults":
                    {
                        string arg1 = getFirstString();
                        string? arg2 = null;
                        if (interp.nextToken() == ')')
                            interp.getRightParen();
                        else
                            arg2 = getLastString();
                        if (resultsPending)
                        {
                            ResultsTable rt = Analyzer.getResultsTable();
                            if (rt != null && rt.size() > 0)
                                rt.show("Results");
                            resultsPending = false;
                        }
                        if (arg2 != null) IJ.renameResults(arg1, arg2);
                        else IJ.renameResults(arg1);
                        return "";
                    }
                case "checksum":
                    {
                        string method = getFirstString().ToUpperInvariant();
                        string src = getLastString();
                        if (method.Contains("FILE", StringComparison.Ordinal) && method.Contains("MD5", StringComparison.Ordinal))
                            return Tools.getHash("MD5", true, src);
                        if (method.Contains("STRING", StringComparison.Ordinal) && method.Contains("MD5", StringComparison.Ordinal))
                            return Tools.getHash("MD5", false, src);
                        if (method.Contains("FILE", StringComparison.Ordinal) && method.Contains("SHA-256", StringComparison.Ordinal))
                            return Tools.getHash("SHA-256", true, src);
                        if (method.Contains("STRING", StringComparison.Ordinal) && method.Contains("SHA-256", StringComparison.Ordinal))
                            return Tools.getHash("SHA-256", false, src);
                        interp.error("must contain 'file' or 'string' and 'MD5' or 'SHA-256'");
                        return "0";
                    }
                case "log":
                    IJ.log(getStringArg());
                    return "";
                case "freeMemory":
                    interp.getParens();
                    return IJ.freeMemory();
                case "currentMemory":
                    interp.getParens();
                    return IJ.currentMemory().ToString(CultureInfo.InvariantCulture);
                case "maxMemory":
                    interp.getParens();
                    return IJ.maxMemory().ToString(CultureInfo.InvariantCulture);
                case "getToolName":
                    interp.getParens();
                    return IJ.getToolName();
                case "redirectErrorMessages":
                    interp.getParens();
                    IJ.redirectErrorMessages();
                    return "";
                case "getFullVersion":
                    interp.getParens();
                    return IJ.getFullVersion();
                case "getDir":
                case "getDirectory":
                    {
                        var args = readDotArgs();
                        return IJ.getDirectory(args.Count > 0 ? asStr(args[0]) : "") ?? "";
                    }
                default:
                    interp.error("Unrecognized IJ function name");
                    return "";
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
            if (name == "create")
            {
                string title = getFirstString();
                string xLabel = getNextString();
                string yLabel = getNextString();
                double[]? x = null, y = null;
                if (interp.nextToken() != ')')
                {
                    x = getNextArray();
                    if (interp.nextToken() == ')')
                    {
                        y = x;
                        x = new double[y.Length];
                        for (int i = 0; i < y.Length; i++) x[i] = i;
                    }
                    else
                    {
                        y = getNextArray();
                    }
                }
                interp.getRightParen();
                plot = new Plot(title, xLabel, yLabel, x, y);
                return double.NaN;
            }
            if (name == "getValues")
            {
                Variable xvar = getFirstArrayVariable();
                Variable yvar = getLastArrayVariable();
                ImagePlus imp = getImage();
                float[] xvalues = imp.getProperty("XValues") as float[] ?? Array.Empty<float>();
                float[] yvalues = imp.getProperty("YValues") as float[] ?? Array.Empty<float>();
                if (xvalues.Length == 0)
                {
                    Form? win = imp.getWindow();
                    if (win is PlotWindow pw)
                    {
                        xvalues = pw.getXValues();
                        yvalues = pw.getYValues();
                    }
                    else if (win is HistogramWindow hw)
                    {
                        double[] hx = hw.getXValues();
                        int[] hy = hw.getHistogram();
                        xvalues = hx.Select(v => (float)v).ToArray();
                        yvalues = hy.Select(v => (float)v).ToArray();
                    }
                    else if (imp.getPlot() is Plot p)
                    {
                        xvalues = p.getXValues();
                        yvalues = p.getYValues();
                    }
                }
                xvar.setArray(xvalues.Select(v => new Variable(v)).ToArray());
                yvar.setArray(yvalues.Select(v => new Variable(v)).ToArray());
                return double.NaN;
            }
            if (name is "showValues" or "showValuesWithLabels")
            {
                bool useLabels = name == "showValuesWithLabels";
                string title = "Results";
                if (interp.nextToken() == '(')
                {
                    interp.getLeftParen();
                    if (interp.nextToken() != ')') title = getString();
                    interp.getRightParen();
                }
                ImagePlus imp = getImage();
                Form? win = imp.getWindow();
                Plot? p = win is PlotWindow pw ? pw.getPlot() : imp.getPlot();
                if (p == null) { interp.error("No plot window"); return double.NaN; }
                ResultsTable rt = useLabels ? p.getResultsTableWithLabels() : p.getResultsTable(true);
                tables[title] = rt;
                rt.show(title);
                return double.NaN;
            }

            Plot? currentPlot = plot ?? WindowManager.getCurrentImage()?.getProperty(Plot.PROPERTY_KEY) as Plot;
            if (currentPlot == null)
            {
                interp.error("No plot window and no plot under construction");
                return double.NaN;
            }

            switch (name)
            {
                case "setFrameSize":
                    currentPlot.setFrameSize((int)getFirstArg(), (int)getLastArg());
                    return double.NaN;
                case "setLimits":
                    currentPlot.setLimits(getFirstArg(), getNextArg(), getNextArg(), getLastArg());
                    return double.NaN;
                case "setLimitsToFit":
                    interp.getParens();
                    currentPlot.setLimitsToFit(true);
                    return double.NaN;
                case "setLogScaleX":
                    if (interp.nextNextToken() == ')') { interp.getParens(); currentPlot.setAxisXLog(true); }
                    else currentPlot.setAxisXLog(getBooleanArg());
                    currentPlot.updateImage();
                    return double.NaN;
                case "setLogScaleY":
                    if (interp.nextNextToken() == ')') { interp.getParens(); currentPlot.setAxisYLog(true); }
                    else currentPlot.setAxisYLog(getBooleanArg());
                    currentPlot.updateImage();
                    return double.NaN;
                case "getLimits":
                    {
                        double[] limits = currentPlot.getLimits();
                        getFirstVariable().setValue(limits[0]);
                        getNextVariable().setValue(limits[1]);
                        getNextVariable().setValue(limits[2]);
                        getLastVariable().setValue(limits[3]);
                        return double.NaN;
                    }
                case "freeze":
                    currentPlot.setFrozen(getBooleanArg());
                    return double.NaN;
                case "removeNaNs":
                    interp.getParens();
                    currentPlot.removeNaNs();
                    return double.NaN;
                case "addLegend":
                case "setLegend":
                    {
                        string labels = getFirstString();
                        string options = interp.nextToken() != ')' ? getLastString() : "auto";
                        if (options == "auto" && interp.token != ')') interp.getRightParen();
                        currentPlot.setColor(Color.Black);
                        currentPlot.setLineWidth(1);
                        currentPlot.addLegend(labels, options);
                        return double.NaN;
                    }
                case "setStyle":
                    {
                        int index = (int)getFirstArg();
                        if (index < 0 || index >= currentPlot.getNumPlotObjects()) interp.error("Index out of bounds");
                        currentPlot.setStyle(index, getLastString());
                        if (plot == null) currentPlot.updateImage();
                        return double.NaN;
                    }
                case "makeHighResolution":
                    {
                        string title = getFirstString();
                        double scale = getNextArg();
                        bool aa = true;
                        if (interp.nextToken() != ')')
                        {
                            if (getLastString().Contains("disable", StringComparison.OrdinalIgnoreCase)) aa = false;
                        }
                        else interp.getRightParen();
                        currentPlot.makeHighResolution(title, (float)scale, aa, true);
                        return double.NaN;
                    }
                case "setColor":
                    {
                        interp.getLeftParen();
                        Color c1 = readMacroColor();
                        Color c2 = c1;
                        bool hasTwo = interp.nextToken() != ')';
                        if (hasTwo) { interp.getComma(); c2 = readMacroColor(); }
                        interp.getRightParen();
                        if (hasTwo) currentPlot.setColor(c1, c2);
                        else currentPlot.setColor(c1);
                        return double.NaN;
                    }
                case "setBackgroundColor":
                    interp.getLeftParen();
                    Color bg = readMacroColor();
                    interp.getRightParen();
                    currentPlot.setBackgroundColor(bg);
                    return double.NaN;
                case "setFontSize":
                case "setAxisLabelSize":
                    {
                        float size = (float)getFirstArg();
                        int style = -1;
                        if (interp.nextToken() != ')')
                        {
                            string opts = getNextString().ToLowerInvariant();
                            style = 0;
                            if (opts.Contains("bold", StringComparison.Ordinal)) style |= (int)FontStyle.Bold;
                            if (opts.Contains("ital", StringComparison.Ordinal)) style |= (int)FontStyle.Italic;
                        }
                        interp.getRightParen();
                        if (name == "setAxisLabelSize") currentPlot.setAxisLabelFont(style, size);
                        else currentPlot.setFont(style, size);
                        currentPlot.updateImage();
                        return double.NaN;
                    }
                case "setXYLabels":
                    currentPlot.setXYLabels(getFirstString(), getLastString());
                    currentPlot.updateImage();
                    return double.NaN;
                case "setFormatFlags":
                    {
                        string flagString = getStringArg();
                        try
                        {
                            currentPlot.setFormatFlags(Convert.ToInt32(flagString, 2));
                            currentPlot.updateImage();
                        }
                        catch (Exception) { interp.error("Plot format flags not binary"); }
                        return double.NaN;
                    }
                case "useTemplate":
                case "addFromPlot":
                    {
                        interp.getLeftParen();
                        ImagePlus? sourceImp = isStringArg()
                            ? WindowManager.getImage(getString())
                            : WindowManager.getImage((int)interp.getExpression());
                        if (sourceImp == null) { interp.error("Plot source image not found"); return double.NaN; }
                        Plot? sourcePlot = sourceImp.getProperty(Plot.PROPERTY_KEY) as Plot;
                        if (sourcePlot == null) { interp.error("No plot: " + sourceImp.getTitle()); return double.NaN; }
                        if (name == "addFromPlot")
                        {
                            int objectIndex = (int)getNextArg();
                            currentPlot.addObjectFromPlot(sourcePlot, objectIndex);
                            currentPlot.updateImage();
                        }
                        else currentPlot.useTemplate(sourcePlot);
                        interp.getRightParen();
                        return double.NaN;
                    }
                case "setOptions":
                    currentPlot.setOptions(getStringArg());
                    currentPlot.updateImage();
                    return double.NaN;
                case "getFrameBounds":
                    {
                        Rectangle r = currentPlot.getDrawingFrame();
                        getFirstVariable().setValue(r.X);
                        getNextVariable().setValue(r.Y);
                        getNextVariable().setValue(r.Width);
                        getLastVariable().setValue(r.Height);
                        return double.NaN;
                    }
                case "objectCount":
                case "getNumObjects":
                    if (interp.nextToken() == '(') interp.getParens();
                    return currentPlot.getNumPlotObjects();
                case "add":
                    {
                        string shape = getFirstString();
                        int what = Plot.toShape(shape);
                        double[] x = getNextArray();
                        double[] y;
                        double[]? errorBars = null;
                        string? label = null;
                        if (interp.nextToken() == ')')
                        {
                            y = x;
                            x = new double[y.Length];
                            for (int i = 0; i < y.Length; i++) x[i] = i;
                        }
                        else
                        {
                            interp.getComma();
                            y = getNumericArray();
                            if (interp.nextToken() != ')')
                            {
                                interp.getComma();
                                if (isArrayArg()) errorBars = getNumericArray();
                                else label = getString();
                            }
                        }
                        interp.getRightParen();
                        if (what == -1) currentPlot.addErrorBars(y);
                        else if (what == -2) currentPlot.addHorizontalErrorBars(y);
                        else if (errorBars != null) currentPlot.addPoints(x, y, errorBars, what);
                        else currentPlot.add(shape, x, y);
                        if (label != null) currentPlot.setLabel(-1, label);
                        return double.NaN;
                    }
                case "replace":
                    currentPlot.replace((int)getFirstArg(), getNextString(), getNextArray(), getLastArray());
                    return double.NaN;
                case "addText":
                case "drawLabel":
                    {
                        string str = getFirstString();
                        double x = getNextArg();
                        double y = getLastArg();
                        currentPlot.setJustification(justification);
                        currentPlot.addLabel(x, y, str);
                        return double.NaN;
                    }
                case "enableLive":
                    {
                        bool b = getBooleanArg();
                        ImagePlus? imp = currentPlot.getImagePlus();
                        if (imp?.getWindow() is PlotWindow pw) pw.enableLivePlot(b);
                        return double.NaN;
                    }
                case "update":
                    {
                        if (currentPlot == plot)
                        {
                            ImagePlus? plotImage = WindowManager.getImage(plotID);
                            if (plotImage?.getWindow() is PlotWindow pw) pw.drawPlot(plot);
                            else
                            {
                                PlotWindow? pw2 = plot.show();
                                if (pw2 != null) plotID = pw2.getImagePlus().getID();
                            }
                        }
                        else currentPlot.updateImage();
                        plot = null;
                        interp.getParens();
                        return double.NaN;
                    }
            }

            if (plot == null)
            {
                interp.error("No plot defined");
                return double.NaN;
            }

            switch (name)
            {
                case "show":
                    {
                        PlotWindow? pw = plot.show();
                        if (pw != null) plotID = pw.getImagePlus().getID();
                        plot = null;
                        interp.getParens();
                        return double.NaN;
                    }
                case "drawLine":
                    plot.drawLine(getFirstArg(), getNextArg(), getNextArg(), getLastArg());
                    return double.NaN;
                case "drawNormalizedLine":
                    plot.drawNormalizedLine(getFirstArg(), getNextArg(), getNextArg(), getLastArg());
                    return double.NaN;
                case "drawVectors":
                    plot.drawVectors(getFirstArray(), getNextArray(), getNextArray(), getLastArray());
                    return double.NaN;
                case "drawShapes":
                    {
                        string type = getFirstString().ToLowerInvariant();
                        int nCoords = type.Contains("rectangles", StringComparison.Ordinal) ? 4
                            : type.Contains("boxes", StringComparison.Ordinal) ? 6 : 0;
                        if (nCoords == 0) { interp.error("Must contain 'rectangles' or 'boxes'"); return double.NaN; }
                        double[][]? arr2D = null;
                        int nBoxes = 0;
                        for (int jj = 0; jj < nCoords; jj++)
                        {
                            interp.getToken();
                            if (interp.token == ',')
                            {
                                double[] arr;
                                if (!isArrayArg()) { interp.putTokenBack(); arr = new[] { getNextArg() }; }
                                else { interp.putTokenBack(); arr = getNextArray(); }
                                nBoxes = arr.Length;
                                if (jj > 0 && arr2D != null && arr2D[0].Length != nBoxes)
                                {
                                    interp.error("Arrays must have same length (" + nBoxes + ")");
                                    return double.NaN;
                                }
                                arr2D ??= new double[nCoords][];
                                arr2D[jj] = arr;
                            }
                        }
                        interp.getRightParen();
                        var shapeData = new ArrayList();
                        if (arr2D != null)
                        {
                            for (int box = 0; box < nBoxes; box++)
                            {
                                float[] coords = new float[nCoords];
                                for (int coord = 0; coord < nCoords; coord++)
                                    coords[coord] = (float)(arr2D[coord]?[box] ?? 0.0);
                                shapeData.Add(coords);
                            }
                        }
                        plot.drawShapes(type, shapeData);
                        return double.NaN;
                    }
                case "drawGrid":
                    interp.getParens();
                    plot.drawShapes("redraw_grid", null);
                    return double.NaN;
                case "addHistogram":
                    {
                        interp.getLeftParen();
                        double[] arrD = getNumericArray();
                        interp.getComma();
                        double binWidth = interp.getExpression();
                        double binCenter = 0.0;
                        interp.getToken();
                        if (interp.token == ',') binCenter = interp.getExpression();
                        else interp.putTokenBack();
                        interp.getRightParen();
                        plot.addHistogram(arrD, binWidth, binCenter);
                        return double.NaN;
                    }
                case "appendToStack":
                    interp.getParens();
                    plot.appendToStack();
                    return double.NaN;
                default:
                    if (name.StartsWith("setLineWidth", StringComparison.Ordinal))
                    {
                        plot.setLineWidth((float)getArg());
                        return double.NaN;
                    }
                    if (name.StartsWith("setJustification", StringComparison.Ordinal))
                    {
                        string j = getStringArg().ToLowerInvariant();
                        justification = j switch
                        {
                            "center" => ImageProcessor.CENTER_JUSTIFY,
                            "right" => ImageProcessor.RIGHT_JUSTIFY,
                            _ => ImageProcessor.LEFT_JUSTIFY
                        };
                        return double.NaN;
                    }
                    interp.error("Unrecognized plot function: " + name);
                    return double.NaN;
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

        private static Type? resolveJavaOrDotNetType(string className)
        {
            if (string.IsNullOrWhiteSpace(className)) return null;
            var asm = typeof(IJ).Assembly;
            Type? exact = asm.GetType(className, false, true);
            if (exact != null) return exact;

            string[] parts = className.Split('.');
            if (parts.Length == 0) return null;
            if (parts[0].Equals("ij", StringComparison.OrdinalIgnoreCase))
            {
                parts[0] = "ImageK";
                for (int i = 1; i < parts.Length - 1; i++)
                {
                    parts[i] = parts[i].ToLowerInvariant() switch
                    {
                        "plugin" => "Plugin",
                        "filter" => "Filter",
                        "frame" => "Frame",
                        "tool" => "Tool",
                        "gui" => "Gui",
                        "io" => "IO",
                        "process" => "Process",
                        "measure" => "Measure",
                        "util" => "Util",
                        "macro" => "Macros",
                        "text" => "Text",
                        _ => char.ToUpperInvariant(parts[i][0]) + parts[i][1..]
                    };
                }
            }
            string mapped = string.Join(".", parts);
            return asm.GetType(mapped, false, true);
        }

        private string callExtensionOrStatic()
        {
            string fullName = getFirstString();
            int dot = fullName.LastIndexOf('.');
            if (dot < 0)
            {
                interp.error("'classname.methodname' expected");
                return "";
            }
            string className = fullName.Substring(0, dot);
            string methodName = fullName.Substring(dot + 1);

            var argList = new List<string>();
            while (interp.nextToken() == ',')
                argList.Add(getNextString());
            interp.getRightParen();
            string[] rawArgs = argList.ToArray();

            Type? targetType = resolveJavaOrDotNetType(className);
            if (targetType == null)
            {
                interp.error("Could not load class " + className);
                return "";
            }

            MethodInfo[] methods = targetType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == methodName && m.GetParameters().Length == rawArgs.Length)
                .ToArray();

            MethodInfo? matched = null;
            object?[] invokeArgs = Array.Empty<object?>();

            // 1. Exact string parameter match
            foreach (MethodInfo m in methods)
            {
                if (m.GetParameters().All(p => p.ParameterType == typeof(string)))
                {
                    matched = m;
                    invokeArgs = rawArgs.Cast<object?>().ToArray();
                    break;
                }
            }

            // 2. Fallback matching Java Functions.call(): convert numeric strings to int/double when appropriate
            if (matched == null && rawArgs.Length > 0)
            {
                foreach (MethodInfo m in methods)
                {
                    var ps = m.GetParameters();
                    var converted = new object?[rawArgs.Length];
                    bool ok = true;
                    for (int i = 0; i < ps.Length; i++)
                    {
                        Type pt = ps[i].ParameterType;
                        if (pt == typeof(string))
                        {
                            converted[i] = rawArgs[i];
                        }
                        else if (pt == typeof(int) && !double.IsNaN(Tools.parseDouble(rawArgs[i])))
                        {
                            converted[i] = (int)Tools.parseDouble(rawArgs[i]);
                        }
                        else if (pt == typeof(double) && !double.IsNaN(Tools.parseDouble(rawArgs[i])))
                        {
                            converted[i] = Tools.parseDouble(rawArgs[i]);
                        }
                        else
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (ok)
                    {
                        matched = m;
                        invokeArgs = converted;
                        break;
                    }
                }
            }

            if (matched == null)
            {
                interp.error("Could not find the method " + methodName + " with " + rawArgs.Length + " parameter(s) in class " + className);
                return "";
            }

            try
            {
                object? res = matched.Invoke(null, invokeArgs);
                return res?.ToString() ?? "";
            }
            catch (TargetInvocationException tie)
            {
                interp.error(tie.InnerException?.Message ?? tie.Message);
                return "";
            }
            catch (Exception e)
            {
                interp.error(e.Message);
                return "";
            }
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
