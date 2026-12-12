using PdfPro9000.Domain.Services;

namespace PdfPro9000.Platform.Tests
{
    public sealed class FixedClock : IClock
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 10, 9, 30, 0, TimeSpan.FromHours(-5));
    }
}
