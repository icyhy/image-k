using System;
using System.Collections;
using System.Globalization;
using static ImageK.Macros.MacroConstants;

namespace ImageK.Macros
{
    /// <summary>
    /// An object of this type is a tokenized macro file and the associated symbol table.
    /// </summary>
    public class Program
    {
        private int maxSymbols = 500;
        private int maxProgramSize = 650;
        private int pc = -1;

        public int stLoc = -1;
        public int symTabLoc;
        public Symbol[] table;
        public static Symbol[]? systemTable;
        public int[] code;
        public int[] lineNumbers;
        public Variable[]? globals;
        public bool hasVars, hasFunctions;
        public int macroCount;
        public Hashtable? menus;
        public bool queueCommands;
        public Hashtable? extensionRegistry;

        public Program()
        {
            table = new Symbol[maxSymbols];
            code = new int[maxProgramSize];
            lineNumbers = new int[maxProgramSize];

            if (systemTable != null)
            {
                if (systemTable.Length > table.Length)
                    enlargeSymbolTable();
                stLoc = systemTable.Length - 1;
                for (int i = 0; i <= stLoc; i++)
                    table[i] = systemTable[i];
            }
            else
            {
                addKeywords();
                addFunctions();
                addNumericFunctions();
                addStringFunctions();
                addArrayFunctions();
                addVariableFunctions();
                systemTable = new Symbol[stLoc + 1];
                for (int i = 0; i <= stLoc; i++)
                    systemTable[i] = table[i];
            }
            if (IJ.debugMode) IJ.log("Symbol table: " + (stLoc + 1) + "  " + table.Length + "  " + systemTable.Length);
        }

        public int[] getCode() => code;

        public Symbol[] getSymbolTable() => table;

        private void addKeywords()
        {
            for (int i = 0; i < keywords.Length; i++)
                addSymbol(new Symbol(keywordIDs[i], keywords[i]));
        }

        private void addFunctions()
        {
            for (int i = 0; i < functions.Length; i++)
                addSymbol(new Symbol(functionIDs[i], functions[i]));
        }

        private void addNumericFunctions()
        {
            for (int i = 0; i < numericFunctions.Length; i++)
                addSymbol(new Symbol(numericFunctionIDs[i], numericFunctions[i]));
        }

        private void addStringFunctions()
        {
            for (int i = 0; i < stringFunctions.Length; i++)
                addSymbol(new Symbol(stringFunctionIDs[i], stringFunctions[i]));
        }

        private void addArrayFunctions()
        {
            for (int i = 0; i < arrayFunctions.Length; i++)
                addSymbol(new Symbol(arrayFunctionIDs[i], arrayFunctions[i]));
        }

        private void addVariableFunctions()
        {
            for (int i = 0; i < variableFunctions.Length; i++)
                addSymbol(new Symbol(variableFunctionIDs[i], variableFunctions[i]));
        }

        public void addSymbol(Symbol sym)
        {
            stLoc++;
            if (stLoc == table.Length)
                enlargeSymbolTable();
            table[stLoc] = sym;
        }

        private void enlargeSymbolTable()
        {
            int newSize = Math.Max(maxSymbols * 2, systemTable != null ? systemTable.Length + 64 : 500);
            Symbol[] tmp = new Symbol[newSize];
            Array.Copy(table, 0, tmp, 0, Math.Min(table.Length, maxSymbols));
            table = tmp;
            maxSymbols = newSize;
            if (IJ.debugMode) IJ.log("enlargeSymbolTable: " + table.Length);
        }

        public void addToken(int tok, int lineNumber)
        {
            pc++;
            if (pc == code.Length)
            {
                int[] tmp = new int[maxProgramSize * 2];
                Array.Copy(code, 0, tmp, 0, maxProgramSize);
                code = tmp;
                tmp = new int[maxProgramSize * 2];
                Array.Copy(lineNumbers, 0, tmp, 0, maxProgramSize);
                lineNumbers = tmp;
                maxProgramSize *= 2;
            }
            code[pc] = tok;
            lineNumbers[pc] = lineNumber;
        }

