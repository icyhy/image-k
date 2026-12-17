using System;

namespace ImageK.Macros
{
    /// <summary>This runtime exception is thrown when return is invoked in a user-defined function.</summary>
    internal class ReturnException : Exception
    {
        public double value;
        public string? str;
        public Variable[]? array;
        public int arraySize;
    }
}
