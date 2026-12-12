using PdfPro9000.Platform.Process;

namespace PdfPro9000
{
    /// <summary>
    /// What <see cref="Program"/> hands to the app: the single-instance channel and the command line.
    /// </summary>
    public sealed record StartupContext(SingleInstanceChannel Instance, string[] Args);
}
