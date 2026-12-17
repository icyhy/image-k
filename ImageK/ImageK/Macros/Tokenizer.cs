using System;
using System.Globalization;
using System.Text;
using static ImageK.Macros.MacroConstants;

namespace ImageK.Macros
{
    /// <summary>
    /// This class converts an ImageJ macro file into a token stream.
    /// </summary>
    public class Tokenizer
    {
        private string src = "";
        private int pos;
        private int len;
        private int token;
        private string? tokenString;
        private double tokenValue;
        private Program pgm = null!;
        private int lineNumber = 1;

        public Program tokenize(string program)
        {
            src = program ?? "";
            pos = 0;
            len = src.Length;
            lineNumber = 1;
            pgm = new Program();
            do
            {
                getToken();
                addToken();
            } while (token != EOF);

            if (pgm.hasFunctions)
                addUserFunctions();

            return pgm;
        }

        private int peek(int offset = 0)
        {
            int idx = pos + offset;
            return idx >= 0 && idx < len ? src[idx] : -1;
        }

        private void skipWhitespaceAndComments()
        {
            while (pos < len)
            {
                char c = src[pos];
                if (c == '\r')
                {
                    pos++;
                    if (pos < len && src[pos] == '\n') pos++;
                    lineNumber++;
                }
                else if (c == '\n')
                {
                    pos++;
                    lineNumber++;
                }
                else if (c <= ' ' || (c >= 128 && c <= 255))
                {
                    pos++;
                }
                else if (c == '/' && peek(1) == '/')
                {
                    pos += 2;
                    while (pos < len && src[pos] != '\n' && src[pos] != '\r')
                        pos++;
                }
                else if (c == '/' && peek(1) == '*')
                {
                    pos += 2;
                    while (pos < len)
                    {
                        if (src[pos] == '\r')
                        {
                            pos++;
                            if (pos < len && src[pos] == '\n') pos++;
                            lineNumber++;
                        }
                        else if (src[pos] == '\n')
                        {
                            pos++;
                            lineNumber++;
                        }
                        else if (src[pos] == '*' && peek(1) == '/')
                        {
                            pos += 2;
                            break;
                        }
                        else
                        {
                            pos++;
                        }
                    }
                }
                else
                {
                    break;
                }
            }
        }

        private static bool isWordStart(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || c == '_';
        private static bool isWordPart(char c) => isWordStart(c) || (c >= '0' && c <= '9');

        private void getToken()
        {
            skipWhitespaceAndComments();
            if (pos >= len)
            {
                token = EOF;
                tokenString = "EOF";
                return;
            }

            char c = src[pos];
            if (c >= '0' && c <= '9')
            {
                readNumber();
                return;
            }
            if (isWordStart(c))
            {
                int start = pos++;
                while (pos < len && isWordPart(src[pos]))
                    pos++;
                tokenString = src.Substring(start, pos - start);
                token = WORD;
                return;
            }
            if (c == '"' || c == '\'')
            {
                readString(c);
                return;
            }

            pos++;
            int next = peek();
            switch (c)
            {
                case '+':
                    if (next == '+') { pos++; token = PLUS_PLUS; }
                    else if (next == '=') { pos++; token = PLUS_EQUAL; }
                    else token = '+';
                    break;
                case '-':
                    if (next == '-') { pos++; token = MINUS_MINUS; }
                    else if (next == '=') { pos++; token = MINUS_EQUAL; }
                    else token = '-';
                    break;
                case '*':
                    if (next == '=') { pos++; token = MUL_EQUAL; }
                    else token = '*';
                    break;
                case '/':
                    if (next == '=') { pos++; token = DIV_EQUAL; }
                    else token = '/';
                    break;
                case '=':
                    if (next == '=') { pos++; token = EQ; }
                    else token = '=';
                    break;
                case '!':
                    if (next == '=') { pos++; token = NEQ; }
                    else token = '!';
                    break;
                case '>':
                    if (next == '=') { pos++; token = GTE; }
                    else if (next == '>') { pos++; token = SHIFT_RIGHT; }
                    else token = GT;
                    break;
                case '<':
                    if (next == '=') { pos++; token = LTE; }
                    else if (next == '<') { pos++; token = SHIFT_LEFT; }
                    else token = LT;
                    break;
                case '&':
                    if (next == '&') { pos++; token = LOGICAL_AND; }
                    else token = '&';
                    break;
                case '|':
                    if (next == '|') { pos++; token = LOGICAL_OR; }
                    else token = '|';
                    break;
                default:
                    token = c;
                    break;
            }
            tokenString = null;
        }

        private void readNumber()
        {
            int start = pos;
            if (src[pos] == '0' && (peek(1) == 'x' || peek(1) == 'X'))
            {
                pos += 2;
                int hexStart = pos;
                while (pos < len && Uri.IsHexDigit(src[pos]))
                    pos++;
                string hex = src.Substring(hexStart, pos - hexStart);
                tokenValue = hex.Length > 0 && long.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long hv)
                    ? hv
                    : 0.0;
                tokenString = src.Substring(start, pos - start);
                token = NUMBER;
                return;
            }

            while (pos < len && src[pos] >= '0' && src[pos] <= '9')
                pos++;
            if (pos < len && src[pos] == '.')
            {
                pos++;
                while (pos < len && src[pos] >= '0' && src[pos] <= '9')
                    pos++;
            }
            if (pos < len && (src[pos] == 'e' || src[pos] == 'E'))
            {
                int expPos = pos + 1;
                if (expPos < len && (src[expPos] == '+' || src[expPos] == '-'))
                    expPos++;
                if (expPos < len && src[expPos] >= '0' && src[expPos] <= '9')
                {
                    pos = expPos;
                    while (pos < len && src[pos] >= '0' && src[pos] <= '9')
                        pos++;
                }
            }

            string numStr = src.Substring(start, pos - start);
            tokenValue = double.TryParse(numStr, NumberStyles.Float, CultureInfo.InvariantCulture, out double val)
                ? val
                : 0.0;
            tokenString = numStr;
            token = NUMBER;
        }

