using DocumentFormat.OpenXml.Packaging;
using W = DocumentFormat.OpenXml.Wordprocessing;

namespace Morph.Layout;

// What DocumentParser does not keep of a w:p's paragraph style, read from the package and keyed by the
// paragraph's Source ordinal: its w:outlineLvl below 9 (body text) — the paragraph's own, else its
// style's, else through the style's basedOn chain — and the style's w:name. A w:p without a w:pStyle, or
// naming one the styles part lacks, takes the default paragraph style. A styleId defined twice is its
// last definition, as in Word (DocumentParser.DropRedefinedStyles).
//
// The name tells Word's built-in styles apart from a template's own: Word writes a built-in style's
// w:name in English ("heading 1", "Title") whatever the UI language, while its styleId is localized
// ("Kop1", "berschrift1").
static class ParagraphStyles
{
    const int bodyText = 9;

    public readonly record struct SourceStyle(int? OutlineLevel, string? StyleName);

    public static Dictionary<int, SourceStyle> Of(WordprocessingDocument package)
    {
        var styles = new Dictionary<string, W.Style>(StringComparer.Ordinal);
        W.Style? defaultStyle = null;
        foreach (var style in package.MainDocumentPart?.StyleDefinitionsPart?.Styles?.Elements<W.Style>() ?? [])
        {
            if (style.Type?.Value != W.StyleValues.Paragraph ||
                style.StyleId?.Value is not { } styleId)
            {
                continue;
            }

            styles[styleId] = style;
            if (style.Default?.Value == true)
            {
                defaultStyle = style;
            }
        }

        var result = new Dictionary<int, SourceStyle>();
        foreach (var (paragraph, source) in SourceRuns.IndexAllParagraphs(SourceRuns.Stories(package)))
        {
            var properties = paragraph.ParagraphProperties;
            var style = properties?.ParagraphStyleId?.Val?.Value is { } styleId &&
                        styles.TryGetValue(styleId, out var named)
                ? named
                : defaultStyle;
            var level = properties?.OutlineLevel?.Val?.Value ?? StyleLevel(style, styles);
            var name = style?.StyleName?.Val?.Value;
            if (level is >= 0 and < bodyText ||
                name != null)
            {
                result[source] = new(level is >= 0 and < bodyText ? level : null, name);
            }
        }

        return result;
    }

    static int? StyleLevel(W.Style? style, Dictionary<string, W.Style> styles)
    {
        var seen = new HashSet<W.Style>(ReferenceEqualityComparer.Instance);
        while (style != null &&
               seen.Add(style))
        {
            if (style.StyleParagraphProperties?.OutlineLevel?.Val?.Value is { } level)
            {
                return level;
            }

            style = style.BasedOn?.Val?.Value is { } basedOn
                ? styles.GetValueOrDefault(basedOn)
                : null;
        }

        return null;
    }
}
