using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using ImageK.Exceptions;
using ImageK.Gui;
using ImageK.Measure;
using ImageK.Plugin.Frame;
using ImageK.Process;
using ImageK.Util;
using static ImageK.Macros.MacroConstants;

namespace ImageK.Macros
{
    /// <summary>
    /// This is the recursive descent parser/interpreter for the ImageJ macro language.
    /// </summary>
    public class Interpreter
    {
        public const int STACK_SIZE = 1000;
        public const int MAX_ARGS = 20;

        public int pc;
        public int token;
        public int tokenAddress;
        public double tokenValue;
        public string? tokenString;
        public bool looseSyntax = true;
        public int lineNumber;
        public bool statusUpdated;
        public bool showingProgress;
        public bool keysSet;
        public bool checkingType;
        public int prefixValue;

        public Variable?[]? stack;
        public int topOfStack = -1;
        public int topOfGlobals = -1;
        public int startOfLocals = 0;

        private static volatile Interpreter? instance;
        private static volatile Interpreter? previousInstance;
        public static bool batchMode;
        private static ArrayList? imageTable;
        private static ArrayList? imageActivations;

        public volatile bool done;
        public Program pgm = null!;
        public Functions func = null!;
        public bool inFunction;
        public string? macroName;
        public string? argument;
        public string? returnValue;
        public bool calledMacro;
        public bool batchMacro;
        public double[]? rgbWeights;
        public bool inPrint;
        private static string? additionalFunctions;
        private Debugger? debugger;
        private int debugMode = Debugger.NOT_DEBUGGING;
        private bool showDebugFunctions;
        private static bool showVariables;
        public bool wasError;
        public ImagePlus? batchMacroImage;
        public bool inLoop;
        public int loopDepth;
        private static bool tempShowMode;
        public bool waitingForUser;

        public int inspectStkIndex = -1;
        public int inspectSymIndex = -1;
        public bool evaluating;
        public ResultsTable? applyMacroTable;
        public int errorCount;
        public volatile bool ignoreErrors;
        public string? errorMessage;
        public string? evalOutput;
        private int[]? callStack;
        private int callDepth = 0;
        private ReturnException? returnException;

        public void run(string macro)
        {
            if (additionalFunctions != null)
            {
                if (!(macro.EndsWith("\n", StringComparison.Ordinal) || additionalFunctions.StartsWith("\n", StringComparison.Ordinal)))
                    macro = macro + "\n" + additionalFunctions;
                else
                    macro = macro + additionalFunctions;
            }
            IJ.resetEscape();
            Tokenizer tok = new Tokenizer();
            Program p = tok.tokenize(macro);
            if (p.hasVars && p.hasFunctions)
                saveGlobals2(p);
            run(p);
        }

        public string? run(string macro, string? arg)
        {
            argument = arg;
            calledMacro = true;
            if (IJ.GetInstance() == null)
                setBatchMode(true);
            Interpreter? saveInstance = instance;
            run(macro);
            instance = saveInstance;
            return returnValue;
        }

        public string? eval(string code)
        {
            Interpreter? saveInstance = instance;
            if (pgm != null)
                reuseSymbolTable();
            Tokenizer tok = new Tokenizer();
            Program p = tok.tokenize(code);
            if (p.hasVars && p.hasFunctions)
                saveGlobals2(p);
            evaluating = true;
            evalOutput = null;
            ignoreErrors = true;
            calledMacro = true;
            run(p);
            instance = saveInstance;
            if (errorMessage != null)
                return errorMessage;
            return evalOutput;
        }

        private void reuseSymbolTable()
        {
            if (pgm == null)
                return;
            Symbol[] table1 = pgm.getSymbolTable();
            Symbol[] table2 = new Symbol[pgm.stLoc + 1];
            for (int i = 0; i <= pgm.stLoc; i++)
                table2[i] = table1[i];
            Program.systemTable = table2;
        }

        public void run(Program pgm)
        {
            this.pgm = pgm;
            pc = -1;
            callDepth = 0;
            instance = this;
            if (!calledMacro)
            {
                batchMode = false;
                imageTable = imageActivations = null;
            }
            pushGlobals();
            if (func == null)
                func = new Functions(this, pgm);
            else
                func.pgm = pgm;
            func.plot = null;
            done = false;
            wasError = false;
            errorMessage = null;
            doStatements();
            finishUp();
        }

        public void run(int location)
        {
            topOfStack = topOfGlobals;
            done = false;
            pc = location - 1;
            doStatements();
        }

        public void runMacro(Program pgm, int macroLoc, string macroName)
        {
            calledMacro = true;
            this.pgm = pgm;
            this.macroName = macroName;
            pc = macroLoc - 1;
            previousInstance = instance;
            instance = this;
            pushGlobals();
            if (func == null)
                func = new Functions(this, pgm);
            else
                func.pgm = pgm;
            func.plot = null;
            done = false;
            wasError = false;
            errorMessage = null;
            if (macroLoc == 0)
                doStatements();
            else
                doBlock();
            finishUp();
            Recorder.recordInMacros = false;
        }

        public ImagePlus? runBatchMacro(string macro, ImagePlus imp)
        {
            calledMacro = true;
            batchMacro = true;
            setBatchMode(true);
            addBatchModeImage(imp);
            batchMacroImage = null;
            run(macro);
            IJ.ShowStatus("");
            return batchMacroImage;
        }

        public void saveGlobals(Program pgm)
        {
            Interpreter? saveInstance = instance;
            saveGlobals2(pgm);
            instance = saveInstance;
        }

        private void saveGlobals2(Program p)
        {
            this.pgm = p;
            pc = -1;
            instance = this;
            func = new Functions(this, p);
            while (!done)
            {
                getToken();
                switch (token)
                {
                    case VAR: doVar(); break;
                    case MACRO: skipMacro(); break;
                    case FUNCTION: skipFunction(); break;
                }
            }
            instance = null;
            p.saveGlobals(this);
            pc = -1;
            topOfStack = -1;
            done = false;
        }

        public void getToken()
        {
            if (done) return;
            token = pgm.code[++pc];
            lineNumber = pgm.lineNumbers[pc];
            if (token <= 127)
                return;
            tokenAddress = token >> TOK_SHIFT;
            token = token & TOK_MASK;
            Symbol sym = pgm.table[tokenAddress];
            tokenString = sym.str;
            tokenValue = sym.value;
            done = token == EOF;
        }

        public int nextToken()
        {
            return pgm.code[pc + 1] & TOK_MASK;
        }

        public int nextNextToken()
        {
            return pgm.code[pc + 2] & TOK_MASK;
        }

        public void putTokenBack()
        {
            pc--;
            if (pc < -1)
                pc = -1;
            if (token == EOF)
                done = false;
        }

        private void doStatements()
        {
            while (!done)
                doStatement();
        }

        private void doStatement()
        {
            getToken();
            if (debugMode != Debugger.NOT_DEBUGGING && debugger != null && !done && token != ';' && token != FUNCTION)
            {
                debugger.debug(this, debugMode);
                if (done) return;
            }
            switch (token)
            {
                case VAR:
                    doVar();
                    break;
                case PREDEFINED_FUNCTION:
                    func.doFunction(pgm.table[tokenAddress].type);
                    break;
                case USER_FUNCTION:
                    runUserFunction();
                    break;
                case RETURN:
                    doReturn();
                    break;
                case BREAK:
                    if (inLoop) throw new MacroException(BREAK);
                    break;
                case CONTINUE:
                    if (inLoop) throw new MacroException(CONTINUE);
                    break;
                case WORD:
                    if (pgm.code[pc + 1] == '.')
                        doStringFunction();
                    else
                        doAssignment();
                    break;
                case IF:
                    doIf();
                    return;
                case ELSE:
                    error("Else without if");
                    return;
                case FOR:
                    doFor();
                    return;
                case WHILE:
                    doWhile();
                    return;
                case DO:
                    doDo();
                    return;
                case MACRO:
                    runFirstMacro();
                    return;
                case FUNCTION:
                    skipFunction();
                    return;
                case ';':
                    return;
                case '{':
                    putTokenBack();
                    doBlock();
                    return;
                case NUMBER:
                case NUMERIC_FUNCTION:
                case STRING_FUNCTION:
                case STRING_CONSTANT:
                case VARIABLE_FUNCTION:
                case '(':
                    putTokenBack();
                    inPrint = true;
                    string s = getString();
                    inPrint = false;
                    if (!string.IsNullOrEmpty(s) && s != "NaN" && s != "[aborted]")
                        log(s);
                    return;
                case ARRAY_FUNCTION:
                    func.getArrayFunction(pgm.table[tokenAddress].type);
                    break;
                case EOF:
                    break;
                default:
                    if (evaluating && token == PI)
                    {
                        putTokenBack();
                        log("" + getExpression());
                    }
                    else
                    {
                        error("Statement cannot begin with '" + pgm.decodeToken(token, tokenAddress) + "'");
                    }
                    break;
            }
            if (!looseSyntax)
            {
                getToken();
                if (token != ';' && !done)
                    error("';' expected");
            }
        }