        private void readString(char quote)
        {
            pos++; // skip opening quote
            StringBuilder sb = new StringBuilder();
            while (pos < len)
            {
                char ch = src[pos++];
                if (ch == quote)
                    break;
                if (ch == '\\' && pos < len)
                {
                    char esc = src[pos++];
                    switch (esc)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case '\\': sb.Append('\\'); break;
                        case '"': sb.Append('"'); break;
                        case '\'': sb.Append('\''); break;
                        default: sb.Append(esc); break;
                    }
                }
                else
                {
                    if (ch == '\n') lineNumber++;
                    sb.Append(ch);
                }
            }
            tokenString = sb.ToString();
            token = STRING_CONSTANT;
        }

        private void addToken()
        {
            int tok = token;
            switch (token)
            {
                case WORD:
                    Symbol? symbol = pgm.lookupWord(tokenString!);
                    if (symbol != null)
                    {
                        int type = symbol.getFunctionType();
                        if (type == 0)
                        {
                            tok = symbol.type;
                            switch (tok)
                            {
                                case FUNCTION: pgm.hasFunctions = true; break;
                                case VAR: pgm.hasVars = true; break;
                                case MACRO: pgm.macroCount++; break;
                            }
                        }
                        else
                        {
                            tok = type;
                        }
                        tok += pgm.symTabLoc << TOK_SHIFT;
                    }
                    else
                    {
                        pgm.addSymbol(new Symbol(token, tokenString));
                        tok += pgm.stLoc << TOK_SHIFT;
                    }
                    break;
                case STRING_CONSTANT:
                    pgm.addSymbol(new Symbol(token, tokenString));
                    tok += pgm.stLoc << TOK_SHIFT;
                    break;
                case NUMBER:
                    pgm.addSymbol(new Symbol(tokenValue));
                    tok += pgm.stLoc << TOK_SHIFT;
                    break;
            }
            pgm.addToken(tok, lineNumber);
        }

        private void addUserFunctions()
        {
            int[] code = pgm.getCode();
            for (int i = 0; i < code.Length; i++)
            {
                int tok = code[i] & TOK_MASK;
                if (tok == FUNCTION && i + 1 < code.Length)
                {
                    int nextToken = code[i + 1] & TOK_MASK;
                    if (nextToken == WORD || (nextToken >= PREDEFINED_FUNCTION && nextToken <= ARRAY_FUNCTION))
                    {
                        int address = code[i + 1] >> TOK_SHIFT;
                        int address2 = address;
                        if (nextToken != WORD)
                        {
                            pgm.addSymbol(new Symbol(WORD, pgm.getSymbolTable()[address].str));
                            address2 = pgm.stLoc;
                            code[i + 1] = WORD + (address2 << TOK_SHIFT);
                        }
                        Symbol sym = pgm.getSymbolTable()[address2];
                        sym.type = USER_FUNCTION;
                        sym.value = i + 1;
                        for (int j = 0; j < code.Length; j++)
                        {
                            int t2 = code[j] & TOK_MASK;
                            if ((t2 == WORD || (t2 >= PREDEFINED_FUNCTION && t2 <= ARRAY_FUNCTION))
                                && (code[j] >> TOK_SHIFT) == address
                                && (j == 0 || (code[j - 1] & 0xfff) != FUNCTION))
                            {
                                code[j] = USER_FUNCTION + (address2 << TOK_SHIFT);
                            }
                            else if (t2 == EOF)
                                break;
                        }
                    }
                }
                else if (tok == EOF)
                    break;
            }
        }
    }
}
