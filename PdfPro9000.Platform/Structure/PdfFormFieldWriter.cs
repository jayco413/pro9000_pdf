using System.Globalization;
using System.Text;
using PdfPro9000.Domain.Models;
using PdfPro9000.Domain.Services;
using PdfPro9000.Platform.Pdfium;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;

namespace PdfPro9000.Platform.Structure
{
    /// <summary>
    /// Creates, lists, changes and removes interactive form fields (AcroForm). PDFium can fill fields but not make
    /// them, so this works on the file with PDFsharp. A field is found again by its name, page and box, because
    /// saving renumbers the file's objects.
    /// </summary>
    public static class PdfFormFieldWriter
    {
        private const int ReadOnlyFlag = 1 << 0;
        private const int RequiredFlag = 1 << 1;
        private const int MultilineFlag = 1 << 12;
        private const int NoToggleToOffFlag = 1 << 14;
        private const int RadioFlag = 1 << 15;
        private const int PushButtonFlag = 1 << 16;
        private const int ComboFlag = 1 << 17;
        private const double SameBox = 0.5;

        /// <summary>
        /// The fields that can be edited here (text, check box, radio button, dropdown and list fields), one entry per
        /// widget, in the order of the form's field tree.
        /// </summary>
        public static Task<IReadOnlyList<FormFieldInfo>> ListAsync(byte[] bytes, string? password) => Task.Run(() =>
        {
            using var document = PdfSharpFiles.Open(bytes, password);
            return (IReadOnlyList<FormFieldInfo>)Read(document).Select(w => w.Info).ToList();
        });

        /// <summary>Adds the fields. Names already in use get a number added; a radio button joins the group of its name.</summary>
        public static Task<byte[]> AddAsync(byte[] bytes, string? password, IReadOnlyList<FormFieldSpec> fields) => Task.Run(() =>
        {
            ArgumentNullException.ThrowIfNull(fields);
            using var document = OpenForEditing(bytes, password);
            var existing = Read(document).ToList();
            var taken = new HashSet<string>(Places(document).Select(p => p.Name), StringComparer.Ordinal);
            var form = AcroForm(document);
            foreach (var spec in fields)
            {
                if (spec.PageIndex < 0 || spec.PageIndex >= document.PageCount)
                {
                    throw new PdfOperationException("That page isn't in the document.");
                }

                var page = document.Pages[spec.PageIndex];
                if (spec.Kind == FormFieldKind.RadioButton)
                {
                    AddRadio(document, form, page, spec, existing, taken);
                    continue;
                }

                var name = FormFieldNamer.Unique(Clean(spec.Name, spec.Kind), taken);
                taken.Add(name);
                var field = NewWidget(document, page, spec);
                field.Elements["/T"] = new PdfString(name, PdfStringEncoding.Unicode);
                SetFieldType(document, field, spec);
                Fields(form).Elements.Add(field.Reference!);
            }

            return PdfSharpFiles.Save(document);
        });

        /// <summary>Changes a field's name, help text, flags and choices.</summary>
        public static Task<byte[]> ChangeAsync(byte[] bytes, string? password, FormFieldInfo target, FormFieldChange change) => Task.Run(() =>
        {
            ArgumentNullException.ThrowIfNull(target);
            ArgumentNullException.ThrowIfNull(change);
            using var document = OpenForEditing(bytes, password);
            var widgets = Read(document);
            var widget = Find(widgets, target);
            var field = widget.Field;
            var newName = FormFieldNamer.FromLabel(change.NewName);
            if (newName.Length == 0)
            {
                throw new PdfOperationException("A field needs a name.");
            }

            var parentName = widget.Info.Name.Contains('.', StringComparison.Ordinal) ? widget.Info.Name[..widget.Info.Name.LastIndexOf('.')] + "." : string.Empty;
            var fullName = parentName + newName;
            if (fullName != widget.Info.Name && widgets.Any(w => w.Info.Name == fullName))
            {
                throw new PdfOperationException($"Another field is already named \"{fullName}\".");
            }

            field.Elements["/T"] = new PdfString(newName, PdfStringEncoding.Unicode);
            SetText(field, "/TU", change.Tooltip);
            var flags = Flags(field);
            flags = change.Required ? flags | RequiredFlag : flags & ~RequiredFlag;
            flags = change.ReadOnly ? flags | ReadOnlyFlag : flags & ~ReadOnlyFlag;
            field.Elements["/Ff"] = new PdfInteger(flags);
            if (widget.Info.Kind is FormFieldKind.Dropdown or FormFieldKind.ListBox)
            {
                field.Elements["/Opt"] = Options(document, change.Options);
                field.Elements.Remove("/I");
                if (Deref(Inherited(field, "/V")) is PdfString value && !change.Options.Contains(value.Value))
                {
                    field.Elements.Remove("/V");
                }
            }

            return PdfSharpFiles.Save(document);
        });