        private void doStringFunction()
        {
            bool stringFunction = (pgm.code[pc + 2] & 0xff) == STRING_FUNCTION;
            putTokenBack();
            string s = stringFunction ? getString() : toString(getExpression());
            log(s);
        }

        public void log(string s)
        {
            if (evaluating)
            {
                evalOutput = evalOutput == null ? s : evalOutput + "\n" + s;
            }
            IJ.log(s);
        }

        private void growCallStack(int grow)
        {
            if (grow > 0)
            {
                callStack ??= new int[20];
                if (callDepth >= callStack.Length)
                {
                    int[] tmp = new int[callStack.Length * 2];
                    Array.Copy(callStack, tmp, callStack.Length);
                    callStack = tmp;
                }
                callStack[callDepth++] = lineNumber;
            }
            else if (callDepth > 0)
            {
                callDepth--;
            }
        }

        public Variable? runUserFunction()
        {
            growCallStack(1);
            int newPC = (int)tokenValue;
            int saveStartOfLocals = startOfLocals;
            startOfLocals = topOfStack + 1;
            int saveTOS = topOfStack;
            int nArgs = pushArgs();
            int savePC = pc;
            Variable? value = null;
            pc = newPC;
            setupArgs(nArgs);
            bool saveInFunction = inFunction;
            inFunction = true;
            try
            {
                doBlock();
            }
            catch (ReturnException e)
            {
                value = new Variable(0, e.value, e.str, e.array);
                if (value.getArray() != null && e.arraySize != 0)
                    value.setArraySize(e.arraySize);
            }
            inFunction = saveInFunction;
            pc = savePC;
            trimStack(saveTOS, saveStartOfLocals);
            growCallStack(-1);
            return value;
        }

        private int pushArgs()
        {
            getLeftParen();
            int count = 0;
            Variable[] args = new Variable[MAX_ARGS];
            if (nextToken() != ')')
            {
                do
                {
                    if (count == MAX_ARGS)
                        error("Too many arguments");
                    int next = nextToken();
                    int nextPlus = pgm.code[pc + 2] & 0xff;
                    if (next == STRING_CONSTANT || next == STRING_FUNCTION)
                    {
                        args[count] = new Variable(0, 0.0, getString());
                    }
                    else if (next == USER_FUNCTION)
                    {
                        int savePC = pc;
                        getToken();
                        bool simpleFunctionCall = isSimpleFunctionCall(false);
                        pc = savePC;
                        if (simpleFunctionCall)
                        {
                            getToken();
                            Variable? v2 = runUserFunction();
                            if (v2 == null)
                                error("No return value");
                            args[count] = v2!;
                        }
                        else
                        {
                            args[count] = new Variable(0, getExpression(), null);
                        }
                    }
                    else if (next == WORD && (nextPlus == ',' || nextPlus == ')'))
                    {
                        double value = 0.0;
                        Variable[]? array = null;
                        int arraySize = 0;
                        string? str = null;
                        getToken();
                        Variable? v = lookupVariable();
                        if (v != null)
                        {
                            int type = v.getType();
                            if (type == Variable.VALUE)
                                value = v.getValue();
                            else if (type == Variable.ARRAY)
                            {
                                array = v.getArray();
                                arraySize = v.getArraySize();
                            }
                            else
                                str = v.getString();
                        }
                        args[count] = new Variable(0, value, str, array);
                        if (array != null) args[count].setArraySize(arraySize);
                    }
                    else if (next == WORD && nextPlus == '[')
                    {
                        int savePC = pc;
                        getToken();
                        Variable? v = lookupVariable();
                        v = getArrayElement(v!);
                        if (v.getString() != null)
                            args[count] = new Variable(0, 0.0, v.getString(), null);
                        else
                        {
                            pc = savePC;
                            args[count] = new Variable(0, getExpression(), null);
                        }
                    }
                    else if (next == WORD && nextPlus == '.')
                    {
                        bool stringFunction = (pgm.code[pc + 3] & 0xff) == STRING_FUNCTION;
                        if (stringFunction)
                            args[count] = new Variable(0, 0.0, func.getString(), null);
                        else
                            args[count] = new Variable(0, getExpression(), null);
                    }
                    else if (nextPlus == '+' && next == WORD)
                    {
                        int savePC = pc;
                        getToken();
                        Variable? v = lookupVariable();
                        bool isStr = v != null && v.getType() == Variable.STRING;
                        pc = savePC;
                        if (isStr)
                            args[count] = new Variable(0, 0.0, getString());
                        else
                            args[count] = new Variable(0, getExpression(), null);
                    }
                    else if (next == ARRAY_FUNCTION)
                    {
                        getToken();
                        Variable[]? array = func.getArrayFunction(pgm.table[tokenAddress].type);
                        args[count] = new Variable(0, 0, null, array);
                    }
                    else
                    {
                        args[count] = new Variable(0, getExpression(), null);
                    }
                    count++;
                    getToken();
                } while (token == ',');
                putTokenBack();
            }
            int nArgs = count;
            while (count > 0)
                push(args[--count], this);
            getRightParen();
            return nArgs;
        }

        private void setupArgs(int nArgs)
        {
            getLeftParen();
            int i = topOfStack;
            int count = nArgs;
            if (nextToken() != ')')
            {
                do
                {
                    getToken();
                    if (i >= 0 && stack != null && stack[i] != null)
                        stack[i]!.symTabIndex = tokenAddress;
                    i--;
                    count--;
                    getToken();
                } while (token == ',');
                putTokenBack();
            }
            if (count != 0)
                error(nArgs + " argument" + (nArgs == 1 ? "" : "s") + " expected");
            getRightParen();
        }

        private void doReturn()
        {
            double value = 0.0;
            string? str = null;
            Variable[]? array = null;
            int arraySize = 0;
            getToken();
            if (token == '(')
            {
                int next = pgm.code[pc + 1];
                if ((next & TOK_MASK) == STRING_CONSTANT || (next & TOK_MASK) == STRING_FUNCTION || isString(pc + 1))
                    error("String enclosed in parens");
            }
            if (token != ';')
            {
                bool isStr = token == STRING_CONSTANT || token == STRING_FUNCTION;
                bool isArrayFunction = token == ARRAY_FUNCTION;
                if (token == WORD)
                {
                    Variable? v = lookupLocalVariable(tokenAddress);
                    if (v != null && nextToken() == ';')
                    {
                        array = v.getArray();
                        if (array != null) arraySize = v.getArraySize();
                        isStr = v.getString() != null;
                    }
                    else if (v != null && nextToken() == '+')
                        isStr = v.getType() == Variable.STRING;
                }
                putTokenBack();
                if (isStr)
                    str = getString();
                else if (isArrayFunction)
                {
                    getToken();
                    array = func.getArrayFunction(pgm.table[tokenAddress].type);
                }
                else if (array == null)
                {
                    if ((pgm.code[pc + 2] & 0xff) == '[' && nextToken() == WORD)
                    {
                        int savePC = pc;
                        getToken();
                        Variable? v = lookupVariable();
                        v = getArrayElement(v!);
                        pc = savePC;
                        if (v.getString() != null)
                            str = getString();
                        else
                            value = getExpression();
                    }
                    else
                    {
                        value = getExpression();
                    }
                }
            }
            if (inFunction)
            {
                returnException ??= new ReturnException();
                returnException.value = value;
                returnException.str = str;
                returnException.array = array;
                returnException.arraySize = arraySize;
                throw returnException;
            }
            else
            {
                finishUp();
                if (value != 0.0 || array != null)
                    error("Macros can only return strings");
                returnValue = str;
                done = true;
            }
        }

