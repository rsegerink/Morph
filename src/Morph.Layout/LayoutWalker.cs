using System.Numerics;
using System.Text;

namespace Morph.Layout;

/// <summary>
/// Walks a laid-out tree and places every glyph where PdfPainter draws it: the face from the painter's
/// own context, one glyph per character at the face's advance plus tracking, kerned by the same shifts
/// (PdfPainter.Glyphs), stretched by w:w about the run start, inside the transforms of the groups that
/// hold the line. Glyphs then join into words, split at spaces, at gaps no character fills (a tab), and
/// where the baseline shifts.
/// </summary>
sealed class LayoutWalker(PdfRenderContext context, ParsedDocument document, Dictionary<int, ParagraphStyles.SourceStyle> paragraphStyles)
{
    // Two glyphs further apart than this without a character between them are a tab stop, not one word.
    const double tabGapPoints = 1;

    const char softHyphen = '\u00AD';

    readonly Dictionary<ParagraphElement, int> paragraphIndex = new(ReferenceEqualityComparer.Instance);
    readonly List<LayoutParagraph> paragraphs = [];

    // Each automatically hyphenated paragraph's text as the measurer breaks it (caps applied, soft hyphens
    // gone), by paragraph index: what MarkHyphenatedBreaks reads a line-end hyphen against.
    readonly Dictionary<int, string> hyphenationOf = [];
    readonly Dictionary<TableElement, int> tableIndex = new(ReferenceEqualityComparer.Instance);
    readonly List<LayoutTable> tables = [];

    // Each table's own cell paragraphs (not those of tables nested in its cells) to the cell holding them.
    readonly Dictionary<ParagraphElement, LayoutCellRef> cellOf = new(ReferenceEqualityComparer.Instance);

    // Every parsed paragraph, cell and text box paragraphs included, to the story it belongs to. Fragmenter
    // lays some out as copies: a paragraph holding a page field once per page (SubstitutePageFields), with the
    // original's paragraph and run properties, which pageFieldOriginals finds it back through; and a paragraph
    // on a mirrored page (MirrorForPage) with the original's run list, which runsOwner finds it back through.
    readonly Dictionary<ParagraphElement, LayoutStory> storyOf = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<ParagraphProperties, List<ParagraphElement>> pageFieldOriginals = new(ReferenceEqualityComparer.Instance);
    readonly Dictionary<IReadOnlyList<Run>, ParagraphElement> runsOwner = new(ReferenceEqualityComparer.Instance);

    // Unwarped WordArt (a text box Morph reads as WordArt, like business/06's "LOGO") is drawn through a
    // paragraph Fragmenter.LayoutWordArtText builds at layout time, one run of the WordArt's text and font,
    // aligned by the WordArt's paragraph (w:jc); nothing else links it back, so it is found by those.
    readonly Dictionary<(string Text, string FontFamily, bool Bold, bool Italic, string? ColorHex, TextAlignment Alignment), LayoutStory> wordArtOf = [];
    readonly HashSet<HeaderFooterContent> bandsSeen = new(ReferenceEqualityComparer.Instance);

    // Every footnote and endnote paragraph to its note's w:id. Fragmenter places them as parsed.
    readonly Dictionary<ParagraphElement, string> noteOf = new(ReferenceEqualityComparer.Instance);

    // Every paragraph inside a text box (w:txbxContent), in any story. Fragmenter places a box's content
    // as parsed (PlaceTextBox).
    readonly HashSet<ParagraphElement> inTextBox = new(ReferenceEqualityComparer.Instance);

    // Every note reference run's properties to the note it cites. DocumentParser gives each reference mark
    // its own copy of the properties, which the measurer draws with unchanged unless it emboldens them.
    readonly Dictionary<RunProperties, (string? Footnote, string? Endnote)> noteReferenceOf = new(ReferenceEqualityComparer.Instance);

    // What the items being visited sit inside: the group transforms above them, and the table cell.
    // The inverse of the current page's stretch, which PdfPainter.Unstretch puts under a picture.
    Matrix3x2 unstretch = Matrix3x2.Identity;

