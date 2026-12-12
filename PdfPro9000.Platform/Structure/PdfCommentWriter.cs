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
    /// Adds text boxes, callouts, clouds and stamps, and restyles comments, with PDFsharp. PDFium can't give these
    /// comments a drawing that names its own font, which other readers need, so they are written here as standard
    /// annotations (FreeText, Polygon with a cloud border, Stamp) with complete appearance streams. Works on complete
    /// file bytes.
    /// </summary>
    public sealed class PdfCommentWriter
    {
        private const string FreeText = "/FreeText";
        private const string Polygon = "/Polygon";
        private readonly IClock _clock;

        /// <summary>Writes comments, dating them with <paramref name="clock"/>.</summary>
        public PdfCommentWriter(IClock clock)
        {
            _clock = clock;
        }

        /// <summary>Adds a text box in <paramref name="box"/> (page space).</summary>
        public Task<byte[]> AddTextBoxAsync(byte[] bytes, string? password, int pageIndex, PdfRect box, string text, TextBoxStyle style, string author) =>
            Edit(bytes, password, pageIndex, (document, page) =>
            {
                var appearance = CommentAppearance.TextBox(box, Rotation(page), text, style);
                var annotation = NewAnnotation(document, page, FreeText, appearance.BoundingBox, author, text);
                WriteTextBoxKeys(annotation, style);
                SetAppearance(document, annotation, appearance);
            });

        /// <summary>Adds a callout: a text box in <paramref name="box"/> with a line to <paramref name="target"/>.</summary>
        public Task<byte[]> AddCalloutAsync(byte[] bytes, string? password, int pageIndex, PdfRect box, PdfPoint target, string text, TextBoxStyle style, string author) =>
            Edit(bytes, password, pageIndex, (document, page) =>
            {
                var (appearance, line) = CommentAppearance.Callout(box, target, Rotation(page), text, style);
                var annotation = NewAnnotation(document, page, FreeText, appearance.BoundingBox, author, text);
                WriteTextBoxKeys(annotation, style);
                annotation.Elements["/IT"] = new PdfName("/FreeTextCallout");
                annotation.Elements["/CL"] = Numbers(document, line.SelectMany(point => new[] { point.X, point.Y }));
                annotation.Elements["/LE"] = new PdfName("/OpenArrow");
                annotation.Elements["/RD"] = Inset(document, appearance.BoundingBox, box);
                SetAppearance(document, annotation, appearance);
            });

        /// <summary>Adds a cloud around <paramref name="inner"/> (page space).</summary>
        public Task<byte[]> AddCloudAsync(byte[] bytes, string? password, int pageIndex, PdfRect inner, MarkupColor color, double width, string author) =>
            Edit(bytes, password, pageIndex, (document, page) =>
            {
                var appearance = CommentAppearance.Cloud(inner, color, width);
                var annotation = NewAnnotation(document, page, Polygon, appearance.BoundingBox, author, string.Empty);
                annotation.Elements["/Vertices"] = Numbers(document, new[] { inner.Left, inner.Bottom, inner.Right, inner.Bottom, inner.Right, inner.Top, inner.Left, inner.Top });
                var effect = new PdfDictionary(document);
                effect.Elements["/S"] = new PdfName("/C");
                effect.Elements["/I"] = new PdfInteger(1);
                annotation.Elements["/BE"] = effect;
                annotation.Elements["/C"] = Rgb(document, color);
                annotation.Elements["/BS"] = Border(document, width);
                annotation.Elements["/RD"] = Inset(document, appearance.BoundingBox, inner);
                SetAppearance(document, annotation, appearance);
            });

        /// <summary>Adds a rubber stamp in <paramref name="box"/> (page space), signed with the author and date.</summary>
        public Task<byte[]> AddStampAsync(byte[] bytes, string? password, int pageIndex, PdfRect box, StampKind kind, string author) =>
            Edit(bytes, password, pageIndex, (document, page) =>
            {
                var date = _clock.Now.ToString("d", CultureInfo.CurrentCulture);
                var detail = string.IsNullOrWhiteSpace(author) ? date : $"{author}, {date}";
                var appearance = CommentAppearance.Stamp(box, Rotation(page), kind, detail);
                var annotation = NewAnnotation(document, page, "/Stamp", box, author, CommentAppearance.StampLabel(kind));
                annotation.Elements["/Name"] = new PdfName("/" + CommentAppearance.StampName(kind));
                annotation.Elements["/C"] = Rgb(document, CommentAppearance.StampColor(kind));
                SetAppearance(document, annotation, appearance);
            });

        /// <summary>
        /// Changes a comment's text. A text box or callout is redrawn with the new text; other comments only change
        /// the text shown in their popup.
        /// </summary>
        public Task<byte[]> SetTextAsync(byte[] bytes, string? password, int pageIndex, int annotationIndex, string text) =>
            EditAnnotation(bytes, password, pageIndex, annotationIndex, (document, page, annotation) =>
            {
                annotation.Elements["/Contents"] = new PdfString(text, PdfStringEncoding.Unicode);
                if (annotation.Elements.GetName("/Subtype") == FreeText)
                {
                    RedrawTextBox(document, page, annotation, ReadTextBoxStyle(annotation));
                }
            });

        /// <summary>
        /// Gives a comment a new color, line width and opacity (and, for a text box or callout, text color and size).
        /// Text boxes, callouts and clouds are redrawn here; other comments lose their old drawing so the viewer
        /// draws them again in the new style. Image stamps and rubber stamps keep their look.
        /// </summary>
        public Task<byte[]> RestyleAsync(byte[] bytes, string? password, int pageIndex, int annotationIndex, CommentStyle style) =>
            EditAnnotation(bytes, password, pageIndex, annotationIndex, (document, page, annotation) =>
            {
                ArgumentNullException.ThrowIfNull(style);
                var subtype = annotation.Elements.GetName("/Subtype");
                var opacity = Math.Clamp(style.Opacity, 0.1, 1);
                switch (subtype)
                {
                    case FreeText:
                        var current = ReadTextBoxStyle(annotation);
                        var textBox = current with
                        {
                            FontSize = Math.Clamp(style.FontSize, 4, 144),
                            TextColor = style.TextColor,
                            BorderColor = style.LineWidth > 0 ? style.Color : null,
                            BorderWidth = Math.Max(0, style.LineWidth),
                        };
                        WriteTextBoxKeys(annotation, textBox);
                        SetOpacity(annotation, opacity);
                        RedrawTextBox(document, page, annotation, textBox);
                        break;
                    case Polygon when annotation.Elements.ContainsKey("/BE"):
                        var inner = Shrink(ReadRect(annotation), ReadInset(annotation));
                        var width = Math.Max(0.5, style.LineWidth);
                        var cloud = CommentAppearance.Cloud(inner, style.Color, width);
                        annotation.Elements["/Rect"] = Rect(document, cloud.BoundingBox);
                        annotation.Elements["/RD"] = Inset(document, cloud.BoundingBox, inner);
                        annotation.Elements["/C"] = Rgb(document, style.Color);
                        annotation.Elements["/BS"] = Border(document, width);
                        SetOpacity(annotation, opacity);
                        SetAppearance(document, annotation, cloud);
                        break;
                    case "/Stamp":
                        throw new PdfOperationException("Stamps, signatures and images keep their look. Delete the stamp and add another instead.");
                    case "/Square" or "/Circle" or "/Ink" or "/Line" or "/Highlight" or "/Underline" or "/StrikeOut" or "/Squiggly" or "/Text":
                        annotation.Elements["/C"] = Rgb(document, style.Color);
                        if (subtype is not ("/Highlight" or "/Underline" or "/StrikeOut" or "/Squiggly" or "/Text"))
                        {
                            annotation.Elements["/BS"] = Border(document, Math.Max(0.5, style.LineWidth));
                        }

                        SetOpacity(annotation, opacity);

                        // PDFium draws these comment types from their keys when they have no drawing of their own.
                        annotation.Elements.Remove("/AP");
                        break;
                    default:
                        throw new PdfOperationException("This kind of comment can't be restyled.");
                }
            });

        /// <summary>
        /// Reads a comment's current color, line width and opacity (and, for a text box or callout, its text color and
        /// size), so a restyle can start from them. Keys the comment doesn't have take the values a new comment of
        /// that kind would get.
        /// </summary>
        /// <param name="bytes">The document.</param>
        /// <param name="password">The document's password, if it has one.</param>
        /// <param name="pageIndex">The zero-based page the comment is on.</param>
        /// <param name="annotationIndex">The comment's index among the page's annotations.</param>
        /// <param name="fallback">The style to use for anything the comment doesn't record.</param>
        public static Task<CommentStyle> ReadStyleAsync(byte[] bytes, string? password, int pageIndex, int annotationIndex, CommentStyle fallback) => Task.Run(() =>
        {
            ArgumentNullException.ThrowIfNull(fallback);
            using var document = PdfSharpFiles.Open(bytes, password);
            if (pageIndex < 0 || pageIndex >= document.PageCount
                || Annotations(document.Pages[pageIndex], create: false) is not { } annotations
                || annotationIndex < 0 || annotationIndex >= annotations.Elements.Count
                || Deref(annotations.Elements[annotationIndex]) is not PdfDictionary annotation)
            {
                throw new PdfOperationException("The comment no longer exists.");
            }

            var opacity = annotation.Elements.ContainsKey("/CA") ? Math.Clamp(annotation.Elements.GetReal("/CA"), 0.1, 1) : 1;
            if (annotation.Elements.GetName("/Subtype") == FreeText)
            {
                var textBox = ReadTextBoxStyle(annotation);
                return new CommentStyle(textBox.BorderColor ?? fallback.Color, textBox.BorderColor is null ? 0 : textBox.BorderWidth, opacity, textBox.TextColor, textBox.FontSize);
            }

            var width = annotation.Elements.GetDictionary("/BS") is { } border && border.Elements.ContainsKey("/W")
                ? border.Elements.GetReal("/W")
                : Deref(annotation.Elements["/Border"]) is PdfArray { Elements.Count: >= 3 } legacy ? legacy.Elements.GetReal(2) : fallback.LineWidth;
            return new CommentStyle(ReadColor(annotation, "/C") ?? fallback.Color, width, opacity, fallback.TextColor, fallback.FontSize);
        });

        /// <summary>The look of a text box or callout as stored in the file.</summary>
        internal static TextBoxStyle ReadTextBoxStyle(PdfDictionary annotation)
        {
            var defaults = TextBoxStyle.Default;
            DefaultAppearanceParser.TryParse(annotation.Elements.GetString("/DA"), out var size, out var textColor);
            var width = annotation.Elements.GetDictionary("/BS")?.Elements.GetReal("/W") ?? defaults.BorderWidth;
            return new TextBoxStyle(
                size > 0 ? size : defaults.FontSize,
                textColor,
                width > 0 ? ReadColor(annotation, "/C") : null,
                ReadColor(annotation, "/IC"),
                width);
        }

        private Task<byte[]> Edit(byte[] bytes, string? password, int pageIndex, Action<PdfDocument, PdfPage> change) => Task.Run(() =>
        {
            using var document = PdfSharpFiles.Open(bytes, password);
            if (pageIndex < 0 || pageIndex >= document.PageCount)
            {
                throw new PdfOperationException("That page isn't in the document.");
            }

            change(document, document.Pages[pageIndex]);
            return PdfSharpFiles.Save(document);
        });

        private Task<byte[]> EditAnnotation(byte[] bytes, string? password, int pageIndex, int annotationIndex, Action<PdfDocument, PdfPage, PdfDictionary> change) =>
            Edit(bytes, password, pageIndex, (document, page) =>
            {
                // PDFium numbers a page's annotations in /Annots order, the same order read here.
                var annotations = Annotations(page, create: false);
                if (annotations is null || annotationIndex < 0 || annotationIndex >= annotations.Elements.Count
                    || Deref(annotations.Elements[annotationIndex]) is not PdfDictionary annotation)
                {
                    throw new PdfOperationException("The comment no longer exists.");
                }

                change(document, page, annotation);
                annotation.Elements["/M"] = new PdfString(PdfDateParser.Format(_clock.Now));
            });

        private PdfDictionary NewAnnotation(PdfDocument document, PdfPage page, string subtype, PdfRect rect, string author, string contents)
        {
            var annotation = new PdfDictionary(document);
            document.Internals.AddObject(annotation);
            var now = new PdfString(PdfDateParser.Format(_clock.Now));
            annotation.Elements["/Type"] = new PdfName("/Annot");
            annotation.Elements["/Subtype"] = new PdfName(subtype);
            annotation.Elements["/Rect"] = Rect(document, rect);
            annotation.Elements["/F"] = new PdfInteger(4);
            annotation.Elements["/P"] = page.Reference!;
            annotation.Elements["/T"] = new PdfString(author ?? string.Empty, PdfStringEncoding.Unicode);
            annotation.Elements["/M"] = now;
            annotation.Elements["/CreationDate"] = now;
            if (!string.IsNullOrEmpty(contents))
            {
                annotation.Elements["/Contents"] = new PdfString(contents, PdfStringEncoding.Unicode);
            }

            Annotations(page, create: true)!.Elements.Add(annotation.Reference!);
            return annotation;
        }

        private static void RedrawTextBox(PdfDocument document, PdfPage page, PdfDictionary annotation, TextBoxStyle style)
        {
            var text = annotation.Elements.GetString("/Contents") ?? string.Empty;
            var rect = ReadRect(annotation);
            if (annotation.Elements.GetName("/IT") == "/FreeTextCallout" && annotation.Elements.GetArray("/CL") is { Elements.Count: >= 2 } line)
            {
                var box = Shrink(rect, ReadInset(annotation));
                var target = new PdfPoint(line.Elements.GetReal(0), line.Elements.GetReal(1));
                var (callout, points) = CommentAppearance.Callout(box, target, Rotation(page), text, style);
                annotation.Elements["/Rect"] = Rect(document, callout.BoundingBox);
                annotation.Elements["/RD"] = Inset(document, callout.BoundingBox, box);
                annotation.Elements["/CL"] = Numbers(document, points.SelectMany(point => new[] { point.X, point.Y }));
                SetAppearance(document, annotation, callout);
                return;
            }

            SetAppearance(document, annotation, CommentAppearance.TextBox(rect, Rotation(page), text, style));
        }

        private static void WriteTextBoxKeys(PdfDictionary annotation, TextBoxStyle style)
        {
            var document = annotation.Owner;
            annotation.Elements["/DA"] = new PdfString(CommentAppearance.DefaultAppearance(style));
            annotation.Elements["/DS"] = new PdfString(string.Create(CultureInfo.InvariantCulture, $"font: Helvetica {style.FontSize:0.##}pt; color: {style.TextColor.ToHex()}"));
            annotation.Elements["/BS"] = Border(document, style.BorderColor is null ? 0 : style.BorderWidth);
            SetOrRemove(annotation, "/C", style.BorderColor is { } border ? Rgb(document, border) : null);
            SetOrRemove(annotation, "/IC", style.FillColor is { } fill ? Rgb(document, fill) : null);
        }

        /// <summary>Gives the annotation <paramref name="appearance"/> as its normal appearance, with the fonts it uses.</summary>
        private static void SetAppearance(PdfDocument document, PdfDictionary annotation, AppearanceStream appearance)
        {
            var form = new PdfDictionary(document);
            form.Elements["/Type"] = new PdfName("/XObject");
            form.Elements["/Subtype"] = new PdfName("/Form");
            form.Elements["/BBox"] = Rect(document, appearance.BoundingBox);
            var m = appearance.Matrix;
            form.Elements["/Matrix"] = Numbers(document, new[] { m.A, m.B, m.C, m.D, m.E, m.F });
            var resources = new PdfDictionary(document);
            if (appearance.UsesFont)
            {
                var fonts = new PdfDictionary(document);
                fonts.Elements["/Helv"] = StandardFont(document, "/Helvetica");
                fonts.Elements["/HeBo"] = StandardFont(document, "/Helvetica-Bold");
                resources.Elements["/Font"] = fonts;
            }

            if (annotation.Elements.ContainsKey("/CA") && annotation.Elements.GetReal("/CA") < 1)
            {
                var state = new PdfDictionary(document);
                state.Elements["/CA"] = new PdfReal(annotation.Elements.GetReal("/CA"));
                state.Elements["/ca"] = new PdfReal(annotation.Elements.GetReal("/CA"));
                var states = new PdfDictionary(document);
                states.Elements["/GS0"] = state;
                resources.Elements["/ExtGState"] = states;
            }

            form.Elements["/Resources"] = resources;
            var content = resources.Elements.ContainsKey("/ExtGState") ? "/GS0 gs\n" + appearance.Content : appearance.Content;
            form.CreateStream(Encoding.ASCII.GetBytes(content));
            document.Internals.AddObject(form);
            var normal = new PdfDictionary(document);
            normal.Elements["/N"] = form.Reference!;
            annotation.Elements["/AP"] = normal;
        }

        private static PdfDictionary StandardFont(PdfDocument document, string name)
        {
            var font = new PdfDictionary(document);
            font.Elements["/Type"] = new PdfName("/Font");
            font.Elements["/Subtype"] = new PdfName("/Type1");
            font.Elements["/BaseFont"] = new PdfName(name);
            font.Elements["/Encoding"] = new PdfName("/WinAnsiEncoding");
            return font;
        }

        private static PdfArray? Annotations(PdfPage page, bool create)
        {
            if (Deref(page.Elements["/Annots"]) is PdfArray existing)
            {
                return existing;
            }

            if (!create)
            {
                return null;
            }

            var annotations = new PdfArray(page.Owner);
            page.Elements["/Annots"] = annotations;
            return annotations;
        }

        private static int Rotation(PdfPage page) => ((page.Rotate / 90 % 4) + 4) % 4;

        private static void SetOpacity(PdfDictionary annotation, double opacity)
        {
            if (opacity >= 1)
            {
                annotation.Elements.Remove("/CA");
            }
            else
            {
                annotation.Elements["/CA"] = new PdfReal(opacity);
            }
        }

        private static void SetOrRemove(PdfDictionary dictionary, string key, PdfItem? value)
        {
            if (value is null)
            {
                dictionary.Elements.Remove(key);
            }
            else
            {
                dictionary.Elements[key] = value;
            }
        }

        private static MarkupColor? ReadColor(PdfDictionary annotation, string key)
        {
            if (Deref(annotation.Elements[key]) is not PdfArray { Elements.Count: 3 } rgb)
            {
                return null;
            }

            static byte Channel(double value) => (byte)Math.Round(Math.Clamp(value, 0, 1) * 255);
            return new MarkupColor(Channel(rgb.Elements.GetReal(0)), Channel(rgb.Elements.GetReal(1)), Channel(rgb.Elements.GetReal(2)));
        }

        private static PdfRect ReadRect(PdfDictionary annotation)
        {
            var array = Deref(annotation.Elements["/Rect"]) as PdfArray;
            if (array is not { Elements.Count: 4 })
            {
                throw new PdfOperationException("The comment has no position.");
            }

            return new PdfRect(array.Elements.GetReal(0), array.Elements.GetReal(1), array.Elements.GetReal(2), array.Elements.GetReal(3));
        }

        /// <summary>The /RD differences: left, bottom, right, top.</summary>
        private static double[] ReadInset(PdfDictionary annotation) =>
            Deref(annotation.Elements["/RD"]) is PdfArray { Elements.Count: 4 } rd
                ? Enumerable.Range(0, 4).Select(rd.Elements.GetReal).ToArray()
                : new double[4];

        private static PdfRect Shrink(PdfRect rect, double[] inset) =>
            new(rect.Left + inset[0], rect.Bottom + inset[1], rect.Right - inset[2], rect.Top - inset[3]);

        private static PdfArray Inset(PdfDocument document, PdfRect outer, PdfRect inner) =>
            Numbers(document, new[] { inner.Left - outer.Left, inner.Bottom - outer.Bottom, outer.Right - inner.Right, outer.Top - inner.Top });

        private static PdfArray Rect(PdfDocument document, PdfRect rect) =>
            Numbers(document, new[] { rect.Left, rect.Bottom, rect.Right, rect.Top });

        private static PdfArray Rgb(PdfDocument document, MarkupColor color) =>
            Numbers(document, new[] { color.R / 255.0, color.G / 255.0, color.B / 255.0 });

        private static PdfDictionary Border(PdfDocument document, double width)
        {
            var border = new PdfDictionary(document);
            border.Elements["/W"] = new PdfReal(Math.Round(width, 3));
            border.Elements["/S"] = new PdfName("/S");
            return border;
        }

        private static PdfArray Numbers(PdfDocument document, IEnumerable<double> values)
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