        private void doFor()
        {
            bool saveLooseSyntax = looseSyntax;
            looseSyntax = false;
            loopDepth++;
            inLoop = true;
            getToken();
            if (token != '(')
                error("'(' expected");
            getToken();
            if (token != VAR)
                putTokenBack();
            do
            {
                if (nextToken() != ';')
                    getAssignmentExpression();
                getToken();
            } while (token == ',');
            if (token != ';')
                error("';' expected");
            int condPC = pc;
            int startPC = 0;
            double cond = 1;
            while (true)
            {
                if (pgm.code[pc + 1] != ';')
                    cond = getLogicalExpression();
                if (startPC == 0)
                    checkBoolean(cond);
                getToken();
                if (token != ';')
                    error("';' expected");
                int incPC = pc;
                if (startPC != 0)
                    pc = startPC;
                else
                {
                    while (token != ')')
                    {
                        getToken();
                        if (token == '{' || token == ';' || token == '(' || done)
                            error("')' expected");
                    }
                }
                startPC = pc;
                if (cond == 1)
                {
                    try
                    {
                        doStatement();
                    }
                    catch (MacroException e)
                    {
                        if (e.getType() == BREAK)
                        {
                            pc = startPC;
                            skipStatement();
                            break;
                        }
                    }
                }
                else
                {
                    skipStatement();
                    break;
                }
                pc = incPC;
                do
                {
                    if (nextToken() != ')')
                        getAssignmentExpression();
                    getToken();
                } while (token == ',');
                pc = condPC;
            }
            looseSyntax = saveLooseSyntax;
            loopDepth--;
            if (loopDepth == 0)
                inLoop = false;
        }

        private void doWhile()
        {
            looseSyntax = false;
            loopDepth++;
            inLoop = true;
            int savePC = pc;
            bool isTrue;
            do
            {
                pc = savePC;
                isTrue = getBoolean();
                if (isTrue)
                {
                    try
                    {
                        doStatement();
                    }
                    catch (MacroException e)
                    {
                        if (e.getType() == BREAK)
                        {
                            pc = savePC;
                            getBoolean();
                            skipStatement();
                            break;
                        }
                    }
                }
                else
                {
                    skipStatement();
                }
            } while (isTrue && !done);
            loopDepth--;
            if (loopDepth == 0)
                inLoop = false;
        }

        private void doDo()
        {
            looseSyntax = false;
            loopDepth++;
            inLoop = true;
            int savePC = pc;
            bool isTrue = false;
            do
            {
                try
                {
                    doStatement();
                }
                catch (MacroException e)
                {
                    if (e.getType() == BREAK)
                    {
                        pc = savePC;
                        skipStatement();
                        getToken();
                        if (token == WHILE) skipParens();
                        break;
                    }
                }
                getToken();
                if (token != WHILE)
                    error("'while' expected");
                isTrue = getBoolean();
                if (isTrue)
                    pc = savePC;
            } while (isTrue && !done);
            loopDepth--;
            if (loopDepth == 0)
                inLoop = false;
        }

        private void doBlock()
        {
            getToken();
            if (token != '{')
                error("'{' expected");
            while (!done)
            {
                getToken();
                if (token == '}')
                    break;
                putTokenBack();
                doStatement();
            }
            if (token != '}')
                error("'}' expected");
        }

        private void skipStatement()
        {
            if (done) return;
            getToken();
            switch (token)
            {
                case PREDEFINED_FUNCTION:
                case USER_FUNCTION:
                case VAR:
                case WORD:
                case '(':
                case PLUS_PLUS:
                case RETURN:
                case ARRAY_FUNCTION:
                case NUMERIC_FUNCTION:
                case STRING_FUNCTION:
                case VARIABLE_FUNCTION:
                    skipSimpleStatement();
                    break;
                case IF:
                    skipParens();
                    skipStatement();
                    getToken();
                    if (token == ELSE)
                        skipStatement();
                    else
                        putTokenBack();
                    break;
                case FOR:
                case WHILE:
                    skipParens();
                    skipStatement();
                    break;
                case DO:
                    skipStatement();
                    getToken();
                    skipParens();
                    break;
                case BREAK:
                case CONTINUE:
                case ';':
                    break;
                case '{':
                    putTokenBack();
                    skipBlock();
                    break;
                default:
                    error("Skipped statement cannot begin with '" + pgm.decodeToken(token, tokenAddress) + "'");
                    break;
            }
        }

        private void skipBlock()
        {
            int count = 0;
            do
            {
                getToken();
                if (token == '{')
                    count++;
                else if (token == '}')
                    count--;
                else if (done)
                {
                    error("'}' expected");
                    return;
                }
            } while (count > 0);
        }

        private void skipParens()
        {
            int count = 0;
            do
            {
                getToken();
                if (token == '(')
                    count++;
                else if (token == ')')
                    count--;
                else if (done)
                {
                    error("')' expected");
                    return;
                }
            } while (count > 0);
        }

        private void skipSimpleStatement()
        {
            bool finished = done;
            getToken();
            while (!finished && !done)
            {
                if (token == ';')
                    finished = true;
                else if (token == ELSE || (token == PREDEFINED_FUNCTION && pgm.code[pc - 1] != '.'))
                    error("';' expected");
                else
                    getToken();
            }
        }

        private void skipFunction()
        {
            getToken();
            skipParens();
            skipBlock();
        }

        private void runFirstMacro()
        {
            getToken();
            doBlock();
            done = true;
            finishUp();
        }

        private void skipMacro()
        {
            getToken();
            skipBlock();
        }

        private void doAssignment()
        {
            int next = pgm.code[pc + 1] & 0xff;
            if (next == '[')
            {
                doArrayElementAssignment();
                return;
            }
            int type = getExpressionType();
            switch (type)
            {
                case Variable.STRING: doStringAssignment(); break;
                case Variable.ARRAY: doArrayAssignment(); break;
                case USER_FUNCTION: doUserFunctionAssignment(); break;
                case STRING_FUNCTION: doNumericStringAssignment(); break;
                default:
                    putTokenBack();
                    double value = getAssignmentExpression();
                    if (evaluating) log("" + value);
                    break;
            }
        }