    readonly record struct Scope(Matrix3x2 Transform, int? Table, LayoutCellRef? Cell, bool IsRepeatedHeader);

    public LayoutDocument Walk(LaidOutDocument laidOut, PageRange? range)
    {
        AddStory(document.Elements, LayoutStory.Body, null);
        AddBands(document.Header, document.Footer, document.FirstPageHeader, document.FirstPageFooter, document.EvenPageHeader, document.EvenPageFooter);
        foreach (var footnote in document.Footnotes)
        {
            AddStory(footnote.Elements, LayoutStory.Footnote, footnote.Id);
        }

        foreach (var endnote in document.Endnotes)
        {
            AddStory(endnote.Elements, LayoutStory.Endnote, endnote.Id);
        }

        foreach (var page in laidOut.Pages)
        {
            if (page.Settings.Bands is { } bands)
            {
                AddBands(bands.Header, bands.Footer, bands.FirstPageHeader, bands.FirstPageFooter, bands.EvenPageHeader, bands.EvenPageFooter);
            }
        }

        var pages = new List<LayoutPage>();
        var pageLines = new List<List<LayoutLine>>();
        foreach (var page in laidOut.Pages)
        {
            if (range is { } bounds &&
                (page.Number < bounds.Start || page.Number > bounds.End))
            {
                continue;
            }

            var lines = new List<LayoutLine>();
            var pictures = new List<LayoutPicture>();

            // As PdfPainter.PaintPage: Word's page stretch (PageStretch) over text, rules and shading, and
            // its inverse under pictures, so each box is where the PDF draws it.
            var (stretchX, stretchY) = PageStretch.Of(page.Settings, document.Compatibility);
            unstretch = Matrix3x2.CreateScale(1 / stretchX, 1 / stretchY);
            foreach (var item in page.Items)
            {
                Visit(item, new(Matrix3x2.CreateScale(stretchX, stretchY), null, null, false), lines, pictures);
            }

            pages.Add(new(pages.Count + 1, page.Settings.WidthPoints, page.Settings.HeightPoints, lines, pictures));
            pageLines.Add(lines);
        }

        MarkHyphenatedBreaks(pageLines);
        return new(pages, paragraphs, tables);
    }

    // Automatic hyphenation (CanonicalParagraphMeasurer.Hyphenate) ends a line with the head of a word and
    // a hyphen it adds, and starts the paragraph's next line with the rest. A line also breaks after a
    // hyphen the document has (SplitAfterDashes), so the two are told apart by the paragraph's own text:
    // the head and the rest stand together there without the hyphen only when Morph put it in. Lines are
    // matched by paragraph and line index, so a word broken over a page or column end is found too.
    // The pieces of a word without its last character: the hyphen Morph added after the head of the word,
    // so a piece for the head is always left.
    static List<LayoutStyleRun> WithoutLastCharacter(IReadOnlyList<LayoutStyleRun> styles)
    {
        var shortened = styles.ToList();
        if (shortened[^1].Length == 1)
        {
            shortened.RemoveAt(shortened.Count - 1);
        }
        else
        {
            shortened[^1] = shortened[^1] with { Length = shortened[^1].Length - 1 };
        }

        return shortened;
    }

    void MarkHyphenatedBreaks(List<List<LayoutLine>> pageLines)
    {
        var previous = new Dictionary<int, (List<LayoutLine> Lines, int Index)>();
        foreach (var lines in pageLines)
        {
            for (var index = 0; index < lines.Count; index++)
            {
                var line = lines[index];
                if (previous.TryGetValue(line.ParagraphIndex, out var before) &&
                    before.Lines[before.Index] is var head &&
                    head.LineIndex + 1 == line.LineIndex &&
                    head.Words is [.., var last] &&
                    line.Words is [var first, ..] &&
                    hyphenationOf.TryGetValue(line.ParagraphIndex, out var text) &&
                    IsInsertedHyphen(last.Text, first.Text, text))
                {
                    var words = head.Words.ToList();
                    words[^1] = last with { Text = last.Text[..^1], Styles = WithoutLastCharacter(last.Styles), HyphenatedBreak = true };
                    before.Lines[before.Index] = head with { Words = words };
                }

                previous[line.ParagraphIndex] = (lines, index);
            }
        }
    }

