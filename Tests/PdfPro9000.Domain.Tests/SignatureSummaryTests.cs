using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class SignatureSummaryTests
    {
        [Theory]
        [InlineData(new long[] { 0, 100, 302, 50 }, 352, 100, true)]
        [InlineData(new long[] { 0, 100, 302, 50 }, 400, 100, true)] // the file grew afterwards
        [InlineData(new long[] { 0, 100, 300, 50 }, 352, 100, false)] // the gap isn't the signature
        [InlineData(new long[] { 10, 100, 302, 50 }, 352, 100, false)] // doesn't start at the beginning
        [InlineData(new long[] { 0, 100, 302, 80 }, 352, 100, false)] // runs past the end
        [InlineData(new long[] { 0, 100 }, 352, 100, false)]
        public void ByteRange_IsSound(long[] range, long length, int contents, bool expected)
        {
            Assert.Equal(expected, SignatureByteRange.IsSound(range, length, contents));
        }

        [Fact]
        public void ByteRange_CoversWholeFile()
        {
            Assert.True(SignatureByteRange.CoversWholeFile(new long[] { 0, 100, 302, 50 }, 352));
            Assert.False(SignatureByteRange.CoversWholeFile(new long[] { 0, 100, 302, 50 }, 400));
        }

        [Fact]
        public void Headline_PutsTheWorstNewsFirst()
        {
            var good = Check(SignatureIntegrity.Intact, SignatureTrust.Trusted);
            var unknown = Check(SignatureIntegrity.Intact, SignatureTrust.Unknown);
            var altered = Check(SignatureIntegrity.Altered, SignatureTrust.Trusted);

            Assert.Equal("This document is signed, and the signed content is unchanged.", SignatureSummary.Headline(new[] { good }));
            Assert.Contains("identity can't be confirmed", SignatureSummary.Headline(new[] { good, unknown }), StringComparison.Ordinal);
            Assert.Contains("changed after signing", SignatureSummary.Headline(new[] { unknown, altered }), StringComparison.Ordinal);
            Assert.Equal(string.Empty, SignatureSummary.Headline(Array.Empty<SignatureCheck>()));
        }

        [Fact]
        public void Describe_ExplainsEachPart()
        {
            var text = SignatureSummary.Describe(Check(SignatureIntegrity.Intact, SignatureTrust.Unknown) with { ChangedAfter = true, Reason = "Approved" });

            Assert.Contains("Signed by Ann", text, StringComparison.Ordinal);
            Assert.Contains("Reason: Approved", text, StringComparison.Ordinal);
            Assert.Contains("hasn't changed", text, StringComparison.Ordinal);
            Assert.Contains("added to after signing", text, StringComparison.Ordinal);
            Assert.Contains("self-made", text, StringComparison.Ordinal);
        }

        private static SignatureCheck Check(SignatureIntegrity integrity, SignatureTrust trust) =>
            new("Ann", null, string.Empty, integrity, trust, trust == SignatureTrust.Trusted ? string.Empty : "self-made certificate.", false);

        [Fact]
        public void TheGap_MustBeTheSignaturesOwnHexString()
        {
            var file = System.Text.Encoding.ASCII.GetBytes("AAAA<0aFF>BBBB");
            var range = new long[] { 0, 4, 10, 4 };

            Assert.True(SignatureByteRange.GapHoldsContents(file, range, new byte[] { 0x0A, 0xFF }));
            Assert.False(SignatureByteRange.GapHoldsContents(file, range, new byte[] { 0x0A, 0xFE }));
            Assert.False(SignatureByteRange.GapHoldsContents(System.Text.Encoding.ASCII.GetBytes("AAAA(0aFF)BBBB"), range, new byte[] { 0x0A, 0xFF }));
            Assert.False(SignatureByteRange.GapHoldsContents(System.Text.Encoding.ASCII.GetBytes("AAAA<0aZF>BBBB"), range, new byte[] { 0x0A, 0xFF }));
            Assert.False(SignatureByteRange.GapHoldsContents(file, new long[] { 0, 4, 10 }, new byte[] { 0x0A, 0xFF }));
        }
    }
}