        private int getExpressionType()
        {
            int rightSideToken = pgm.code[pc + 2];
            int tok = rightSideToken & 0xff;
            if (tok == STRING_CONSTANT)
                return Variable.STRING;
            if (tok == STRING_FUNCTION)
            {
                int address = rightSideToken >> TOK_SHIFT;
                int type = pgm.table[address].type;
                if (type == DIALOG)
                {
                    int token2 = pgm.code[pc + 4];
                    string? name = pgm.table[token2 >> TOK_SHIFT].str;
                    if (name == "getNumber" || name == "getCheckbox")
                        return STRING_FUNCTION;
                }
                else if (type == FILE)
                {
                    int token2 = pgm.code[pc + 4];
                    string? name = pgm.table[token2 >> TOK_SHIFT].str;
                    if (name == "exists" || name == "isDirectory" || name == "length"
                        || name == "getLength" || name == "rename" || name == "delete")
                        return STRING_FUNCTION;
                }
                else if (type == LIST)
                {
                    int token2 = pgm.code[pc + 4];
                    string? name = pgm.table[token2 >> TOK_SHIFT].str;
                    if (name == "getValue") return STRING_FUNCTION;
                }
                else if (numericStringFunction(pc + 2))
                {
                    return Variable.VALUE;
                }
                return Variable.STRING;
            }
            if (tok == ARRAY_FUNCTION)
                return Variable.ARRAY;
            if (tok == USER_FUNCTION)
                return USER_FUNCTION;
            if (tok == VARIABLE_FUNCTION)
            {
                if (isString(pc + 2))
                    return Variable.STRING;
                int token2 = pgm.code[pc + 4];
                string? name = pgm.table[token2 >> TOK_SHIFT].str;
                if (name == "getColumn" || name == "toArray")
                    return Variable.ARRAY;
            }
            if (tok != WORD)
                return Variable.VALUE;
            Variable? v = lookupVariable(rightSideToken >> TOK_SHIFT);
            if (v == null)
                return Variable.VALUE;
            int vtype = v.getType();
            if (vtype == Variable.VALUE)
                return Variable.VALUE;
            if (vtype == Variable.STRING)
                return isString(pc + 2) ? Variable.STRING : Variable.VALUE;
            if (pgm.code[pc + 3] == '.')
                return Variable.VALUE;
            if (pgm.code[pc + 3] != '[')
                return Variable.ARRAY;
            int savePC = pc;
            getToken(); // "="
            getToken(); // the variable
            checkingType = true;
            int index = getIndex();
            checkingType = false;
            pc = savePC - 1;
            getToken();
            Variable[]? array = v.getArray();
            if (array == null || index < 0 || index >= array.Length)
                return Variable.VALUE;
            return array[index].getType();
        }

        private void doNumericStringAssignment()
        {
            putTokenBack();
            getToken();
            Variable? v = lookupLocalVariable(tokenAddress);
            v ??= push(tokenAddress, 0.0, null, this);
            getToken();
            if (token != '=') error("'=' expected");
            v.setValue(getExpression());
        }

        private void doArrayElementAssignment()
        {
            Variable? v = lookupLocalVariable(tokenAddress);
            if (v == null)
            {
                error("Undefined identifier");
                return;
            }
            if (pgm.code[pc + 5] == ';' && (pgm.code[pc + 4] == PLUS_PLUS || pgm.code[pc + 4] == MINUS_MINUS))
            {
                putTokenBack();
                getFactor();
                return;
            }
            int index = getIndex();
            int expressionType = getExpressionType();
            if (expressionType == Variable.ARRAY)
                error("Arrays of arrays not supported");
            getToken();
            int op = token;
            if (!(op == '=' || op == PLUS_EQUAL || op == MINUS_EQUAL || op == MUL_EQUAL || op == DIV_EQUAL))
            {
                error("'=', '+=', '-=', '*=' or '/=' expected");
                return;
            }
            if (op != '=' && (expressionType == Variable.STRING || expressionType == Variable.ARRAY))
            {
                error("'=' expected");
                return;
            }
            Variable[]? array = v.getArray();
            if (array == null)
            {
                error("Array expected");
                return;
            }
            if (index < 0)
            {
                error("Negative index");
                return;
            }
            if (index >= array.Length)
            {
                if (!func.expandableArrays)
                    error("Index (" + index + ") out of range");
                Variable[] array2 = new Variable[index + array.Length / 2 + 1];
                bool strings = array.Length > 0 && array[0].getString() != null;
                for (int i = 0; i < array2.Length; i++)
                {
                    if (i < array.Length)
                        array2[i] = array[i];
                    else
                    {
                        array2[i] = new Variable(double.NaN);
                        if (strings)
                            array2[i].setString("undefined");
                    }
                }
                v.setArray(array2);
                v.setArraySize(index + 1);
                array = v.getArray()!;
            }
            int size = v.getArraySize();
            if (index + 1 > size)
                v.setArraySize(index + 1);

            switch (expressionType)
            {
                case Variable.STRING:
                    array[index].setString(getString());
                    break;
                case Variable.ARRAY:
                    getToken();
                    if (token == ARRAY_FUNCTION)
                        array[index].setArray(func.getArrayFunction(pgm.table[tokenAddress].type));
                    break;
                case USER_FUNCTION:
                    int savePC = pc;
                    getToken();
                    bool simpleFunctionCall = isSimpleFunctionCall(true);
                    pc = savePC;
                    if (simpleFunctionCall)
                    {
                        getToken();
                        Variable? v2 = runUserFunction();
                        if (v2 == null) error("No return value");
                        if (done) return;
                        if (v2!.getType() == Variable.VALUE)
                            array[index].setValue(v2.getValue());
                        else
                            array[index].setString(v2.getString());
                    }
                    else
                        array[index].setValue(getExpression());
                    break;
                default:
                    switch (op)
                    {
                        case '=': array[index].setValue(getExpression()); break;
                        case PLUS_EQUAL: array[index].setValue(array[index].getValue() + getExpression()); break;
                        case MINUS_EQUAL: array[index].setValue(array[index].getValue() - getExpression()); break;
                        case MUL_EQUAL: array[index].setValue(array[index].getValue() * getExpression()); break;
                        case DIV_EQUAL: array[index].setValue(array[index].getValue() / getExpression()); break;
                    }
                    break;
            }
        }

        private void doUserFunctionAssignment()
        {
            putTokenBack();
            int savePC = pc;
            getToken(); // variable
            getToken(); // '='
            getToken(); // function
            bool simpleAssignment = isSimpleFunctionCall(true);
            pc = savePC;
            if (!simpleAssignment)
            {
                getAssignmentExpression();
            }
            else
            {
                getToken();
                Variable? v1 = lookupLocalVariable(tokenAddress);
                v1 ??= push(tokenAddress, 0.0, null, this);
                getToken();
                if (token != '=') error("'=' expected");
                getToken();
                Variable? v2 = runUserFunction();
                if (v2 == null)
                    error("No return value");
                if (done || v2 == null) return;
                int type = v2.getType();
                if (type == Variable.VALUE)
                    v1.setValue(v2.getValue());
                else if (type == Variable.ARRAY)
                {
                    v1.setArray(v2.getArray());
                    v1.setArraySize(v2.getArraySize());
                }
                else
                    v1.setString(v2.getString());
            }
        }

        private bool isSimpleFunctionCall(bool assignment)
        {
            int count = 0;
            do
            {
                getToken();
                if (token == '(')
                    count++;
                else if (token == ')')
                    count--;
                else if (done)
                    error("')' expected");
            } while (count > 0);
            getToken();
            return assignment ? token == ';' : (token == ',' || token == ')');
        }

        private void doStringAssignment()
        {
            Variable? v = lookupLocalVariable(tokenAddress);
            if (v == null)
            {
                if (nextToken() == '=')
                    v = push(tokenAddress, 0.0, null, this);
                else
                {
                    error("Undefined identifier");
                    return;
                }
            }
            getToken();
            if (token == '=')
                v.setString(getString());
            else if (token == PLUS_EQUAL)
                v.setString((v.getString() ?? "") + getString());
            else
                error("'=' or '+=' expected");
        }

        private void doArrayAssignment()
        {
            Variable? v = lookupLocalVariable(tokenAddress);
            if (v == null)
            {
                if (nextToken() == '=')
                    v = push(tokenAddress, 0.0, null, this);
                else
                {
                    error("Undefined identifier");
                    return;
                }
            }
            getToken();
            if (token != '=')
            {
                error("'=' expected");
                return;
            }
            getToken();
            if (token == ARRAY_FUNCTION)
                v.setArray(func.getArrayFunction(pgm.table[tokenAddress].type));
            else if (token == WORD)
            {
                Variable? v2 = lookupVariable();
                if (v2 != null)
                {
                    v.setArray(v2.getArray());
                    v.setArraySize(v2.getArraySize());
                }
            }
            else if (token == VARIABLE_FUNCTION)
            {
                Variable v2 = func.getVariableFunction(pgm.table[tokenAddress].type);
                Variable[]? array = v2.getArray();
                if (array == null)
                    error("Array expected");
                v.setArray(array);
            }
            else
                error("Array expected");
        }

