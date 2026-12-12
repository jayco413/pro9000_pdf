using PdfPro9000.Domain.Models;

namespace PdfPro9000.Domain.Services
{
    /// <summary>
    /// Looks up the XObjects a content stream draws by name, from its resources.
    /// </summary>
    public interface IXObjectResolver
    {
        /// <summary>The object named <paramref name="name"/> (without the slash), or null when there is none.</summary>
        XObjectInfo? Resolve(string name);
    }
}
