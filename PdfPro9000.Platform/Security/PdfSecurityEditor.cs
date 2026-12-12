using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;
using PdfPro9000.Platform.Structure;

namespace PdfPro9000.Platform.Security
{
    /// <summary>
    /// Edits document information and applies password protection with PDFsharp, which can write encryption
    /// (PDFium cannot). Works on complete file bytes.
    /// </summary>
    public sealed class PdfSecurityEditor
    {
        private readonly IClock _clock;

        /// <param name="clock">Supplies the modification date written with document information.</param>
        public PdfSecurityEditor(IClock clock)
        {
            _clock = clock;
        }

        /// <summary>
        /// Writes title, author, subject and keywords.
        /// </summary>
        /// <param name="bytes">The current document.</param>
        /// <param name="update">New values.</param>
        /// <param name="password">The document's password, if it is encrypted.</param>
        public Task<byte[]> SetMetadataAsync(byte[] bytes, MetadataUpdate update, string? password) => Task.Run(() =>
        {
            using var document = PdfSharpFiles.Open(bytes, password);
            document.Info.Title = update.Title;
            document.Info.Author = update.Author;
            document.Info.Subject = update.Subject;
            document.Info.Keywords = update.Keywords;
            document.Info.ModificationDate = _clock.Now.LocalDateTime;
            return PdfSharpFiles.Save(document);
        });

        /// <summary>
        /// Encrypts the document with AES-256.
        /// </summary>
        /// <param name="bytes">The document, unencrypted or opened with <paramref name="currentPassword"/>.</param>
        /// <param name="options">Passwords and permissions.</param>
        /// <param name="currentPassword">The existing password, if the document is already encrypted.</param>
        public Task<byte[]> ProtectAsync(byte[] bytes, ProtectionOptions options, string? currentPassword) => Task.Run(() =>
        {
            if (string.IsNullOrEmpty(options.OpenPassword) && string.IsNullOrEmpty(options.PermissionsPassword))
            {
                throw new PdfOperationException("Enter an open password, a permissions password, or both.");
            }

            // Anyone with the open password counts as the owner when the two are the same, so restrictions would mean
            // nothing; and a random permissions password would lock the person out of changing them later.
            var restricted = !options.AllowPrinting || !options.AllowCopying || !options.AllowEditing;
            if (restricted && string.IsNullOrEmpty(options.PermissionsPassword))
            {
                throw new PdfOperationException("To limit printing, copying or editing, also enter a permissions password. Without one, anyone who can open the file could lift the limits.");
            }

            if (restricted && options.PermissionsPassword == options.OpenPassword)
            {
                throw new PdfOperationException("The password to change permissions must be different from the password to open, or anyone who can open the file could lift the limits.");
            }

            using var document = PdfSharpFiles.Open(bytes, currentPassword);
            var settings = document.SecuritySettings;
            document.SecurityHandler.SetEncryptionToV5(true);
            settings.UserPassword = options.OpenPassword;
            // With nothing restricted, the open password also lets its holder change the protection later.
            settings.OwnerPassword = string.IsNullOrEmpty(options.PermissionsPassword) ? options.OpenPassword : options.PermissionsPassword;
            settings.PermitPrint = options.AllowPrinting;
            settings.PermitFullQualityPrint = options.AllowPrinting;
            settings.PermitExtractContent = options.AllowCopying;
            settings.PermitModifyDocument = options.AllowEditing;
            settings.PermitAnnotations = options.AllowEditing;
            settings.PermitFormsFill = options.AllowEditing;
            settings.PermitAssembleDocument = options.AllowEditing;
            return PdfSharpFiles.Save(document);
        });
    }
}