        /// <summary>Removes one field; for a radio button, only that button (and the group with its last button).</summary>
        public static Task<byte[]> RemoveAsync(byte[] bytes, string? password, FormFieldInfo target) => Task.Run(() =>
        {
            ArgumentNullException.ThrowIfNull(target);
            using var document = OpenForEditing(bytes, password);
            var form = AcroForm(document);
            var widget = Find(Read(document), target);
            RemoveFromPage(document, widget.Widget);
            if (!ReferenceEquals(widget.Widget, widget.Field))
            {
                var kids = Deref(widget.Field.Elements["/Kids"]) as PdfArray;
                Remove(kids, widget.Widget);
                if (kids is not null && kids.Elements.Count > 0)
                {
                    return PdfSharpFiles.Save(document);
                }

                foreach (var other in FieldWidgets(widget.Field))
                {
                    RemoveFromPage(document, other);
                }
            }

            // Take the field out of its parent, and any parent left empty out of its own.
            var current = widget.Field;
            while (true)
            {
                var parent = Deref(current.Elements["/Parent"]) as PdfDictionary;
                var siblings = parent is null ? Fields(form) : Deref(parent.Elements["/Kids"]) as PdfArray;
                Remove(siblings, current);
                Remove(Deref(form.Elements["/CO"]) as PdfArray, current);
                if (parent is null || siblings is null || siblings.Elements.Count > 0)
                {
                    break;
                }

                current = parent;
            }

            return PdfSharpFiles.Save(document);
        });

        private static PdfDocument OpenForEditing(byte[] bytes, string? password)
        {
            var document = PdfSharpFiles.Open(bytes, password);
            try
            {
                var form = Deref(document.Internals.Catalog.Elements["/AcroForm"]) as PdfDictionary;
                if (form?.Elements.ContainsKey("/XFA") == true)
                {
                    throw new PdfOperationException("This is an XFA form. Its fields are defined in a way only XFA-capable software can change.");
                }

                if (form is not null && AllFields(form).Any(f => Inherited(f, "/FT") is PdfName { Value: "/Sig" } && f.Elements.ContainsKey("/V")))
                {
                    throw new PdfOperationException("This document is digitally signed. Changing its fields would break the signature.");
                }

                return document;
            }
            catch
            {
                document.Dispose();
                throw;
            }
        }