        private void doIf()
        {
            looseSyntax = false;
            bool b = getBoolean();
            if (b)
                doStatement();
            else
                skipStatement();
            int next = nextToken();
            if (next == ';')
            {
                getToken();
                next = nextToken();
            }
            if (next == ELSE)
            {
                getToken();
                if (b)
                    skipStatement();
                else
                    doStatement();
            }
        }

        private bool getBoolean()
        {
            getLeftParen();
            double value = getLogicalExpression();
            checkBoolean(value);
            getRightParen();
            return value != 0.0;
        }

        public double getLogicalExpression()
        {
            double v1 = getBooleanExpression();
            int next = nextToken();
            if (!(next == LOGICAL_AND || next == LOGICAL_OR))
                return v1;
            checkBoolean(v1);
            getToken();
            int op = token;
            double v2 = getLogicalExpression();
            checkBoolean(v2);
            if (op == LOGICAL_AND)
                return ((int)v1 != 0 && (int)v2 != 0) ? 1.0 : 0.0;
            if (op == LOGICAL_OR)
                return ((int)v1 != 0 || (int)v2 != 0) ? 1.0 : 0.0;
            return v1;
        }

        public double getBooleanExpression()
        {
            double v1 = 0.0;
            string? s1 = null;
            int next = pgm.code[pc + 1];
            int tok = next & TOK_MASK;
            if (tok == STRING_CONSTANT || tok == STRING_FUNCTION || isString(pc + 1))
            {
                if (numericStringFunction(pc + 1))
                    v1 = getExpression();
                else
                    s1 = getString();
            }
            else
            {
                v1 = getExpression();
            }
            next = nextToken();
            if (next >= EQ && next <= LTE)
            {
                getToken();
                int op = token;
                if (s1 != null)
                    return compareStrings(s1, getString(), op);
                double v2 = getExpression();
                switch (op)
                {
                    case EQ: v1 = v1 == v2 ? 1.0 : 0.0; break;
                    case NEQ: v1 = v1 != v2 ? 1.0 : 0.0; break;
                    case GT: v1 = v1 > v2 ? 1.0 : 0.0; break;
                    case GTE: v1 = v1 >= v2 ? 1.0 : 0.0; break;
                    case LT: v1 = v1 < v2 ? 1.0 : 0.0; break;
                    case LTE: v1 = v1 <= v2 ? 1.0 : 0.0; break;
                }
            }
            else if (s1 != null)
            {
                if (s1 == "true")
                    v1 = 1.0;
                else if (s1 == "false")
                    v1 = 0.0;
                else
                    v1 = Tools.parseDouble(s1, double.NaN);
            }
            return v1;
        }

        private bool numericStringFunction(int loc)
        {
            if ((pgm.code[loc] & TOK_MASK) != STRING_FUNCTION)
                return false;
            int address = pgm.code[loc] >> TOK_SHIFT;
            int type = pgm.table[address].type;
            if (type == VARIABLE_FUNCTION || type == DIALOG || type == FILE || type == STRING || type == EXT || type == LIST || type == IJ_CALL)
                return false;
            if (pgm.code[loc + 1] == '.' && (pgm.code[loc + 2] & 0xff) != STRING_FUNCTION)
                return true;
            if (pgm.code[loc + 1] == '(' && pgm.code[loc + 2] == ')' && pgm.code[loc + 3] == '.' && (pgm.code[loc + 4] & 0xff) != STRING_FUNCTION)
                return true;
            return false;
        }

        public bool isString(int pcLoc)
        {
            int tok = pgm.code[pcLoc];
            if ((tok & 0xff) == VARIABLE_FUNCTION)
            {
                int address = tok >> TOK_SHIFT;
                int type = pgm.table[address].type;
                int token2 = pgm.code[pcLoc + 2];
                string? name = pgm.table[token2 >> TOK_SHIFT]?.str;
                if (name != null && Functions.isStringFunction(name, type))
                    return true;
            }
            if ((tok & TOK_MASK) != WORD)
                return false;
            Variable? v = lookupVariable(tok >> TOK_SHIFT);
            if (v == null)
                return false;
            if (pgm.code[pcLoc + 1] == '[')
            {
                Variable[]? array = v.getArray();
                if (array != null && array.Length > 0)
                    return array[0].getType() == Variable.STRING;
            }
            int vtype = v.getType();
            if (vtype == Variable.STRING && (pgm.code[pcLoc + 1] & 0xff) == '.' && (pgm.code[pcLoc + 2] & 0xff) != STRING_FUNCTION)
                return false;
            return vtype == Variable.STRING;
        }

        private static double compareStrings(string s1, string s2, int op)
        {
            int result = string.Compare(s1, s2, StringComparison.OrdinalIgnoreCase);
            return op switch
            {
                EQ => result == 0 ? 1.0 : 0.0,
                NEQ => result != 0 ? 1.0 : 0.0,
                GT => result > 0 ? 1.0 : 0.0,
                GTE => result >= 0 ? 1.0 : 0.0,
                LT => result < 0 ? 1.0 : 0.0,
                LTE => result <= 0 ? 1.0 : 0.0,
                _ => 0.0
            };
        }

        public double getAssignmentExpression()
        {
            int tokPlus2 = pgm.code[pc + 2];
            if ((pgm.code[pc + 1] & 0xff) == WORD && (tokPlus2 == '=' || tokPlus2 == PLUS_EQUAL
                || tokPlus2 == MINUS_EQUAL || tokPlus2 == MUL_EQUAL || tokPlus2 == DIV_EQUAL))
            {
                getToken();
                Variable? v = lookupLocalVariable(tokenAddress);
                int saveAddress = tokenAddress;
                getToken();
                double value = 0.0;
                if (token == '=')
                {
                    value = getAssignmentExpression();
                }
                else
                {
                    value = v != null ? v.getValue() : 0.0;
                    switch (token)
                    {
                        case PLUS_EQUAL: value += getAssignmentExpression(); break;
                        case MINUS_EQUAL: value -= getAssignmentExpression(); break;
                        case MUL_EQUAL: value *= getAssignmentExpression(); break;
                        case DIV_EQUAL: value /= getAssignmentExpression(); break;
                    }
                }
                v ??= push(saveAddress, 0.0, null, this);
                v.setValue(value);
                return value;
            }
            return getLogicalExpression();
        }

        public void checkBoolean(double value)
        {
            if (!(value == 0.0 || value == 1.0))
                error("Boolean expression expected: " + value);
        }

        private void doVar()
        {
            getToken();
            while (token == WORD)
            {
                if (nextToken() == '=')
                    doAssignment();
                else
                {
                    Variable? v = lookupVariable(tokenAddress);
                    if (v == null)
                        push(tokenAddress, 0.0, null, this);
                }
                getToken();
                if (token == ',')
                    getToken();
                else
                {
                    putTokenBack();
                    break;
                }
            }
        }

        public void getLeftParen()
        {
            getToken();
            if (token != '(')
                error("'(' expected");
        }

        public void getRightParen()
        {
            getToken();
            if (token != ')')
                error("')' expected");
        }

        public void getParens()
        {
            if (nextToken() == '(')
            {
                getLeftParen();
                getRightParen();
            }
        }

        public void getComma()
        {
            getToken();
            if (token != ',')
            {
                if (looseSyntax)
                    putTokenBack();
                else
                    error("',' expected");
            }
        }

