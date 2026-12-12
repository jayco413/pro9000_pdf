namespace PdfPro9000.Platform.Security
{
    /// <summary>
    /// Password protection settings for Protect &gt; Encrypt with Password.
    /// </summary>
    /// <param name="OpenPassword">Needed to open the document; empty to let anyone open it.</param>
    /// <param name="PermissionsPassword">Needed to change the restrictions; empty to reuse the open password.</param>
    /// <param name="AllowPrinting">Readers may print.</param>
    /// <param name="AllowCopying">Readers may copy text and images.</param>
    /// <param name="AllowEditing">Readers may change pages, comments and form fields.</param>
    public sealed record ProtectionOptions(string OpenPassword, string PermissionsPassword, bool AllowPrinting, bool AllowCopying, bool AllowEditing);
}