        private static void AddRadio(PdfDocument document, PdfDictionary form, PdfPage page, FormFieldSpec spec, List<WidgetEntry> existing, HashSet<string> taken)
        {
            var groupName = Clean(spec.Name, FormFieldKind.RadioButton);
            var group = existing.FirstOrDefault(w => w.Info.Name == groupName && w.Info.Kind == FormFieldKind.RadioButton)?.Field;
            if (group is null)
            {
                groupName = FormFieldNamer.Unique(groupName, taken);
                taken.Add(groupName);
                group = new PdfDictionary(document);
                document.Internals.AddObject(group);
                group.Elements["/FT"] = new PdfName("/Btn");
                group.Elements["/Ff"] = new PdfInteger(RadioFlag | NoToggleToOffFlag | (spec.Required ? RequiredFlag : 0));
                group.Elements["/T"] = new PdfString(groupName, PdfStringEncoding.Unicode);
                group.Elements["/V"] = new PdfName("/Off");
                group.Elements["/Kids"] = new PdfArray(document);
                SetText(group, "/TU", spec.Tooltip);
                Fields(form).Elements.Add(group.Reference!);
                // Later buttons of the same name in this call join this group.
                existing.Add(new WidgetEntry(new FormFieldInfo(groupName, FormFieldKind.RadioButton, spec.PageIndex, spec.Rect), group, group));
            }

            var states = new HashSet<string>(FieldWidgets(group).SelectMany(OnStates), StringComparer.Ordinal);
            var state = StateName(spec.RadioValue);
            for (var i = 2; states.Contains(state); i++)
            {
                state = StateName(spec.RadioValue) + i.ToString(CultureInfo.InvariantCulture);
            }

            var widget = NewWidget(document, page, spec with { Kind = FormFieldKind.RadioButton });
            widget.Elements["/Parent"] = group.Reference!;
            widget.Elements["/AS"] = new PdfName("/Off");
            SetStates(document, widget, spec, state, radio: true);
            ((PdfArray)Deref(group.Elements["/Kids"])!).Elements.Add(widget.Reference!);
        }

        private static PdfDictionary NewWidget(PdfDocument document, PdfPage page, FormFieldSpec spec)
        {
            var widget = new PdfDictionary(document);
            document.Internals.AddObject(widget);
            widget.Elements["/Type"] = new PdfName("/Annot");
            widget.Elements["/Subtype"] = new PdfName("/Widget");
            widget.Elements["/Rect"] = Numbers(document, spec.Rect.Left, spec.Rect.Bottom, spec.Rect.Right, spec.Rect.Top);
            widget.Elements["/F"] = new PdfInteger(4);
            widget.Elements["/P"] = page.Reference!;
            var look = new PdfDictionary(document);
            if (spec.Border)
            {
                look.Elements["/BC"] = Numbers(document, 0.5, 0.5, 0.5);
                look.Elements["/BG"] = Numbers(document, 1, 1, 1);
                var border = new PdfDictionary(document);
                border.Elements["/W"] = new PdfInteger(1);
                border.Elements["/S"] = new PdfName("/S");
                widget.Elements["/BS"] = border;
            }

            var rotation = ((page.Rotate % 360) + 360) % 360;
            if (rotation != 0)
            {
                look.Elements["/R"] = new PdfInteger(rotation);
            }

            if (spec.Kind is FormFieldKind.CheckBox or FormFieldKind.RadioButton)
            {
                look.Elements["/CA"] = new PdfString(spec.Kind == FormFieldKind.CheckBox ? "4" : "l");
            }

            widget.Elements["/MK"] = look;
            if (spec.Kind != FormFieldKind.RadioButton)
            {
                SetText(widget, "/TU", spec.Tooltip);
            }

            var annotations = Deref(page.Elements["/Annots"]) as PdfArray;
            if (annotations is null)
            {
                annotations = new PdfArray(document);
                page.Elements["/Annots"] = annotations;
            }

            annotations.Elements.Add(widget.Reference!);
            return widget;
        }