        public void error(string? message)
        {
            errorMessage = message;
            if (ignoreErrors)
                return;
            errorCount++;
            bool showMessage = !done;
            token = EOF;
            tokenString = "";
            IJ.ShowStatus("");
            IJ.showProgress(0, 0);
            batchMode = false;
            imageTable = imageActivations = null;
            WindowManager.setTempCurrentImage(null);
            wasError = true;
            if (!evaluating)
                instance = null;
            if (showMessage && message != null)
            {
                string line = getErrorLine();
                done = true;
                if (line.Length > 120)
                    line = line.Substring(0, 119) + "...";
                IJ.log("Macro Error: " + message + " in line " + lineNumber + "\n" + line);
                throw new RuntimeException(Macro.MACRO_CANCELED);
            }
            done = true;
            if (errorCount > 10)
                throw new RuntimeException(Macro.MACRO_CANCELED);
        }

        private string getErrorLine()
        {
            if (pgm == null || pc <= 0) return "";
            StringBuilder sb = new StringBuilder();
            int start = Math.Max(0, pc - 10);
            int end = Math.Min(pgm.getSize(), pc + 2);
            for (int i = start; i <= end; i++)
                sb.Append(pgm.decodeToken(pgm.code[i])).Append(' ');
            return sb.ToString();
        }

        public string getString()
        {
            string str = getStringTerm();
            while (true)
            {
                getToken();
                if (token == '+')
                    str += getStringTerm();
                else
                {
                    putTokenBack();
                    break;
                }
            }
            return str;
        }

        public string getStringTerm()
        {
            string? str;
            Variable? v;
            getToken();
            switch (token)
            {
                case STRING_CONSTANT:
                    str = tokenString ?? "";
                    break;
                case STRING_FUNCTION:
                    str = func.getStringFunction(pgm.table[tokenAddress].type);
                    break;
                case VARIABLE_FUNCTION:
                    if (!isString(pc))
                    {
                        putTokenBack();
                        str = toString(getStringExpression());
                        break;
                    }
                    v = func.getVariableFunction(pgm.table[tokenAddress].type);
                    str = v.getString();
                    if (str == null)
                    {
                        double value = v.getValue();
                        str = (int)value == value ? IJ.d2s(value, 0) : value.ToString(CultureInfo.InvariantCulture);
                    }
                    break;
                case USER_FUNCTION:
                    v = runUserFunction();
                    if (v == null)
                        error("No return value");
                    str = v?.getString();
                    if (str == null && v != null)
                    {
                        double value = v.getValue();
                        str = (int)value == value ? IJ.d2s(value, 0) : value.ToString(CultureInfo.InvariantCulture);
                    }
                    str ??= "";
                    break;
                case WORD:
                    str = lookupStringVariable();
                    if (str != null)
                        break;
                    putTokenBack();
                    str = toString(getStringExpression());
                    break;
                default:
                    putTokenBack();
                    str = toString(getStringExpression());
                    break;
            }
            return str ?? "";
        }

        private string toString(double x)
        {
            if (!double.IsNaN(x) && !double.IsInfinity(x) && (int)x == x)
                return IJ.d2s(x, 0);
            if (evaluating)
                return x.ToString(CultureInfo.InvariantCulture);
            string str = IJ.d2s(x, 4, 9);
            while (str.EndsWith("0", StringComparison.Ordinal) && str.Contains('.') && !str.Contains('E'))
                str = str.Substring(0, str.Length - 1);
            if (str.EndsWith(".", StringComparison.Ordinal))
                str = str.Substring(0, str.Length - 1);
            return str;
        }

        public double getExpression()
        {
            double value = getTerm();
            while (true)
            {
                int next = nextToken();
                if (next == '+')
                {
                    getToken();
                    value += getTerm();
                }
                else if (next == '-')
                {
                    getToken();
                    value -= getTerm();
                }
                else
                {
                    break;
                }
            }
            return value;
        }

        private double getTerm()
        {
            double value = getFactor();
            bool finished = false;
            while (!finished)
            {
                int next = nextToken();
                switch (next)
                {
                    case '*': getToken(); value *= getFactor(); break;
                    case '/': getToken(); value /= getFactor(); break;
                    case '%': getToken(); value %= getFactor(); break;
                    case '&': getToken(); value = (int)value & (int)getFactor(); break;
                    case '|': getToken(); value = (int)value | (int)getFactor(); break;
                    case '^': getToken(); value = (int)value ^ (int)getFactor(); break;
                    case SHIFT_RIGHT: getToken(); value = (int)value >> (int)getFactor(); break;
                    case SHIFT_LEFT: getToken(); value = (int)value << (int)getFactor(); break;
                    default: finished = true; break;
                }
            }
            return value;
        }

        public double getFactor()
        {
            double value = 0.0;
            Variable? v;
            getToken();
            switch (token)
            {
                case NUMBER:
                    value = tokenValue;
                    break;
                case STRING_CONSTANT:
                    value = Tools.parseDouble(tokenString, double.NaN);
                    break;
                case NUMERIC_FUNCTION:
                    value = func.getFunctionValue(pgm.table[tokenAddress].type);
                    break;
                case STRING_FUNCTION:
                    string str = func.getStringFunction(pgm.table[tokenAddress].type);
                    if (nextToken() == '.')
                    {
                        getToken(); // '.'
                        getToken(); // function
                        value = getNumericStringFunction(str);
                    }
                    else
                    {
                        value = Tools.parseDouble(str, double.NaN);
                    }
                    if (str == "NaN")
                        value = double.NaN;
                    else if (double.IsNaN(value))
                        error("Numeric value expected");
                    break;
                case VARIABLE_FUNCTION:
                    v = func.getVariableFunction(pgm.table[tokenAddress].type);
                    if (v == null)
                        error("No return value");
                    else if (v.getString() != null)
                        error("Numeric return value expected");
                    else
                        value = v.getValue();
                    break;
                case USER_FUNCTION:
                    v = runUserFunction();
                    if (v == null)
                        error("No return value");
                    if (done)
                        value = 0;
                    else if (v != null)
                    {
                        if (v.getString() != null)
                            error("Numeric return value expected");
                        else
                            value = v.getValue();
                    }
                    break;
                case TRUE: value = 1.0; break;
                case FALSE: value = 0.0; break;
                case PI: value = Math.PI; break;
                case NaN: value = double.NaN; break;
                case WORD:
                    v = lookupVariable();
                    if (v == null)
                        return 0.0;
                    int next = nextToken();
                    if (next == '[')
                    {
                        v = getArrayElement(v);
                        value = v.getValue();
                        next = nextToken();
                        if (next == '.')
                        {
                            value = runNumericFunction(v);
                            next = nextToken();
                        }
                    }
                    else if (next == '.')
                    {
                        value = runNumericFunction(v);
                        next = nextToken();
                    }
                    else
                    {
                        if (v.getArray() != null)
                        {
                            getToken();
                            error("'[' or '.' expected");
                        }
                        if (prefixValue != 0 && !checkingType)
                        {
                            v.setValue(v.getValue() + prefixValue);
                            prefixValue = 0;
                        }
                        value = v.getValue();
                    }
                    if (!(next == PLUS_PLUS || next == MINUS_MINUS))
                        break;
                    getToken();
                    if (token == PLUS_PLUS)
                        v.setValue(v.getValue() + (checkingType ? 0 : 1));
                    else
                        v.setValue(v.getValue() - (checkingType ? 0 : 1));
                    break;
                case '(':
                    value = getLogicalExpression();
                    getRightParen();
                    break;
                case PLUS_PLUS:
                    prefixValue = 1;
                    value = getFactor();
                    break;
                case MINUS_MINUS:
                    prefixValue = -1;
                    value = getFactor();
                    break;
                case '!':
                    value = getFactor();
                    if (value == 0.0 || value == 1.0)
                        value = value == 0.0 ? 1.0 : 0.0;
                    else
                        error("Boolean expected");
                    break;
                case '-':
                    value = -getFactor();
                    break;
                case '~':
                    value = ~(int)getFactor();
                    break;
                default:
                    error("Number or numeric function expected");
                    break;
            }
            return value;
        }