    static bool IsInsertedHyphen(string head, string tail, string paragraphText) =>
        head.Length >= 2 &&
        head[^1] == '-' &&
        char.IsLetter(head[^2]) &&
        tail.Length > 0 &&
        char.IsLetter(tail[0]) &&
        paragraphText.Contains(head[..^1] + tail, StringComparison.Ordinal) &&
        !paragraphText.Contains(head + tail, StringComparison.Ordinal);

    void AddBands(params HeaderFooterContent?[] bands)
    {
        for (var index = 0; index < bands.Length; index++)
        {
            if (bands[index] is { } band &&
                bandsSeen.Add(band))
            {
                // header, footer, first-page header, first-page footer, ...
                AddStory(band.Elements, index % 2 == 0 ? LayoutStory.Header : LayoutStory.Footer, null);
            }
        }
    }

    void AddStory(IReadOnlyList<DocumentElement> elements, LayoutStory story, string? noteId, bool textBox = false)
    {
        foreach (var element in elements)
        {
            switch (element)
            {
                case ParagraphElement paragraph:
                    AddParagraph(paragraph, story, noteId, textBox);
                    break;
                // A content control is laid out through its one synthetic paragraph.
                case ContentControlElement {CellParagraph: { } paragraph}:
                    AddParagraph(paragraph, story, noteId, textBox);
                    break;
                case TableElement table:
                    foreach (var cell in table.Rows.SelectMany(_ => _.Cells))
                    {
                        AddStory(cell.Content, story, noteId, textBox);
                        AddStory(cell.Floats, story, noteId, textBox);
                    }

                    break;
                case FloatingTextBoxElement box:
                    AddStory(box.Content, story, noteId, true);
                    break;
                case PositionedFrameElement frame:
                    AddStory(frame.Content, story, noteId, textBox);
                    break;
                case WordArtElement wordArt:
                    wordArtOf.TryAdd((wordArt.Text, wordArt.FontFamily, wordArt.Bold, wordArt.Italic, wordArt.FillColorHex, wordArt.TextAlignment), story);
                    break;
                case FloatingWordArtElement wordArt:
                    wordArtOf.TryAdd((wordArt.Text, wordArt.FontFamily, wordArt.Bold, wordArt.Italic, wordArt.FillColorHex, wordArt.TextAlignment), story);
                    break;
            }
        }
    }

    void AddParagraph(ParagraphElement paragraph, LayoutStory story, string? noteId, bool textBox)
    {
        storyOf.TryAdd(paragraph, story);
        if (paragraph.Runs.Count > 0)
        {
            runsOwner.TryAdd(paragraph.Runs, paragraph);
        }

        if (textBox)
        {
            inTextBox.Add(paragraph);
        }

        if (noteId != null)
        {
            noteOf.TryAdd(paragraph, noteId);
        }

        foreach (var run in paragraph.Runs)
        {
            if (run.FootnoteReferenceId != null ||
                run.EndnoteReferenceId != null)
            {
                noteReferenceOf.TryAdd(run.Properties, (run.FootnoteReferenceId, run.EndnoteReferenceId));
            }
        }

        if (paragraph.Runs.Any(_ => _.PageField != PageFieldKind.None))
        {
            if (!pageFieldOriginals.TryGetValue(paragraph.Properties, out var originals))
            {
                pageFieldOriginals[paragraph.Properties] = originals = [];
            }

            originals.Add(paragraph);
        }
    }