        private static void SetFieldType(PdfDocument document, PdfDictionary field, FormFieldSpec spec)
        {
            var required = spec.Required ? RequiredFlag : 0;
            switch (spec.Kind)
            {
                case FormFieldKind.CheckBox:
                    field.Elements["/FT"] = new PdfName("/Btn");
                    field.Elements["/Ff"] = new PdfInteger(required);
                    field.Elements["/V"] = new PdfName("/Off");
                    field.Elements["/AS"] = new PdfName("/Off");
                    SetStates(document, field, spec, "Yes", radio: false);
                    break;
                case FormFieldKind.Dropdown:
                case FormFieldKind.ListBox:
                    field.Elements["/FT"] = new PdfName("/Ch");
                    field.Elements["/Ff"] = new PdfInteger(required | (spec.Kind == FormFieldKind.Dropdown ? ComboFlag : 0));
                    field.Elements["/Opt"] = Options(document, spec.Options);
                    field.Elements["/DA"] = new PdfString("/Helv 10 Tf 0 g");
                    SetNormal(document, field, spec, FormAppearance.Frame(spec.Rect.Width, spec.Rect.Height, spec.Border) + FormAppearance.EmptyText);
                    break;
                default:
                    var multiline = spec.Kind == FormFieldKind.MultilineText;
                    field.Elements["/FT"] = new PdfName("/Tx");
                    field.Elements["/Ff"] = new PdfInteger(required | (multiline ? MultilineFlag : 0));
                    // Size 0 fits the text to a one-line field; a multi-line field wraps at a fixed size.
                    field.Elements["/DA"] = new PdfString(multiline ? "/Helv 10 Tf 0 g" : "/Helv 0 Tf 0 g");
                    SetNormal(document, field, spec, FormAppearance.Frame(spec.Rect.Width, spec.Rect.Height, spec.Border) + FormAppearance.EmptyText);
                    break;
            }
        }

        private static void SetNormal(PdfDocument document, PdfDictionary widget, FormFieldSpec spec, string content)
        {
            var appearance = new PdfDictionary(document);
            appearance.Elements["/N"] = Stream(document, spec.Rect, content, dingbats: false).Reference!;
            widget.Elements["/AP"] = appearance;
        }

        private static void SetStates(PdfDocument document, PdfDictionary widget, FormFieldSpec spec, string onState, bool radio)
        {
            var states = new PdfDictionary(document);
            states.Elements["/" + onState] = Stream(document, spec.Rect, FormAppearance.On(spec.Rect.Width, spec.Rect.Height, spec.Border, radio), dingbats: true).Reference!;
            states.Elements["/Off"] = Stream(document, spec.Rect, FormAppearance.Frame(spec.Rect.Width, spec.Rect.Height, spec.Border, radio), dingbats: false).Reference!;
            var appearance = new PdfDictionary(document);
            appearance.Elements["/N"] = states;
            widget.Elements["/AP"] = appearance;
        }

        private static PdfDictionary Stream(PdfDocument document, PdfRect rect, string content, bool dingbats)
        {
            var form = new PdfDictionary(document);
            form.Elements["/Type"] = new PdfName("/XObject");
            form.Elements["/Subtype"] = new PdfName("/Form");
            form.Elements["/BBox"] = Numbers(document, 0, 0, rect.Width, rect.Height);
            var resources = new PdfDictionary(document);
            if (dingbats)
            {
                var fonts = new PdfDictionary(document);
                fonts.Elements["/ZaDb"] = Font(document, "/ZapfDingbats", winAnsi: false);
                resources.Elements["/Font"] = fonts;
            }

            form.Elements["/Resources"] = resources;
            form.CreateStream(Encoding.ASCII.GetBytes(content));
            document.Internals.AddObject(form);
            return form;
        }

        /// <summary>The document's form dictionary, made if missing, with the fonts fields draw with.</summary>
        private static PdfDictionary AcroForm(PdfDocument document)
        {
            if (Deref(document.Internals.Catalog.Elements["/AcroForm"]) is not PdfDictionary form)
            {
                form = new PdfDictionary(document);
                document.Internals.AddObject(form);
                document.Internals.Catalog.Elements["/AcroForm"] = form.Reference!;
            }

            Fields(form);
            if (!form.Elements.ContainsKey("/DA"))
            {
                form.Elements["/DA"] = new PdfString("/Helv 0 Tf 0 g");
            }

            if (Deref(form.Elements["/DR"]) is not PdfDictionary resources)
            {
                resources = new PdfDictionary(document);
                form.Elements["/DR"] = resources;
            }

            if (Deref(resources.Elements["/Font"]) is not PdfDictionary fonts)
            {
                fonts = new PdfDictionary(document);
                resources.Elements["/Font"] = fonts;
            }

            if (!fonts.Elements.ContainsKey("/Helv"))
            {
                fonts.Elements["/Helv"] = Font(document, "/Helvetica", winAnsi: true);
            }

            if (!fonts.Elements.ContainsKey("/ZaDb"))
            {
                fonts.Elements["/ZaDb"] = Font(document, "/ZapfDingbats", winAnsi: false);
            }

            // Viewers draw values in the new fields themselves.
            form.Elements["/NeedAppearances"] = new PdfBoolean(true);
            return form;
        }

