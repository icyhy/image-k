using System;

namespace ImageK.Util
{
    /**
     * This class allows for simple wildcard pattern matching. Possible
     * patterns allow to match single characters ('?') or any count of
     * characters ('*').<p>
     * Wildcard characters can be escaped (default: by an '\').<p>
     * This class always matches for the whole word.<p>
     */
    public class WildcardMatch
    {
        private char sc = '?';
        private char mc = '*';
        private char ec = '\\'; // Escape character
        private bool caseSensitive = true;
        private bool isEscaped = false;
        private int escCnt = 0;
        internal bool preceededByMultipleChar = false;

        public WildcardMatch()
        {
        }

        public WildcardMatch(char singleChar, char multipleChars)
        {
            this.sc = singleChar;
            this.mc = multipleChars;
        }

        /**
         * Sets new characters to be used as wildcard characters, overriding the
         * default of '?' for any single character match and '*' for any
         * amount of characters, including 0 characters.
         */
        public void setWildcardChars(char singleChar, char multipleChars)
        {
            this.sc = singleChar;
            this.mc = multipleChars;
        }

        /**
         * Sets the new character to be used as an escape character, overriding the
         * default of '\'.
         */
        public void setEscapeChar(char escapeChar)
        {
            this.ec = escapeChar;
        }

        public char getSingleWildcardChar()
        {
            return sc;
        }

        public char getMultipleWildcardChar()
        {
            return mc;
        }

        public char getEscapeChar()
        {
            return ec;
        }

        /**
         * Makes pattern matching case insensitive.
         * @param caseSensitive false for case insensitivity. Default is case
         * sensitive match.
         */
        public void setCaseSensitive(bool caseSensitive)
        {
            this.caseSensitive = caseSensitive;
        }

        public bool getCaseSensitive()
        {
            return caseSensitive;
        }

        /**
         * Matches a string against a pattern with wildcards. Two wildcard types
         * are supported: single character match (defaults to '?') and ANY
         * character match ('*'), matching any count of characters including 0.
         * Wildcard characters may be escaped by an escape character, which
         * defaults to '\'.
         */
        public bool match(string s, string pattern)
        {
            if (s == null || pattern == null)
                return false;
            preceededByMultipleChar = false;
            isEscaped = false;
            if (!caseSensitive)
            {
                pattern = pattern.ToLowerInvariant();
                s = s.ToLowerInvariant();
            }
            int offset = 0;
            if (pattern.Length == 0)
                return s.Length == 0;

            while (true)
            {
                string ps = getNextSubString(pattern);
                int len = ps.Length;
                pattern = pattern.Substring(len + escCnt);

                if (len > 0 && isWildcard(ps[0]) && escCnt == 0)
                {
                    offset = getWildcardOffset(ps[0]);
                    if (isSingleWildcardChar(ps[0]))
                    {
                        if (s.Length == 0)
                            return false;
                        s = s.Substring(1);
                    }
                    if (pattern.Length == 0)
                    {
                        return s.Length <= offset || preceededByMultipleChar;
                    }
                }
                else
                {
                    int idx = s.IndexOf(ps, StringComparison.Ordinal);
                    if (idx < 0 || (idx > offset && !preceededByMultipleChar))
                    {
                        return false;
                    }
                    s = s.Substring(idx + len);
                    preceededByMultipleChar = false;
                }
                if (pattern.Length == 0)
                {
                    return s.Length == 0;
                }
            }
        }

        private string getNextSubString(string pat)
        {
            escCnt = 0;
            if (string.Empty.Equals(pat))
            {
                return "";
            }
            if (isWildcard(pat[0]))
            {
                // if '?' is preceeded by '*', we need special considerations:
                if (pat.Length > 1 && !isSingleWildcardChar(pat[0]) && isSingleWildcardChar(pat[1]))
                {
                    preceededByMultipleChar = true;
                }
                return pat.Substring(0, 1);
            }
            else
            {
                string s = "";
                int i = 0;
                while (i < pat.Length && !isWildcard(pat[i], isEscaped))
                {
                    if (pat[i] == ec)
                    {
                        isEscaped = !isEscaped;
                        if (!isEscaped)
                        {
                            s += pat[i];
                        }
                        escCnt++;
                    }
                    else if (isWildcard(pat[i]))
                    {
                        isEscaped = false;
                        s += pat[i];
                    }
                    else
                    {
                        s += pat[i];
                    }
                    i++;
                }
                return s;
            }
        }

        private bool isWildcard(char c, bool isEsc)
        {
            return !isEsc && isWildcard(c);
        }

        private bool isSingleWildcardChar(char c)
        {
            return c == sc;
        }

        private bool isWildcard(char c)
        {
            return c == mc || c == sc;
        }

        private int getWildcardOffset(char c)
        {
            if (c == mc)
            {
                return int.MaxValue;
            }
            return 0;
        }
    }
}
