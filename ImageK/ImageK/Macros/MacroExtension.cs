namespace ImageK.Macros
{
    public interface MacroExtension
    {
        public const int ARG_STRING = 0x01;
        public const int ARG_NUMBER = 0x02;
        public const int ARG_ARRAY = 0x04;

        public const int ARG_OUTPUT = 0x10;
        public const int ARG_OPTIONAL = 0x20;

        string? handleExtension(string name, object?[] args);

        ExtensionDescriptor[]? getExtensionFunctions();
    }
}