        private static PdfArray Fields(PdfDictionary form)
        {
            if (Deref(form.Elements["/Fields"]) is PdfArray fields)
            {
                return fields;
            }

            fields = new PdfArray(form.Owner);
            form.Elements["/Fields"] = fields;
            return fields;
        }

        private static PdfDictionary Font(PdfDocument document, string baseFont, bool winAnsi)
        {
            var font = new PdfDictionary(document);
            font.Elements["/Type"] = new PdfName("/Font");
            font.Elements["/Subtype"] = new PdfName("/Type1");
            font.Elements["/BaseFont"] = new PdfName(baseFont);
            if (winAnsi)
            {
                font.Elements["/Encoding"] = new PdfName("/WinAnsiEncoding");
            }

            document.Internals.AddObject(font);
            return font;
        }

        /// <summary>
        /// Where every field's widgets are, push buttons and signature fields included (which <see cref="ListAsync"/>
        /// leaves out, as they can't be edited here), so new fields keep clear of them and their names.
        /// </summary>
        public static Task<IReadOnlyList<FormFieldPlace>> ListPlacesAsync(byte[] bytes, string? password) => Task.Run(() =>
        {
            using var document = PdfSharpFiles.Open(bytes, password);
            return (IReadOnlyList<FormFieldPlace>)Places(document);
        });

        private static List<FormFieldPlace> Places(PdfDocument document)
        {
            var result = new List<FormFieldPlace>();
            if (Deref(document.Internals.Catalog.Elements["/AcroForm"]) is not PdfDictionary form)
            {
                return result;
            }

            var pages = WidgetPages(document);
            foreach (var field in TerminalFields(form))
            {
                var name = FullName(field);
                foreach (var widget in FieldWidgets(field))
                {
                    if (pages.TryGetValue(widget, out var pageIndex) && RectOf(widget) is { } rect)
                    {
                        result.Add(new FormFieldPlace(name, pageIndex, rect));
                    }
                }
            }

            return result;
        }

        /// <summary>The page each annotation is on.</summary>
        private static Dictionary<PdfDictionary, int> WidgetPages(PdfDocument document)
        {
            var pages = new Dictionary<PdfDictionary, int>(ReferenceEqualityComparer.Instance);
            for (var i = 0; i < document.PageCount; i++)
            {
                if (Deref(document.Pages[i].Elements["/Annots"]) is PdfArray annotations)
                {
                    foreach (var item in annotations.Elements)
                    {
                        if (Deref(item) is PdfDictionary annotation)
                        {
                            pages.TryAdd(annotation, i);
                        }
                    }
                }
            }

            return pages;
        }

        /// <summary>Every field's widgets with what they are, in the order of the form's field tree.</summary>
        private static IReadOnlyList<WidgetEntry> Read(PdfDocument document)
        {
            if (Deref(document.Internals.Catalog.Elements["/AcroForm"]) is not PdfDictionary form)
            {
                return Array.Empty<WidgetEntry>();
            }

            var pages = WidgetPages(document);
            var result = new List<WidgetEntry>();
            foreach (var field in TerminalFields(form))
            {
                var kind = KindOf(field);
                if (kind is null)
                {
                    continue;
                }

                var name = FullName(field);
                var flags = Flags(field);
                var options = Deref(Inherited(field, "/Opt")) is PdfArray opt ? opt.Elements.Select(OptionText).ToList() : new List<string>();
                foreach (var widget in FieldWidgets(field))
                {
                    if (!pages.TryGetValue(widget, out var pageIndex) || RectOf(widget) is not { } rect)
                    {
                        continue;
                    }

                    var info = new FormFieldInfo(name, kind.Value, pageIndex, rect)
                    {
                        Options = options,
                        RadioValue = kind == FormFieldKind.RadioButton ? OnStates(widget).FirstOrDefault() ?? string.Empty : string.Empty,
                        Tooltip = Deref(Inherited(field, "/TU")) is PdfString tip ? tip.Value : string.Empty,
                        Required = (flags & RequiredFlag) != 0,
                        ReadOnly = (flags & ReadOnlyFlag) != 0,
                    };
                    result.Add(new WidgetEntry(info, field, widget));
                }
            }

            return result;
        }

