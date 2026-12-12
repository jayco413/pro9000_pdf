using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using PdfPro9000.Domain.Models;
using PdfPro9000.Platform.Pdfium;

namespace PdfPro9000.Platform.Scanning
{
    /// <summary>
    /// Scans through Windows Image Acquisition (WIA 2.0), which every Windows scanner driver supports. WIA's
    /// automation objects are used late-bound, on a thread of their own because they need a single-threaded apartment.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public sealed class WiaScanner : IScanner
    {
        private const int ScannerDeviceType = 1;
        private const string PngFormat = "{B96B3CAF-0728-11D3-9D7B-0000F81EF32E}";
        private const int HorizontalResolution = 6147;
        private const int VerticalResolution = 6148;
        private const int CurrentIntent = 6146;
        private const int IntentColor = 1;
        private const int IntentGray = 2;
        private const int IntentText = 4;

        /// <summary>The scanners WIA knows about, by their display names; other imaging devices such as cameras are left out.</summary>
        public Task<IReadOnlyList<ScannerDevice>> ListAsync(CancellationToken cancellationToken = default) => RunOnStaThread(() =>
        {
            var devices = new List<ScannerDevice>();
            dynamic manager = CreateManager();
            foreach (dynamic info in manager.DeviceInfos)
            {
                if ((int)info.Type != ScannerDeviceType)
                {
                    continue;
                }

                string name = info.DeviceID;
                foreach (dynamic property in info.Properties)
                {
                    if ((string)property.Name == "Name")
                    {
                        name = (string)property.Value;
                    }
                }

                devices.Add(new ScannerDevice((string)info.DeviceID, name));
            }

            return (IReadOnlyList<ScannerDevice>)devices;
        });

        /// <summary>Scans one page through WIA at the settings' resolution and color mode.</summary>
        /// <exception cref="PdfOperationException">WIA isn't available, the scanner is no longer connected, or it couldn't scan (for example, out of paper or busy).</exception>
        public Task<PageImage> ScanAsync(ScannerDevice device, ScanSettings settings, CancellationToken cancellationToken = default) => RunOnStaThread(() =>
        {
            dynamic manager = CreateManager();
            dynamic? match = null;
            foreach (dynamic info in manager.DeviceInfos)
            {
                if ((string)info.DeviceID == device.Id)
                {
                    match = info;
                }
            }

            if (match is null)
            {
                throw new PdfOperationException("The scanner isn't available any more. Check that it is on and connected.");
            }

            dynamic connected = match.Connect();
            dynamic item = connected.Items[1];
            foreach (dynamic property in item.Properties)
            {
                switch ((int)property.PropertyID)
                {
                    case HorizontalResolution:
                    case VerticalResolution:
                        property.Value = settings.Resolution;
                        break;
                    case CurrentIntent:
                        property.Value = settings.Mode switch
                        {
                            ScanColorMode.Gray => IntentGray,
                            ScanColorMode.BlackAndWhite => IntentText,
                            _ => IntentColor,
                        };
                        break;
                }
            }

            dynamic image = item.Transfer(PngFormat);
            byte[] bytes = image.FileData.BinaryData;
            return ScannedImage.Decode(bytes, settings.Resolution);
        });

        private static object CreateManager()
        {
            var type = Type.GetTypeFromProgID("WIA.DeviceManager") ?? throw new PdfOperationException("Windows Image Acquisition isn't available on this computer.");
            return Activator.CreateInstance(type) ?? throw new PdfOperationException("Windows Image Acquisition couldn't be started.");
        }

        /// <summary>Runs WIA work on its own single-threaded-apartment thread, turning WIA errors into readable ones.</summary>
        private static Task<T> RunOnStaThread<T>(Func<T> work)
        {
            var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            var thread = new Thread(() =>
            {
                try
                {
                    result.SetResult(work());
                }
                catch (COMException ex)
                {
                    result.SetException(new PdfOperationException(Describe(ex)));
                }
                catch (Exception ex) when (ex is PdfOperationException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
                {
                    result.SetException(ex is PdfOperationException ? ex : new PdfOperationException($"The scanner couldn't be used: {ex.Message}"));
                }
                catch (Exception ex)
                {
                    // Anything else unhandled on this thread would end the whole app and lose open documents; the
                    // caller's error handling reports it instead.
                    result.SetException(ex);
                }
            })
            {
                IsBackground = true,
                Name = "WIA scanner",
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return result.Task;
        }

        /// <summary>Plain words for WIA's most common errors.</summary>
        private static string Describe(COMException ex) => unchecked((uint)ex.HResult) switch
        {
            0x80210003 => "The scanner has no paper in its feeder.",
            0x80210006 => "The scanner is busy. Try again in a moment.",
            0x80210005 => "The scanner is offline. Check that it is on and connected.",
            0x80210001 => "The scanner reported a problem. Check it and try again.",
            0x80210064 => "The scan was canceled.",
            _ => $"The scanner couldn't scan ({ex.Message.Trim()}).",
        };
    }
}