    // The parsed paragraph a placed line belongs to: itself, or for a copy the original it was made from.
    ParagraphElement Original(ParagraphElement paragraph)
    {
        if (storyOf.ContainsKey(paragraph))
        {
            return paragraph;
        }

        if (paragraph.Runs.Count > 0 &&
            runsOwner.TryGetValue(paragraph.Runs, out var owner))
        {
            return owner;
        }

        if (!pageFieldOriginals.TryGetValue(paragraph.Properties, out var originals))
        {
            return paragraph;
        }

        foreach (var original in originals)
        {
            if (original.Runs.Count == paragraph.Runs.Count &&
                original.Runs.Zip(paragraph.Runs).All(_ => ReferenceEquals(_.First.Properties, _.Second.Properties)))
            {
                return original;
            }
        }

        return paragraph;
    }

    // The group transforms as PdfPainter.PaintScaledGroup / PaintRotatedGroup push them, and table cells in
    // the order PdfPainter.PaintTableRow draws them (floats, then content).
    void Visit(PlacedItem item, Scope scope, List<LayoutLine> lines, List<LayoutPicture> pictures)
    {
        switch (item)
        {
            case PlacedLine line:
                if (Line(line, scope) is { } placed)
                {
                    lines.Add(placed);
                }

                foreach (var image in line.Images)
                {
                    AddPicture(image, scope, pictures, inLine: true);
                }

                break;
            case PlacedImage image:
                AddPicture(image, scope, pictures, inLine: false);
                break;
            case PlacedTableRow row:
                var table = TableIndex(row.Table, scope.Table);
                foreach (var cell in row.Cells)
                {
                    var cellScope = scope with
                    {
                        Table = table,
                        Cell = CellOf(cell),
                        IsRepeatedHeader = scope.IsRepeatedHeader || row.IsRepeatedHeader
                    };
                    foreach (var child in cell.Floats.Concat(cell.Content))
                    {
                        Visit(child, cellScope, lines, pictures);
                    }
                }

                break;
            case PlacedClipGroup clip:
                foreach (var child in clip.Items)
                {
                    Visit(child, scope, lines, pictures);
                }

                break;
            case PlacedScaledGroup scaled:
                var scale = Matrix3x2.CreateScale(scaled.Scale) * Matrix3x2.CreateTranslation(scaled.X, scaled.Y);
                foreach (var child in scaled.Items)
                {
                    Visit(child, scope with { Transform = scale * scope.Transform }, lines, pictures);
                }

                break;
            case PlacedRotatedGroup rotated:
                var rotation = Matrix3x2.CreateRotation(
                    (float) (rotated.RotationDegrees * Math.PI / 180),
                    new(rotated.X + rotated.Width / 2, rotated.Y + rotated.Height / 2));
                foreach (var child in rotated.Items)
                {
                    Visit(child, scope with { Transform = rotation * scope.Transform }, lines, pictures);
                }

                break;
        }
    }

    // A picture as PdfPainter.PaintImage draws it: turned about its centre, inside the groups around it.
    // One the painter skips (no bytes, no vector, nothing composed) is not drawn, so not a picture.
    void AddPicture(PlacedImage image, Scope scope, List<LayoutPicture> pictures, bool inLine)
    {
        if (image is { Data: not { Length: > 0 }, Vector: null, Composed: null, ShapeGroup: null } ||
            image.Width <= 0 ||
            image.Height <= 0)
        {
            return;
        }

        // An inline chart's own items are drawn on the stretched page (PdfPainter.PaintLine).
        var transform = image.Composed is not null && inLine ? scope.Transform : unstretch * scope.Transform;
        if (Math.Abs(image.RotationDegrees) > 0.01)
        {
            var turn = Matrix3x2.CreateRotation(
                (float) (image.RotationDegrees * Math.PI / 180),
                new(image.X + image.Width / 2, image.Y + image.Height / 2));
            transform = turn * transform;
        }

        pictures.Add(new(Transform(transform, image.X, image.Y, image.X + image.Width, image.Y + image.Height)));
    }

