namespace PdfPro9000.Platform.Storage
{
    /// <summary>
    /// Where the app keeps its own files.
    /// </summary>
    public static class AppFolders
    {
        /// <summary>%LOCALAPPDATA%\PdfPro9000.</summary>
        public static string Data => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PdfPro9000");

        /// <summary>The saved signature image.</summary>
        public static string SignatureFile => Path.Combine(Data, "signature.png");
    }
}
