namespace PdfPro9000.Domain.Models
{
    /// <summary>
    /// How the number part of a page label is written.
    /// </summary>
    public enum PageLabelStyle
    {
        /// <summary>No number: the label is only its prefix.</summary>
        None,

        /// <summary>1, 2, 3.</summary>
        Decimal,

        /// <summary>I, II, III.</summary>
        UpperRoman,

        /// <summary>i, ii, iii.</summary>
        LowerRoman,

        /// <summary>A to Z, then AA to ZZ, and so on.</summary>
        UpperLetters,

        /// <summary>a to z, then aa to zz, and so on.</summary>
        LowerLetters,
    }
}
