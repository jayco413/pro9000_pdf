namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// The real clock.
    /// </summary>
    public sealed class SystemClock : IClock
    {
        /// <summary>The current local time.</summary>
        public DateTimeOffset Now => DateTimeOffset.Now;
    }
}