    // A placed row leaves out the cells a vertical merge continues (the restart cell's box covers them), so
    // the n-th placed cell need not be the n-th w:tc. The cell is found through its paragraphs instead,
    // which are the parsed ones. A cell with no paragraph of its own (only a nested table) has no ref.
    LayoutCellRef? CellOf(PlacedCell cell)
    {
        foreach (var item in cell.Content)
        {
            if (item is PlacedLine line &&
                (cellOf.TryGetValue(line.Paragraph, out var found) ||
                 cellOf.TryGetValue(Original(line.Paragraph), out found)))
            {
                return found;
            }
        }

        return null;
    }

    int TableIndex(TableElement table, int? parent)
    {
        if (tableIndex.TryGetValue(table, out var index))
        {
            return index;
        }

        index = tables.Count;
        tableIndex[table] = index;
        var columnCount = 0;
        for (var rowIndex = 0; rowIndex < table.Rows.Count; rowIndex++)
        {
            var row = table.Rows[rowIndex];
            var column = row.GridBefore;
            for (var cellIndex = 0; cellIndex < row.Cells.Count; cellIndex++)
            {
                var cell = row.Cells[cellIndex];
                var reference = new LayoutCellRef(index, rowIndex, column, cell.Properties.GridSpan, RowSpan(table, rowIndex, column));
                foreach (var element in cell.Content)
                {
                    if ((element as ParagraphElement ?? (element as ContentControlElement)?.CellParagraph) is { } paragraph)
                    {
                        cellOf.TryAdd(paragraph, reference);
                    }
                }

                column += cell.Properties.GridSpan;
            }

            columnCount = Math.Max(columnCount, column + row.GridAfter);
        }

        tables.Add(new(index, parent, table.Rows.Count, columnCount));
        return index;
    }

    // The rows a w:vMerge restart at this grid column covers: itself plus each following row whose cell at
    // the same column continues it.
    static int RowSpan(TableElement table, int rowIndex, int column)
    {
        if (CellAt(table.Rows[rowIndex], column) is not { Properties.VerticalMerge: VerticalMergeType.Restart })
        {
            return 1;
        }

        var span = 1;
        while (rowIndex + span < table.Rows.Count &&
               CellAt(table.Rows[rowIndex + span], column) is { Properties.VerticalMerge: VerticalMergeType.Continue })
        {
            span++;
        }

        return span;
    }

    static TableCell? CellAt(TableRow row, int column)
    {
        var start = row.GridBefore;
        foreach (var cell in row.Cells)
        {
            if (start == column)
            {
                return cell;
            }

            start += cell.Properties.GridSpan;
        }

        return null;
    }

    // Right is where the glyph's advance ends; PenRight adds the tracking, where the next glyph of the
    // same word starts.
    readonly record struct PlacedGlyph(char Character, double Left, double Right, double PenRight, double Top, double Bottom, double Baseline, PdfFace Face, RunProperties Properties, double SizePoints, bool IsListLabel);

    LayoutLine? Line(PlacedLine line, Scope scope)
    {
        var transform = scope.Transform;
        var glyphs = new List<PlacedGlyph>();
        var markerRun = line.LineIndex == 0 && line.Paragraph.Properties.Numbering is { Text.Length: > 0 } ? 0 : -1;
        for (var runIndex = 0; runIndex < line.Runs.Count; runIndex++)
        {
            var run = line.Runs[runIndex];
            // An InkOnly run is a copy drawn for a text effect (TextRelief): its text is not the line's.
            if (run.Leader != TabLeader.None ||
                run.InkOnly ||
                string.IsNullOrEmpty(run.Text))
            {
                continue;
            }

            AddGlyphs(glyphs, run, line.Baseline - run.BaselineShift, runIndex == markerRun);
        }

        var words = Words(glyphs, transform);
        if (words.Count == 0)
        {
            return null;
        }

        return new(LineBox(line, words, transform),
            Transform(transform, line.X, line.Baseline, line.X, line.Baseline).Y,
            ParagraphIndex(line.Paragraph, scope.Cell),
            line.LineIndex,
            words,
            scope.IsRepeatedHeader,
            line.EndsInBreak);
    }

