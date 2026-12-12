using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;

namespace PdfPro9000.Domain.Tests
{
    public class SaneCommandsTests
    {
        [Fact]
        public void ParsesTheFormattedDeviceList()
        {
            var output = "test:0\tNoname frontend-tester\nepson2:net:192.0.2.20\tEpson Perfection V39\n\nbroken line\n";

            var devices = SaneCommands.ParseDevices(output);

            Assert.Equal(new[] { new ScannerDevice("test:0", "Noname frontend-tester"), new ScannerDevice("epson2:net:192.0.2.20", "Epson Perfection V39") }, devices);
        }

        [Fact]
        public void BuildsScanArguments()
        {
            var arguments = SaneCommands.ScanArguments(new ScannerDevice("test:0", "Test"), new ScanSettings(300, ScanColorMode.BlackAndWhite));

            Assert.Equal(new[] { "--device-name=test:0", "--format=png", "--resolution=300", "--mode=Lineart" }, arguments);
        }

        [Fact]
        public void NoDevices_IsEmpty()
        {
            Assert.Empty(SaneCommands.ParseDevices(string.Empty));
        }
    }
}