        private static WidgetEntry Find(IReadOnlyList<WidgetEntry> widgets, FormFieldInfo target) =>
            widgets.FirstOrDefault(w => w.Info.Name == target.Name && w.Info.PageIndex == target.PageIndex
                && Math.Abs(w.Info.Rect.Left - target.Rect.Left) <= SameBox && Math.Abs(w.Info.Rect.Bottom - target.Rect.Bottom) <= SameBox
                && Math.Abs(w.Info.Rect.Right - target.Rect.Right) <= SameBox && Math.Abs(w.Info.Rect.Top - target.Rect.Top) <= SameBox)
            ?? throw new PdfOperationException($"The field \"{target.Name}\" isn't in the document any more.");

        private static FormFieldKind? KindOf(PdfDictionary field)
        {
            var flags = Flags(field);
            return (Deref(Inherited(field, "/FT")) as PdfName)?.Value switch
            {
                "/Tx" => (flags & MultilineFlag) != 0 ? FormFieldKind.MultilineText : FormFieldKind.Text,
                "/Btn" when (flags & PushButtonFlag) != 0 => null,
                "/Btn" => (flags & RadioFlag) != 0 ? FormFieldKind.RadioButton : FormFieldKind.CheckBox,
                "/Ch" => (flags & ComboFlag) != 0 ? FormFieldKind.Dropdown : FormFieldKind.ListBox,
                _ => null,
            };
        }

        /// <summary>Fields with no child fields (their kids, if any, are only widgets).</summary>
        private static IEnumerable<PdfDictionary> TerminalFields(PdfDictionary form)
        {
            var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
            var stack = new Stack<PdfDictionary>(Items(Deref(form.Elements["/Fields"]) as PdfArray).Reverse());
            while (stack.Count > 0)
            {
                var field = stack.Pop();
                if (!visited.Add(field))
                {
                    continue;
                }

                var children = Items(Deref(field.Elements["/Kids"]) as PdfArray).Where(k => k.Elements.ContainsKey("/T")).ToList();
                if (children.Count == 0)
                {
                    yield return field;
                    continue;
                }

                for (var i = children.Count - 1; i >= 0; i--)
                {
                    stack.Push(children[i]);
                }
            }
        }

        private static IEnumerable<PdfDictionary> AllFields(PdfDictionary form)
        {
            var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
            var stack = new Stack<PdfDictionary>(Items(Deref(form.Elements["/Fields"]) as PdfArray));
            while (stack.Count > 0)
            {
                var field = stack.Pop();
                if (visited.Add(field))
                {
                    yield return field;
                    foreach (var kid in Items(Deref(field.Elements["/Kids"]) as PdfArray))
                    {
                        stack.Push(kid);
                    }
                }
            }
        }

        /// <summary>A field's widgets: its kids, or the field itself when field and widget are one dictionary.</summary>
        private static IEnumerable<PdfDictionary> FieldWidgets(PdfDictionary field)
        {
            var kids = Items(Deref(field.Elements["/Kids"]) as PdfArray).Where(k => !k.Elements.ContainsKey("/T")).ToList();
            return kids.Count > 0 ? kids : field.Elements.ContainsKey("/Rect") ? new[] { field } : Array.Empty<PdfDictionary>();
        }

        private static IEnumerable<PdfDictionary> Items(PdfArray? array) =>
            array is null ? Enumerable.Empty<PdfDictionary>() : array.Elements.Select(Deref).OfType<PdfDictionary>();

