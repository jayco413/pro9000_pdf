namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// The current time, abstracted so dates in headers, footers and file names can be tested.
    /// </summary>
    public interface IClock
    {
        /// <summary>The current local time.</summary>
        DateTimeOffset Now { get; }
    }
}
