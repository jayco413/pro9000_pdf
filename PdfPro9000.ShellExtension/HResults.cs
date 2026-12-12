namespace PdfPro9000.ShellExtension
{
    /// <summary>COM result codes the extension returns.</summary>
    internal static class HResults
    {
        public const int Ok = 0;
        public const int False = 1;
        public const int Fail = unchecked((int)0x80004005);
        public const int Pointer = unchecked((int)0x80004003);
        public const int Unexpected = unchecked((int)0x8000FFFF);
        public const int NoAggregation = unchecked((int)0x80040110);
        public const int ClassNotAvailable = unchecked((int)0x80040111);
    }
}
