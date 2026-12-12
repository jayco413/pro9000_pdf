using System.Text;

namespace PdfPro9000.Domain.Services
{
    /// <summary>Makes field names from label text, unique within the form.</summary>
    public static class FormFieldNamer
    {
        /// <summary>Longest name <see cref="FromLabel"/> makes; longer labels are cut at a word break when one is near.</summary>
        public const int MaxLength = 40;

        /// <summary>
        /// Turns label text into a field name: trims fill-in characters and trailing punctuation, joins whitespace,
        /// and drops dots, which separate parent and child names in PDF field names.
        /// </summary>
        public static string FromLabel(string label)
        {
            ArgumentNullException.ThrowIfNull(label);
            var builder = new StringBuilder(label.Length);
            var space = false;
            foreach (var c in label)
            {
                if (char.IsWhiteSpace(c) || c is '_' or '.')
                {
                    space = builder.Length > 0;
                    continue;
                }

                if (char.IsControl(c))
                {
                    continue;
                }

                if (space)
                {
                    builder.Append(' ');
                    space = false;
                }

                builder.Append(c);
            }

            var name = builder.ToString().TrimEnd(':', ';', ',', '*', '-', '(', '[', ' ').TrimStart('*', '-', ' ');
            if (name.Length > MaxLength)
            {
                var cut = name.LastIndexOf(' ', MaxLength);
                name = name[..(cut > MaxLength / 2 ? cut : MaxLength)].TrimEnd();
            }

            return name;
        }

        /// <summary>The name, or the name with " 2", " 3" and so on when it is taken. Names compare case-sensitively, as PDF does.</summary>
        public static string Unique(string name, ISet<string> taken)
        {
            ArgumentNullException.ThrowIfNull(taken);
            if (!taken.Contains(name))
            {
                return name;
            }

            for (var i = 2; ; i++)
            {
                var candidate = $"{name} {i}";
                if (!taken.Contains(candidate))
                {
                    return candidate;
                }
            }
        }

        /// <summary>The default name for an unlabeled field of a kind, such as "Text" or "Check box".</summary>
        public static string Default(Models.FormFieldKind kind) => kind switch
        {
            Models.FormFieldKind.CheckBox => "Check box",
            Models.FormFieldKind.RadioButton => "Choice",
            Models.FormFieldKind.Dropdown => "Dropdown",
            Models.FormFieldKind.ListBox => "List",
            _ => "Text",
        };
    }
}