        private static IEnumerable<string> OnStates(PdfDictionary widget) =>
            Deref(widget.Elements["/AP"]) is PdfDictionary ap && Deref(ap.Elements["/N"]) is PdfDictionary normal
                ? normal.Elements.Keys.Select(k => k.TrimStart('/')).Where(k => k != "Off")
                : Enumerable.Empty<string>();

        private static string FullName(PdfDictionary field)
        {
            var parts = new List<string>();
            for (var current = field; current is not null && parts.Count < 32; current = Deref(current.Elements["/Parent"]) as PdfDictionary)
            {
                if (Deref(current.Elements["/T"]) is PdfString part)
                {
                    parts.Add(part.Value);
                }
            }

            parts.Reverse();
            return string.Join('.', parts);
        }

        private static PdfItem? Inherited(PdfDictionary field, string key)
        {
            for (var (current, depth) = (field, 0); current is not null && depth < 32; current = Deref(current.Elements["/Parent"]) as PdfDictionary, depth++)
            {
                if (current.Elements.ContainsKey(key))
                {
                    return current.Elements[key];
                }
            }

            return null;
        }

        private static int Flags(PdfDictionary field) => Deref(Inherited(field, "/Ff")) switch
        {
            PdfInteger value => value.Value,
            PdfReal value => (int)value.Value,
            _ => 0,
        };

        private static PdfRect? RectOf(PdfDictionary widget)
        {
            if (Deref(widget.Elements["/Rect"]) is not PdfArray array || array.Elements.Count < 4)
            {
                return null;
            }

            var values = array.Elements.Take(4).Select(Number).ToArray();
            return new PdfRect(values[0], values[1], values[2], values[3]);
        }

        private static double Number(PdfItem? item) => Deref(item) switch
        {
            PdfInteger value => value.Value,
            PdfReal value => value.Value,
            PdfLongInteger value => value.Value,
            _ => 0,
        };

        private static string OptionText(PdfItem item) => Deref(item) switch
        {
            PdfString text => text.Value,
            PdfArray pair when pair.Elements.Count >= 2 && Deref(pair.Elements[1]) is PdfString shown => shown.Value,
            _ => string.Empty,
        };

        private static PdfArray Options(PdfDocument document, IReadOnlyList<string> options)
        {
            var array = new PdfArray(document);
            foreach (var option in options.Where(o => o.Length > 0).Distinct(StringComparer.Ordinal))
            {
                array.Elements.Add(new PdfString(option, PdfStringEncoding.Unicode));
            }

            return array;
        }

        private static void RemoveFromPage(PdfDocument document, PdfDictionary widget)
        {
            for (var i = 0; i < document.PageCount; i++)
            {
                Remove(Deref(document.Pages[i].Elements["/Annots"]) as PdfArray, widget);
            }
        }

        private static void Remove(PdfArray? array, PdfDictionary item)
        {
            if (array is null)
            {
                return;
            }

            for (var i = array.Elements.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(Deref(array.Elements[i]), item))
                {
                    array.Elements.RemoveAt(i);
                }
            }
        }

        private static void SetText(PdfDictionary dictionary, string key, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                dictionary.Elements.Remove(key);
            }
            else
            {
                dictionary.Elements[key] = new PdfString(value.Trim(), PdfStringEncoding.Unicode);
            }
        }

        private static string Clean(string name, FormFieldKind kind)
        {
            var cleaned = FormFieldNamer.FromLabel(name ?? string.Empty);
            return cleaned.Length > 0 ? cleaned : FormFieldNamer.Default(kind);
        }

        /// <summary>A radio button's "on" state as a PDF name: letters, digits, hyphens and underscores.</summary>
        private static string StateName(string value)
        {
            var name = new string((value ?? string.Empty).Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').ToArray());
            return name.Length > 0 ? name : "Choice";
        }

        private static PdfArray Numbers(PdfDocument document, params double[] values)
        {
            var array = new PdfArray(document);
            foreach (var value in values)
            {
                array.Elements.Add(new PdfReal(Math.Round(value, 3)));
            }

            return array;
        }

        private static PdfItem? Deref(PdfItem? item) => item is PdfReference reference ? reference.Value : item;
    }
}
