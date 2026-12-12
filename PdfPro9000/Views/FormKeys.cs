using Avalonia.Input;

namespace PdfPro9000.Views
{
    /// <summary>
    /// Maps the keys that edit form fields to the Windows virtual-key codes PDFium's form engine expects on every
    /// system.
    /// </summary>
    public static class FormKeys
    {
        /// <summary>Returns the virtual-key code, or 0 for keys that don't go to a form field.</summary>
        public static int VirtualKey(Key key) => key switch
        {
            Key.Back => 0x08,
            Key.Tab => 0x09,
            Key.Return => 0x0D,
            Key.End => 0x23,
            Key.Home => 0x24,
            Key.Left => 0x25,
            Key.Up => 0x26,
            Key.Right => 0x27,
            Key.Down => 0x28,
            Key.Delete => 0x2E,
            _ => 0,
        };
    }
}