    // PdfPainter.DrawTracked: a run drawn at Word's pen (PlacedRun.GlyphX) puts each character where the
    // layout says, and a character's pen runs to where the next cluster starts, the run's last to the run's
    // width (PdfPainter.Placed). Any other run starts the pen at the run's X; each glyph sits at the pen plus
    // its kern shift and moves the pen by its advance plus the tracking (PdfPainter.Glyphs).
    void AddGlyphs(List<PlacedGlyph> glyphs, PlacedRun run, double baseline, bool isListLabel)
    {
        var properties = run.Properties;
        var face = context.GetFace(properties);
        var metrics = face.Metrics;
        var sizePoints = VerticalRunPosition.RenderSizePoints(properties);
        var text = run.Text;
        var positions = PlacedRun.Positions(run.GlyphX, text);
        var kernShifts = positions == null && CanonicalParagraphMeasurer.KerningEnabled(properties)
            ? CanonicalTextMeasurer.KernShiftsPoints(metrics, text, sizePoints, context.FontWidthScale)
            : null;
        var glyphSize = positions == null || sizePoints <= 0 ? sizePoints : CanonicalTextMeasurer.DrawnEmPoints(sizePoints);
        var characterScale = properties.CharacterScalePercent / 100;
        var top = baseline - (double) metrics.Ascender / metrics.UnitsPerEm * sizePoints;
        var bottom = baseline - (double) metrics.Descender / metrics.UnitsPerEm * sizePoints;
        var pen = 0d;
        var i = 0;
        while (i < text.Length)
        {
            var length = char.IsHighSurrogate(text[i]) &&
                         i + 1 < text.Length ? 2 : 1;
            var codepoint = char.ConvertToUtf32(text, i);
            var advance = (double) metrics.AdvanceUnits(codepoint) / metrics.UnitsPerEm * glyphSize;
            double left, penRight;
            if (positions != null)
            {
                left = positions[i];
                penRight = i + length < text.Length ? positions[i + length] : run.Width;
            }
            else
            {
                left = pen + (kernShifts?[i] ?? 0);
                penRight = left + advance + properties.CharacterSpacingPoints;
            }

            for (var unit = 0; unit < length; unit++)
            {
                glyphs.Add(new(
                    text[i + unit],
                    run.X + left * characterScale,
                    run.X + (left + advance) * characterScale,
                    run.X + penRight * characterScale,
                    top,
                    bottom,
                    baseline,
                    face,
                    properties,
                    sizePoints,
                    isListLabel));
            }

            pen += advance + properties.CharacterSpacingPoints;
            i += length;
        }
    }

    List<LayoutWord> Words(List<PlacedGlyph> glyphs, Matrix3x2 transform)
    {
        var words = new List<LayoutWord>();
        var start = -1;
        for (var index = 0; index <= glyphs.Count; index++)
        {
            var ends = index == glyphs.Count ||
                       char.IsWhiteSpace(glyphs[index].Character) ||
                       (start >= 0 &&
                        (glyphs[index].IsListLabel != glyphs[index - 1].IsListLabel ||
                         // a superscript note reference or subscript is a word of its own
                         glyphs[index].Baseline != glyphs[index - 1].Baseline ||
                         glyphs[index].Left - glyphs[index - 1].PenRight > tabGapPoints));
            if (ends && start >= 0)
            {
                if (Word(glyphs, start, index, transform) is { } word)
                {
                    words.Add(word);
                }

                start = -1;
            }

            if (index < glyphs.Count &&
                start < 0 &&
                !char.IsWhiteSpace(glyphs[index].Character))
            {
                start = index;
            }
        }

        return words;
    }