        private double getNumericStringFunction(string str)
        {
            double value = double.NaN;
            if (token == WORD)
            {
                if (tokenString == "length")
                {
                    getParens();
                    value = str.Length;
                }
                else if (tokenString == "contains")
                    value = str.Contains(func.getStringArg(), StringComparison.Ordinal) ? 1 : 0;
                else if (tokenString == "charAt")
                    value = str[(int)func.getArg()];
            }
            else if (token == NUMERIC_FUNCTION)
            {
                int type = pgm.table[tokenAddress].type;
                switch (type)
                {
                    case INDEX_OF: value = func.indexOf(str); break;
                    case LAST_INDEX_OF: value = str.LastIndexOf(func.getStringArg(), StringComparison.Ordinal); break;
                    case STARTS_WITH: value = str.StartsWith(func.getStringArg(), StringComparison.Ordinal) ? 1 : 0; break;
                    case ENDS_WITH: value = str.EndsWith(func.getStringArg(), StringComparison.Ordinal) ? 1 : 0; break;
                    case MATCHES: value = func.matches(str); break;
                }
            }
            else
                error("Numeric function expected");
            return value;
        }

        private Variable getArrayElement(Variable v)
        {
            int index = getIndex();
            Variable[]? array = v.getArray();
            if (array == null)
            {
                error("Array expected");
                return new Variable(0.0);
            }
            if (index < 0 || index >= array.Length)
            {
                error(array.Length == 0 ? "Empty array" : "Index (" + index + ") out of 0-" + (array.Length - 1) + " range");
                return new Variable(0.0);
            }
            return array[index];
        }

        private double runNumericFunction(Variable v)
        {
            getToken(); // '.'
            getToken();
            if (token == WORD && v.getArray() != null && tokenString == "length")
                return v.getArraySize();
            string? str = v.getString();
            if (str == null)
            {
                error("Array or string expected");
                return double.NaN;
            }
            return getNumericStringFunction(str);
        }

        private double getStringExpression()
        {
            double value = getTerm();
            while (true)
            {
                getToken();
                if (token == '+')
                {
                    getToken();
                    if (token == STRING_CONSTANT || token == STRING_FUNCTION)
                    {
                        putTokenBack();
                        putTokenBack();
                        break;
                    }
                    if (token == WORD)
                    {
                        Variable? v = lookupVariable(tokenAddress);
                        if (v != null && v.getString() != null)
                        {
                            putTokenBack();
                            putTokenBack();
                            break;
                        }
                    }
                    putTokenBack();
                    value += getTerm();
                }
                else if (token == '-')
                {
                    value -= getTerm();
                }
                else
                {
                    putTokenBack();
                    break;
                }
            }
            return value;
        }

        public Variable? lookupLocalVariable(int symTabAddress)
        {
            if (stack == null) return null;
            for (int i = topOfStack; i >= startOfLocals; i--)
            {
                if (stack[i] != null && stack[i]!.symTabIndex == symTabAddress)
                    return stack[i];
            }
            for (int i = topOfGlobals; i >= 0; i--)
            {
                if (stack[i] != null && stack[i]!.symTabIndex == symTabAddress)
                    return stack[i];
            }
            return null;
        }

        public Variable? lookupVariable(int symTabAddress)
        {
            if (stack == null) return null;
            for (int i = topOfStack; i >= 0; i--)
            {
                if (stack[i] != null && stack[i]!.symTabIndex == symTabAddress)
                    return stack[i];
            }
            return null;
        }

        private Variable push(Variable var, Interpreter interp)
        {
            stack ??= new Variable[STACK_SIZE];
            if (topOfStack >= STACK_SIZE - 2)
                interp.error("Stack overflow");
            else
                topOfStack++;
            stack[topOfStack] = var;
            return var;
        }

        private void pushGlobals()
        {
            if (pgm.globals == null)
                return;
            stack ??= new Variable[STACK_SIZE];
            for (int i = 0; i < pgm.globals.Length; i++)
            {
                topOfStack++;
                stack[topOfStack] = pgm.globals[i];
            }
            topOfGlobals = topOfStack;
        }

        public Variable push(int symTabLoc, double value, string? str, Interpreter interp)
        {
            Variable var = new Variable(symTabLoc, value, str);
            stack ??= new Variable[STACK_SIZE];
            if (topOfStack >= STACK_SIZE - 2)
                interp.error("Stack overflow");
            else
                topOfStack++;
            stack[topOfStack] = var;
            return var;
        }

        private void trimStack(int previousTOS, int previousStartOfLocals)
        {
            if (stack != null)
            {
                for (int i = previousTOS + 1; i <= topOfStack; i++)
                    stack[i] = null;
            }
            topOfStack = previousTOS;
            startOfLocals = previousStartOfLocals;
        }

        public Variable? lookupVariable()
        {
            if (stack == null)
            {
                undefined();
                return null;
            }
            for (int i = topOfStack; i >= 0; i--)
            {
                Variable? v = stack[i];
                if (v != null && v.symTabIndex == tokenAddress)
                    return v;
            }
            undefined();
            return null;
        }

        private string? lookupStringVariable()
        {
            if (stack == null)
            {
                undefined();
                return "";
            }
            bool found = false;
            string? str = null;
            for (int i = topOfStack; i >= 0; i--)
            {
                Variable? v = stack[i];
                if (v != null && v.symTabIndex == tokenAddress)
                {
                    found = true;
                    int next = nextToken();
                    if (next == '[')
                    {
                        int savePC = pc;
                        int index = getIndex();
                        Variable[]? array = v.getArray();
                        if (array == null)
                        {
                            error("Array expected");
                            return "";
                        }
                        if (index < 0 || index >= array.Length)
                        {
                            error("Index (" + index + ") out of 0-" + (array.Length - 1) + " range");
                            return "";
                        }
                        str = array[index].getString();
                        int next2 = nextToken();
                        if (str != null)
                        {
                            if (next2 == '.')
                                str = runStringFunction(str);
                        }
                        else
                        {
                            if (next2 == ')' || next2 == ';')
                                str = toString(array[index].getValue());
                            else
                            {
                                pc = savePC - 1;
                                getToken();
                            }
                        }
                    }
                    else if (next == '.')
                    {
                        string? vstr = v.getString();
                        if (vstr != null)
                            str = runStringFunction(vstr);
                    }
                    else
                    {
                        if (v.getArray() != null)
                        {
                            getToken();
                            error("'[' or '.' expected");
                        }
                        str = v.getString();
                    }
                    break;
                }
            }
            if (!found)
                undefined();
            return str;
        }

        private string? runStringFunction(string str)
        {
            getToken(); // '.'
            getToken();
            string? result = null;
            if (token == WORD)
            {
                if (tokenString == "length")
                {
                    getParens();
                    result = "" + str.Length;
                }
                else if (tokenString == "contains")
                {
                    result = str.Contains(func.getStringArg(), StringComparison.Ordinal) ? "true" : "false";
                }
                else if (tokenString == "replaceAll")
                {
                    result = func.replace(str);
                }
            }
            else if (token == NUMERIC_FUNCTION)
            {
                int type = pgm.table[tokenAddress].type;
                result = type switch
                {
                    INDEX_OF => "" + func.indexOf(str),
                    LAST_INDEX_OF => "" + str.LastIndexOf(func.getStringArg(), StringComparison.Ordinal),
                    STARTS_WITH => str.StartsWith(func.getStringArg(), StringComparison.Ordinal) ? "true" : "false",
                    ENDS_WITH => str.EndsWith(func.getStringArg(), StringComparison.Ordinal) ? "true" : "false",
                    MATCHES => "" + func.matches(str),
                    _ => null,
                };
            }
            else if (token == STRING_FUNCTION)
            {
                int type = pgm.table[tokenAddress].type;
                switch (type)
                {
                    case SUBSTRING: result = func.substring(str); break;
                    case TO_LOWER_CASE: getParens(); result = str.ToLowerInvariant(); break;
                    case TO_UPPER_CASE: getParens(); result = str.ToUpperInvariant(); break;
                    case REPLACE: result = func.replace(str); break;
                    case TRIM: getParens(); result = str.Trim(); break;
                    case CHARAT:
                        int idx = (int)func.getArg();
                        func.checkIndex(idx, 0, str.Length - 1);
                        result = str[idx].ToString();
                        break;
                }
            }
            if (result == null)
                error("String function expected");
            return result;
        }

