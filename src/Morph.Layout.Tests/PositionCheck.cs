using System.Text;
using Morph.Layout;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

// The position check: every word Morph.Layout reports must be drawn in the PDF that came out of the same
// layout pass, at the same left, right and baseline. BladPluizer puts its redaction rectangles and word
// references on these boxes, so a box that drifts from the drawn text breaks anonymization silently.
//
// The PDF side is PdfPig's letters: a letter's StartBaseLine is where the pen was when it was drawn, its
// EndBaseLine where the advance took the pen. That is what LayoutWord.Box spans horizontally (pen to pen
// plus advance, not ink), and LayoutWord.Baseline is the letters' baseline. A word's letters are the ones
// on its baseline that lie, pen to pen, inside the box: a tab leader's first dot can start inside the word
// it follows, but runs past it. A text effect that draws the text twice on the same spot (a shadow, an
// outline) is one letter per spot.
static class PositionCheck
{
    public const double Tolerance = 0.01;

    public sealed record Miss(int Page, string Word, string Drawn, double Left, double Right, double Baseline);

    public sealed record Result(int Words, int Skipped, double MaxDeviation, IReadOnlyList<Miss> Misses);

    public static Result Check(string docxPath)
    {
        var result = DocxLayoutConverter.Convert(docxPath);
        using var pdf = PdfDocument.Open(result.Pdf);
        int words = 0, skipped = 0;
        var maxDeviation = 0d;
        var misses = new List<Miss>();
        foreach (var layoutPage in result.Layout.Pages)
        {
            var page = pdf.GetPage(layoutPage.Number);
            var height = page.Height;
            var letters = page.Letters
                .Where(_ => !string.IsNullOrWhiteSpace(_.Value))
                .ToList();
            foreach (var word in layoutPage.Lines.SelectMany(_ => _.Words))
            {
                // A rotated word's box is the bounding box of the turned text: no pen line to compare.
                if (word.Rotation != 0)
                {
                    skipped++;
                    continue;
                }

                words++;
                var baseline = height - word.Baseline;
                var drawn = letters
                    .Where(_ => Math.Abs(_.StartBaseLine.Y - baseline) <= Tolerance &&
                                _.StartBaseLine.X >= word.Box.X - Tolerance &&
                                _.EndBaseLine.X <= word.Box.Right + Tolerance)
                    .OrderBy(_ => _.StartBaseLine.X)
                    .ToList();
                drawn = drawn
                    .Where((letter, index) => index == 0 ||
                                              letter.Value != drawn[index - 1].Value ||
                                              Math.Abs(letter.StartBaseLine.X - drawn[index - 1].StartBaseLine.X) > Tolerance)
                    .ToList();
                var drawnText = Text(drawn);
                if (drawn.Count == 0 || !SameText(drawnText, Expected(word)))
                {
                    misses.Add(new(layoutPage.Number, word.Text, drawnText, double.NaN, double.NaN, double.NaN));
                    continue;
                }

                var left = drawn[0].StartBaseLine.X - word.Box.X;
                var right = drawn.Max(_ => _.EndBaseLine.X) - word.Box.Right;
                var baselineDeviation = drawn.Max(_ => Math.Abs(_.StartBaseLine.Y - baseline));
                var deviation = Math.Max(Math.Max(Math.Abs(left), Math.Abs(right)), baselineDeviation);
                maxDeviation = Math.Max(maxDeviation, deviation);
                if (deviation > Tolerance)
                {
                    misses.Add(new(layoutPage.Number, word.Text, drawnText, left, right, baselineDeviation));
                }
            }
        }

        return new(words, skipped, maxDeviation, misses);
    }

    // What the PDF draws for the word: the hyphen Word added at an automatic break is drawn but left out of
    // the text, and a soft hyphen is in neither.
    static string Expected(LayoutWord word) =>
        word.HyphenatedBreak ? word.Text + "-" : word.Text;

    // A glyph the PDF gives no Unicode for (Krilla writes none for some symbol and dash glyphs) comes out
    // of PdfPig as U+0000: it still counts as a drawn letter, of any character.
    static bool SameText(string drawn, string expected) =>
        drawn.Length == expected.Length &&
        drawn.Zip(expected).All(_ => _.First == '\0' || _.First == _.Second);

    static string Text(List<Letter> letters)
    {
        var builder = new StringBuilder();
        foreach (var letter in letters)
        {
            builder.Append(letter.Value);
        }

        return builder.ToString().Replace("­", "");
    }
}