    // A soft hyphen (U+00AD) only marks where Word may break the word, so it is left out of the text, or
    // "Wien\u00ADdels" would not match "Wiendels" downstream; the box still covers whatever Morph drew for it.
    // A word of nothing but soft hyphens is no word.
    LayoutWord? Word(List<PlacedGlyph> glyphs, int start, int end, Matrix3x2 transform)
    {
        var text = new StringBuilder(end - start);
        var styles = new List<LayoutStyleRun>(1);
        double left = double.MaxValue, right = double.MinValue, top = double.MaxValue, bottom = double.MinValue;
        (string? Footnote, string? Endnote) reference = default;
        for (var index = start; index < end; index++)
        {
            var glyph = glyphs[index];
            if (reference == default)
            {
                reference = noteReferenceOf.GetValueOrDefault(glyph.Properties);
            }

            if (glyph.Character != softHyphen)
            {
                AddStyled(styles, text.Length, glyph.Properties);
                text.Append(glyph.Character);
            }

            left = Math.Min(left, glyph.Left);
            right = Math.Max(right, glyph.Right);
            top = Math.Min(top, glyph.Top);
            bottom = Math.Max(bottom, glyph.Bottom);
        }

        if (text.Length == 0)
        {
            return null;
        }

        var first = glyphs[start];
        return new(
            text.ToString(),
            Transform(transform, left, top, right, bottom),
            Transform(transform, left, first.Baseline, left, first.Baseline).Y,
            first.Face.Family ?? first.Properties.FontFamily,
            first.SizePoints,
            styles[0].Bold,
            styles[0].Italic,
            styles,
            first.IsListLabel,
            Rotation(transform),
            reference.Footnote,
            reference.Endnote);
    }

    // One more character, at offset `at` of the word's text, in the formatting of `properties`: it lengthens
    // the last piece when that has the same formatting, and starts a new piece otherwise.
    static void AddStyled(List<LayoutStyleRun> styles, int at, RunProperties properties)
    {
        var piece = new LayoutStyleRun(
            at,
            1,
            properties.Bold,
            properties.Italic,
            properties.Underline,
            properties.Strikethrough || properties.DoubleStrikethrough,
            properties.VerticalAlignment switch
            {
                VerticalRunAlignment.Superscript => LayoutVerticalPosition.Superscript,
                VerticalRunAlignment.Subscript => LayoutVerticalPosition.Subscript,
                _ => LayoutVerticalPosition.Baseline
            },
            properties.Revision switch
            {
                TrackedRevision.Inserted => LayoutRevision.Inserted,
                TrackedRevision.Deleted => LayoutRevision.Deleted,
                _ => LayoutRevision.None
            });
        if (styles.Count > 0 &&
            styles[^1] is var last &&
            last with { Start = at, Length = 1 } == piece)
        {
            styles[^1] = last with { Length = last.Length + 1 };
            return;
        }

        styles.Add(piece);
    }

    // The baseline's direction after the transform, in degrees clockwise (Y runs down the page).
    static double Rotation(Matrix3x2 transform)
    {
        if (transform.IsIdentity)
        {
            return 0;
        }

        var degrees = Math.Round(Math.Atan2(transform.M12, transform.M11) * 180 / Math.PI, 4);
        return degrees == 0 ? 0 : degrees;
    }

    // PlacedLine.Width is the natural width of the content: the gap a tab spans is not in it, so on
    // "logo <right tab> text" the box ends where the text would sit without the tab. Grow it over the
    // words and inline images, which are placed where they are drawn.
    BoundingBox LineBox(PlacedLine line, IReadOnlyList<LayoutWord> words, Matrix3x2 transform)
    {
        var box = Transform(transform, line.X, line.Y, line.X + line.Width, line.Y + line.Height);
        double left = box.X, top = box.Y, right = box.Right, bottom = box.Bottom;
        foreach (var word in words)
        {
            left = Math.Min(left, word.Box.X);
            top = Math.Min(top, word.Box.Y);
            right = Math.Max(right, word.Box.Right);
            bottom = Math.Max(bottom, word.Box.Bottom);
        }

        foreach (var image in line.Images)
        {
            var imageBox = Transform(image.Composed is null ? unstretch * transform : transform, image.X, image.Y, image.X + image.Width, image.Y + image.Height);
            left = Math.Min(left, imageBox.X);
            top = Math.Min(top, imageBox.Y);
            right = Math.Max(right, imageBox.Right);
            bottom = Math.Max(bottom, imageBox.Bottom);
        }

        return new(left, top, right - left, bottom - top);
    }