        public int getIndex()
        {
            getToken();
            if (token != '[')
                error("'[' expected");
            int index = (int)getExpression();
            getToken();
            if (token != ']')
                error("']' expected");
            return index;
        }

        private void undefined()
        {
            if (nextToken() == '(')
                error("Undefined identifier");
            else if (pgm.getSize() == 1)
                return;
            else
                error("Undefined variable");
        }

        public void dump()
        {
            pgm?.dumpSymbolTable();
            pgm?.dumpProgram();
        }

        private void finishUp()
        {
            if (batchMacro)
                batchMacroImage = WindowManager.getCurrentImage();
            func?.updateDisplay();
            instance = null;
            if (!calledMacro || batchMacro)
            {
                if (batchMode)
                    showingProgress = true;
                batchMode = false;
                imageTable = imageActivations = null;
                WindowManager.setTempCurrentImage(null);
            }
            if (func?.plot != null)
            {
                func.plot.show();
                func.plot = null;
            }
            if (showingProgress)
                IJ.showProgress(0, 0);
            if (keysSet)
            {
                IJ.setKeyUp(Keys.Menu);
                IJ.setKeyUp(Keys.ShiftKey);
                IJ.setKeyUp(Keys.Space);
            }
            if (rgbWeights != null)
                ColorProcessor.setWeightingFactors(rgbWeights[0], rgbWeights[1], rgbWeights[2]);
            func?.closeWriter();
            if (func != null)
                func.roiManager = null;
            if (func != null && func.resultsPending)
            {
                ResultsTable rt = ResultsTable.getResultsTable();
                if (rt != null && rt.size() > 0)
                    rt.show("Results");
            }
            if (func?.unUpdatedTable != null)
                func.unUpdatedTable.show(func.unUpdatedTable.getTitle());
        }

        public static void abort() => instance?.abortMacro();

        public void abortMacro()
        {
            if (!calledMacro || batchMacro)
            {
                batchMode = false;
                imageTable = imageActivations = null;
            }
            func?.abortDialog();
            IJ.ShowStatus("Macro aborted");
            ignoreErrors = true;
            done = true;
            instance = null;
        }

        public void abort(string? message)
        {
            errorMessage = message;
            if (ignoreErrors)
            {
                done = true;
                finishUp();
            }
            else
            {
                error(message);
            }
        }

        public static Interpreter? getInstance() => instance;

        internal static void setInstance(Interpreter? i) => instance = i;

        public static void setBatchMode(bool b)
        {
            batchMode = b;
            if (!b)
                imageTable = imageActivations = null;
        }

        public static bool isBatchMode() => batchMode && !tempShowMode;

        public static int getBatchModeImageCount() => imageTable?.Count ?? 0;

        public static ImagePlus? getBatchModeImage(int id)
        {
            if (!batchMode || imageTable == null)
                return null;
            foreach (object obj in imageTable)
            {
                if (obj is ImagePlus imp && imp.getID() == id)
                    return imp;
            }
            return null;
        }

        public static void activateImage(ImagePlus? imp)
        {
            if (imageTable != null && imp != null)
            {
                imageActivations ??= new ArrayList();
                imageActivations.Remove(imp);
                imageActivations.Add(imp);
            }
        }

        public static int[] getBatchModeImageIDs()
        {
            if (!batchMode || imageTable == null)
                return Array.Empty<int>();
            int n = imageTable.Count;
            int[] imageIDs = new int[n];
            for (int i = 0; i < n; i++)
                imageIDs[i] = ((ImagePlus)imageTable[i]!).getID();
            return imageIDs;
        }

        public static void addBatchModeImage(ImagePlus? imp)
        {
            if (!batchMode || imp == null) return;
            imageTable ??= new ArrayList();
            if (!imageTable.Contains(imp))
                imageTable.Add(imp);
            activateImage(imp);
        }

        public static ImagePlus? getLastBatchModeImage()
        {
            if (!batchMode || imageTable == null || imageTable.Count == 0)
                return null;
            if (imageActivations != null && imageActivations.Count > 0)
                return imageActivations[imageActivations.Count - 1] as ImagePlus;
            return imageTable[imageTable.Count - 1] as ImagePlus;
        }

        public static RoiManager? getBatchModeRoiManager()
        {
            Interpreter? interp = getInstance();
            if (interp != null && isBatchMode() && RoiManager.getRawInstance() == null)
            {
                interp.func.roiManager ??= new RoiManager(true);
                return interp.func.roiManager;
            }
            return null;
        }

        public static bool isBatchModeRoiManager()
        {
            Interpreter? interp = getInstance();
            return interp != null && isBatchMode() && RoiManager.getRawInstance() == null;
        }

        public static void removeBatchModeImage(ImagePlus? imp)
        {
            if (imageTable != null && imp != null)
            {
                int index = imageTable.IndexOf(imp);
                if (index != -1)
                {
                    imageTable.RemoveAt(index);
                    imageActivations?.Remove(imp);
                    WindowManager.setTempCurrentImage(getLastBatchModeImage());
                }
            }
        }

        public static void setAdditionalFunctions(string? functions) => additionalFunctions = functions;

        public static string? getAdditionalFunctions() => additionalFunctions;

        public void setDebugger(Debugger? d) => debugger = d;
        public Debugger? getDebugger() => debugger;
        public void setDebugMode(int mode) => debugMode = mode;
        public int getLineNumber() => lineNumber;
        public static void setTempShowMode(bool mode) => tempShowMode = mode;

        public string[] getVariableNames()
        {
            int n = topOfStack + 1;
            string[] names = new string[n];
            for (int i = 0; i < n; i++)
                names[i] = pgm.table[stack![i]!.symTabIndex].str ?? "";
            return names;
        }

        public bool isDone() => done;
        public bool wasErrorOccurred() => wasError;

        public void setVariable(string name, double value)
        {
            if (stack == null) return;
            for (int i = 0; i <= topOfStack; i++)
            {
                int index = stack[i]!.symTabIndex;
                if (pgm.table[index].str == name)
                {
                    stack[i]!.setValue(value);
                    break;
                }
            }
        }

        public void setVariable(string name, string? str)
        {
            if (stack == null) return;
            for (int i = 0; i <= topOfStack; i++)
            {
                int index = stack[i]!.symTabIndex;
                if (pgm.table[index].str == name)
                {
                    stack[i]!.setString(str);
                    break;
                }
            }
        }

        public double getVariable(string name)
        {
            if (stack == null) return double.NaN;
            for (int i = 0; i <= topOfStack; i++)
            {
                int index = stack[i]!.symTabIndex;
                if (pgm.table[index].str == name)
                    return stack[i]!.getValue();
            }
            return double.NaN;
        }

        public double getVariable2(string name)
        {
            if (stack == null) return double.NaN;
            for (int i = topOfStack; i >= 0; i--)
            {
                int index = stack[i]!.symTabIndex;
                if (pgm.table[index].str == name)
                    return stack[i]!.getValue();
            }
            return double.NaN;
        }

        public string? getStringVariable(string name)
        {
            if (stack == null) return null;
            for (int i = topOfStack; i >= 0; i--)
            {
                int index = stack[i]!.symTabIndex;
                if (pgm.table[index].str == name)
                    return stack[i]!.getString();
            }
            return null;
        }

        public string? getVariableAsString(string name)
        {
            string? s = getStringVariable(name);
            if (s == null)
            {
                double value = getVariable2(name);
                if (!double.IsNaN(value)) s = value.ToString(CultureInfo.InvariantCulture);
            }
            return s;
        }

        public void setApplyMacroTable(ResultsTable? rt) => applyMacroTable = rt;
        public void setIgnoreErrors(bool ignore) => ignoreErrors = ignore;
        public string? getErrorMessage() => errorMessage;
    }
}