        /// <summary>Looks up a word in the symbol table. Returns null if not found.</summary>
        public Symbol? lookupWord(string str)
        {
            for (int i = 0; i <= stLoc; i++)
            {
                Symbol symbol = table[i];
                if (symbol.type != STRING_CONSTANT && string.Equals(str, symbol.str, StringComparison.Ordinal))
                {
                    symTabLoc = i;
                    return symbol;
                }
            }
            return null;
        }

        internal void saveGlobals(Interpreter interp)
        {
            if (interp.topOfStack == -1)
                return;
            int n = interp.topOfStack + 1;
            globals = new Variable[n];
            for (int i = 0; i < n; i++)
                globals[i] = interp.stack[i];
        }

        public void dumpSymbolTable()
        {
            IJ.log("");
            IJ.log("Symbol Table");
            for (int i = 0; i <= stLoc; i++)
            {
                Symbol symbol = table[i];
                if (symbol == null)
                    break;
                IJ.log(i + " " + symbol);
            }
        }

        public void dumpProgram()
        {
            IJ.log("");
            IJ.log("Tokenized Program");
            for (int i = 0; i <= pc; i++)
                IJ.log(i + "\t " + lineNumbers[i] + "   " + (code[i] & TOK_MASK) + "   " + decodeToken(code[i]));
        }

        public Variable[]? getGlobals() => globals;

        public bool hasVarsFunc() => hasVars;

        public int getMacroCount() => macroCount;

        public string decodeToken(int token)
        {
            return decodeToken(token & TOK_MASK, token >> TOK_SHIFT);
        }

        public string decodeToken(int token, int address)
        {
            string str;
            switch (token)
            {
                case WORD:
                case PREDEFINED_FUNCTION:
                case NUMERIC_FUNCTION:
                case STRING_FUNCTION:
                case ARRAY_FUNCTION:
                case VARIABLE_FUNCTION:
                case USER_FUNCTION:
                    str = table[address]?.str ?? "";
                    break;
                case STRING_CONSTANT:
                    str = "\"" + (table[address]?.str ?? "") + "\"";
                    break;
                case NUMBER:
                    double v = table[address].value;
                    if (!double.IsNaN(v) && !double.IsInfinity(v) && (int)v == v)
                        str = IJ.d2s(v, 0);
                    else
                        str = v.ToString(CultureInfo.InvariantCulture);
                    break;
                case EOF:
                    str = "EOF";
                    break;
                default:
                    if (token < 32)
                    {
                        str = token switch
                        {
                            PLUS_PLUS => "++",
                            MINUS_MINUS => "--",
                            PLUS_EQUAL => "+=",
                            MINUS_EQUAL => "-=",
                            MUL_EQUAL => "*=",
                            DIV_EQUAL => "/=",
                            LOGICAL_AND => "&&",
                            LOGICAL_OR => "||",
                            EQ => "==",
                            NEQ => "!=",
                            GT => ">",
                            GTE => ">=",
                            LT => "<",
                            LTE => "<=",
                            SHIFT_RIGHT => ">>",
                            SHIFT_LEFT => "<<",
                            _ => "",
                        };
                    }
                    else if (token >= 200)
                    {
                        str = table[address]?.str ?? "";
                    }
                    else
                    {
                        str = ((char)token).ToString();
                    }
                    break;
            }
            return str;
        }

        public Hashtable? getMenus() => menus;

        public bool hasWord(string word)
        {
            for (int i = 0; i < code.Length; i++)
            {
                int tok = code[i];
                if (tok <= 127) continue;
                if (tok == EOF) return false;
                int tokenAddress = tok >> TOK_SHIFT;
                string? s = table[tokenAddress]?.str;
                if (s != null && s.Equals(word, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public int getSize() => pc;

        public override string ToString()
        {
            return "pgm[code=" + (code != null ? code.Length.ToString() : "null") + " tab=" + (table != null ? table.Length.ToString() : "null") + "]";
        }
    }
}