    // The axis-aligned box around a rectangle's four corners after the transform.
    static BoundingBox Transform(Matrix3x2 transform, double left, double top, double right, double bottom)
    {
        if (transform.IsIdentity)
        {
            return new(left, top, right - left, bottom - top);
        }

        Span<Vector2> corners =
        [
            Vector2.Transform(new((float) left, (float) top), transform),
            Vector2.Transform(new((float) right, (float) top), transform),
            Vector2.Transform(new((float) left, (float) bottom), transform),
            Vector2.Transform(new((float) right, (float) bottom), transform)
        ];
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (var corner in corners)
        {
            minX = Math.Min(minX, corner.X);
            minY = Math.Min(minY, corner.Y);
            maxX = Math.Max(maxX, corner.X);
            maxY = Math.Max(maxY, corner.Y);
        }

        return new(minX, minY, maxX - minX, maxY - minY);
    }

    int ParagraphIndex(ParagraphElement paragraph, LayoutCellRef? cell)
    {
        paragraph = Original(paragraph);
        if (!paragraphIndex.TryGetValue(paragraph, out var index))
        {
            index = paragraphs.Count;
            paragraphIndex[paragraph] = index;
            var properties = paragraph.Properties;
            if (properties.AutoHyphenation != null)
            {
                hyphenationOf[index] = string.Concat(paragraph.Runs.Select(_ => _.Properties.AllCaps ? _.Text.ToUpperInvariant() : _.Text))
                    .Replace(softHyphen.ToString(), string.Empty);
            }

            var (story, textBox) = storyOf.TryGetValue(paragraph, out var parsed)
                ? (parsed, inTextBox.Contains(paragraph))
                : WordArtStory(paragraph) is { } wordArt
                    ? (wordArt, true)
                    : (LayoutStory.Body, false);
            var sourceStyle = paragraph.Source is { } source ? paragraphStyles.GetValueOrDefault(source) : default;
            paragraphs.Add(new(
                index,
                properties.StyleId ?? properties.ResolvedStyleId,
                properties.Numbering is { Text.Length: > 0 } numbering ? numbering.Text : null,
                properties.Numbering?.Level,
                paragraph.Source,
                cellOf.GetValueOrDefault(paragraph) ?? cell,
                story,
                noteOf.GetValueOrDefault(paragraph),
                textBox,
                sourceStyle.OutlineLevel,
                properties.KeepNext,
                properties.Borders?.Top.IsVisible ?? false,
                properties.Borders?.Bottom.IsVisible ?? false,
                properties.Alignment switch
                {
                    TextAlignment.Center => LayoutAlignment.Center,
                    TextAlignment.Right => LayoutAlignment.Right,
                    TextAlignment.Justify => LayoutAlignment.Justify,
                    _ => LayoutAlignment.Left
                },
                properties.Numbering is { Text.Length: > 0 } numbered
                    ? numbered.Format switch
                    {
                        ListNumberFormat.Bullet => LayoutListFormat.Bullet,
                        ListNumberFormat.UpperRoman => LayoutListFormat.UpperRoman,
                        ListNumberFormat.LowerRoman => LayoutListFormat.LowerRoman,
                        ListNumberFormat.UpperLetter => LayoutListFormat.UpperLetter,
                        ListNumberFormat.LowerLetter => LayoutListFormat.LowerLetter,
                        _ => LayoutListFormat.Decimal
                    }
                    : null,
                sourceStyle.StyleName));
        }

        return index;
    }

    LayoutStory? WordArtStory(ParagraphElement paragraph) =>
        paragraph is {Runs: [{Properties: var run} single]} &&
        wordArtOf.TryGetValue((single.Text, run.FontFamily, run.Bold, run.Italic, run.ColorHex, paragraph.Properties.Alignment), out var story)
            ? story
            : null;
}
