namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// Kinds of personal information that search-and-redact can find without the person typing each one.
    /// </summary>
    [Flags]
    public enum RedactionPattern
    {
        /// <summary>No patterns; only typed terms are found.</summary>
        None = 0,
        /// <summary>Email addresses.</summary>
        EmailAddresses = 1,
        /// <summary>Phone numbers.</summary>
        PhoneNumbers = 2,
        /// <summary>U.S. Social Security numbers.</summary>
        SocialSecurityNumbers = 4,
        /// <summary>Payment card numbers that pass the Luhn check.</summary>
        CardNumbers = 8,
    }
}
