using System;

namespace ImageK.Macros
{
    /// <summary>This runtime exception is thrown by break and continue statements.</summary>
    internal class MacroException : Exception
    {
        private readonly int type;

        public MacroException(int type)
        {
            this.type = type;
        }

        public int getType()
        {
            return type;
        }
    }
}
