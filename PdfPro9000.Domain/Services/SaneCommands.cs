using System.Globalization;
using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// The SANE <c>scanimage</c> arguments used on Linux, and reading its device list.
    /// </summary>
    public static class SaneCommands
    {
        /// <summary>A device list format with one device per line: its name, a tab, then vendor and model.</summary>
        public const string DeviceListFormat = "%d\t%v %m%n";

        /// <summary>Arguments that list the scanners, one per line in <see cref="DeviceListFormat"/>.</summary>
        public static IReadOnlyList<string> ListArguments() => new[] { $"--formatted-device-list={DeviceListFormat}" };

        /// <summary>Arguments that scan one page to PNG on standard output.</summary>
        public static IReadOnlyList<string> ScanArguments(ScannerDevice device, ScanSettings settings)
        {
            ArgumentNullException.ThrowIfNull(device);
            ArgumentNullException.ThrowIfNull(settings);
            return new[]
            {
                "--device-name=" + device.Id,
                "--format=png",
                "--resolution=" + settings.Resolution.ToString(CultureInfo.InvariantCulture),
                "--mode=" + Mode(settings.Mode),
            };
        }

        /// <summary>Reads the scanners from <c>scanimage</c> output in <see cref="DeviceListFormat"/>. Lines without a device name are skipped; a device with no vendor or model is named by its id.</summary>
        public static IReadOnlyList<ScannerDevice> ParseDevices(string output)
        {
            ArgumentNullException.ThrowIfNull(output);
            var devices = new List<ScannerDevice>();
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var tab = line.IndexOf('\t', StringComparison.Ordinal);
                if (tab <= 0)
                {
                    continue;
                }

                var id = line[..tab].Trim();
                var name = line[(tab + 1)..].Trim();
                devices.Add(new ScannerDevice(id, name.Length > 0 ? name : id));
            }

            return devices;
        }

        /// <summary>SANE's usual mode names; most backends use these.</summary>
        public static string Mode(ScanColorMode mode) => mode switch
        {
            ScanColorMode.Gray => "Gray",
            ScanColorMode.BlackAndWhite => "Lineart",
            _ => "Color",
        };
    }
}
