namespace Morph.Layout;

/// <summary>
/// A box in PDF points, measured from the page's top-left corner, Y downward — the coordinate space
/// Morph lays out in.
/// </summary>
public readonly record struct BoundingBox(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
}

/// <summary>A converted document: the PDF and where every word in it was drawn.</summary>
public sealed record DocxLayoutResult(byte[] Pdf, LayoutDocument Layout);

/// <summary>
/// The pages as laid out, plus the paragraphs their lines belong to and the tables those sit in. A
/// paragraph split over a page break appears once in <see cref="Paragraphs"/>, with lines on both pages.
/// </summary>
public sealed record LayoutDocument(IReadOnlyList<LayoutPage> Pages, IReadOnlyList<LayoutParagraph> Paragraphs, IReadOnlyList<LayoutTable> Tables);

/// <summary>
/// A <c>w:tbl</c>. <see cref="ParentTable"/> is the table whose cell holds this one, null at the top
/// level. <see cref="ColumnCount"/> counts grid columns.
/// </summary>
public sealed record LayoutTable(int Index, int? ParentTable, int RowCount, int ColumnCount);

/// <summary>
/// Where a paragraph sits in a table, in grid terms: <see cref="Column"/> is the first grid column the
/// cell covers, <see cref="ColumnSpan"/> its <c>w:gridSpan</c>, <see cref="RowSpan"/> the rows a
/// <c>w:vMerge</c> restart covers.
/// </summary>
public sealed record LayoutCellRef(int Table, int Row, int Column, int ColumnSpan, int RowSpan);

/// <summary>
/// One page. <see cref="Pictures"/> are the pictures drawn on it, in drawing order.
/// </summary>
public sealed record LayoutPage(int Number, double Width, double Height, IReadOnlyList<LayoutLine> Lines, IReadOnlyList<LayoutPicture> Pictures);

/// <summary>
/// A drawn picture: an image (raster, SVG or EMF), inline or floating, a chart, or an inline OLE preview
/// or drawing group. <see cref="Box"/> holds it as drawn, after its own rotation and the groups around it.
/// The preview of a floating OLE object (<c>w:object</c>) is not one: Morph draws its metafile as the
/// shapes and text it composes into, which carry no trace of the picture they came from.
/// </summary>
public sealed record LayoutPicture(BoundingBox Box);

/// <summary>
/// One drawn line. <see cref="ParagraphIndex"/> indexes <see cref="LayoutDocument.Paragraphs"/>;
/// <see cref="LineIndex"/> is the line's position within its paragraph. <see cref="IsRepeatedHeader"/>
/// marks a table header row Morph drew again at the top of a later page; its paragraph is the original's.
/// <see cref="EndsInBreak"/> is true when an explicit line break (<c>w:br</c>) ended the line, rather
/// than wrapping or the paragraph's end. A line that holds only the break draws no words and is not
/// reported, so the line before it carries the flag.
/// </summary>
public sealed record LayoutLine(BoundingBox Box, double Baseline, int ParagraphIndex, int LineIndex, IReadOnlyList<LayoutWord> Words, bool IsRepeatedHeader = false, bool EndsInBreak = false);

/// <summary>Which part of the document a paragraph comes from.</summary>
public enum LayoutStory
{
    Body,
    Header,
    Footer,
    Footnote,
    Endnote
}

/// <summary>
/// A paragraph's structure as the DOCX states it. <see cref="ListLabel"/> is the marker text Morph
/// drew ("1.", "a)", "•"); <see cref="Source"/> is the ordinal of the <c>w:p</c> across the document's
/// parts (main document first, then headers, footers, footnotes and endnotes); <see cref="Cell"/> is set for a paragraph in a
/// table cell. A header or footer paragraph appears once, with lines on every page that shows it.
/// <see cref="NoteId"/> is the <c>w:id</c> of the footnote or endnote a note paragraph belongs to.
/// <see cref="InTextBox"/> marks a paragraph inside a text box (<c>w:txbxContent</c>); its
/// <see cref="Story"/> is still the part the box is anchored in.
/// <see cref="OutlineLevel"/> is the <c>w:outlineLvl</c> the paragraph has, directly or through its style:
/// 0 for a top-level heading, null for body text.
/// <see cref="KeepNext"/>, <see cref="BorderAbove"/>, <see cref="BorderBelow"/> and <see cref="Alignment"/> are
/// the paragraph's <c>w:keepNext</c>, visible top and bottom <c>w:pBdr</c> edges and <c>w:jc</c>, directly or
/// through its style. <see cref="ListFormat"/> is the number format of <see cref="ListLabel"/>, null when
/// there is none. <see cref="StyleName"/> is the <c>w:name</c> of the paragraph style (the default paragraph
/// style when it names none): Word writes a built-in style's name in English ("heading 1", "Title") in every
/// UI language, where <see cref="StyleId"/> is localized ("Kop1").
/// </summary>
public sealed record LayoutParagraph(
    int Index,
    string? StyleId,
    string? ListLabel,
    int? ListLevel,
    int? Source,
    LayoutCellRef? Cell = null,
    LayoutStory Story = LayoutStory.Body,
    string? NoteId = null,
    bool InTextBox = false,
    int? OutlineLevel = null,
    bool KeepNext = false,
    bool BorderAbove = false,
    bool BorderBelow = false,
    LayoutAlignment Alignment = LayoutAlignment.Left,
    LayoutListFormat? ListFormat = null,
    string? StyleName = null);

/// <summary>A paragraph's horizontal alignment (<c>w:jc</c>).</summary>
public enum LayoutAlignment
{
    Left,
    Center,
    Right,
    Justify
}

/// <summary>How a list label counts (<c>w:numFmt</c>): a bullet, or one of the numberings Word draws.</summary>
public enum LayoutListFormat
{
    Bullet,
    Decimal,
    UpperRoman,
    LowerRoman,
    UpperLetter,
    LowerLetter
}

/// <summary>
/// A run of non-space characters as drawn, possibly spanning several runs. <see cref="Box"/> runs
/// from the font's ascender to its descender about the baseline the glyphs sit on.
/// <see cref="FontFamily"/> is the face actually drawn with, which differs from the requested family
/// when the host lacks it. <see cref="Rotation"/> is the clockwise angle of the baseline in degrees (90
/// for <c>btLr</c> cell text read bottom to top is -90); for a rotated word <see cref="Box"/> is the
/// axis-aligned box around it and <see cref="Baseline"/> the Y of its first glyph's baseline origin.
/// <see cref="FootnoteReferenceId"/> / <see cref="EndnoteReferenceId"/> are set on a note reference mark: the
/// <c>w:id</c> of the note it cites, matching <see cref="LayoutParagraph.NoteId"/> of that note's paragraphs.
/// <see cref="HyphenatedBreak"/> marks the head of a word Word broke over a line end by automatic
/// hyphenation (<c>w:autoHyphenation</c>): the hyphen it drew is not in the document, so it is left out of
/// <see cref="Text"/> (<see cref="Box"/> still covers it), and the word goes on, without a space, as the
/// first word of the paragraph's next line. A hyphen the document has, where the line breaks after it, stays.
/// <see cref="Styles"/> splits <see cref="Text"/> where the formatting of the runs it spans changes: the pieces
/// follow each other without gap or overlap and cover the whole text. <see cref="Bold"/> and
/// <see cref="Italic"/> are those of the first piece.
/// </summary>
public sealed record LayoutWord(
    string Text,
    BoundingBox Box,
    double Baseline,
    string FontFamily,
    double FontSizePoints,
    bool Bold,
    bool Italic,
    IReadOnlyList<LayoutStyleRun> Styles,
    bool IsListLabel,
    double Rotation = 0,
    string? FootnoteReferenceId = null,
    string? EndnoteReferenceId = null,
    bool HyphenatedBreak = false);

/// <summary>Where a run sits about the baseline (<c>w:vertAlign</c>).</summary>
public enum LayoutVerticalPosition
{
    Baseline,
    Superscript,
    Subscript
}

/// <summary>
/// A piece of a <see cref="LayoutWord"/> in one formatting: <see cref="Length"/> characters of its
/// <see cref="LayoutWord.Text"/> from <see cref="Start"/>. <see cref="Underline"/> is any <c>w:u</c> but
/// <c>none</c>; <see cref="Strikethrough"/> is <c>w:strike</c> or <c>w:dstrike</c>. Both describe what is
/// drawn: a tracked insertion is drawn underlined and a tracked deletion struck through, as Word prints them,
/// so <see cref="Revision"/> tells such markup apart from the text's own formatting.
/// </summary>
public sealed record LayoutStyleRun(int Start, int Length, bool Bold, bool Italic, bool Underline, bool Strikethrough, LayoutVerticalPosition VerticalPosition, LayoutRevision Revision = LayoutRevision.None);

/// <summary>
/// The tracked change (Track Changes) a piece of text is part of: <see cref="Inserted"/> for <c>w:ins</c>
/// and the destination of a move (<c>w:moveTo</c>), <see cref="Deleted"/> for <c>w:del</c> and the source of
/// a move (<c>w:moveFrom</c>). Deleted text is still laid out and drawn, struck through, as Word prints it.
/// A change of formatting alone (<c>w:rPrChange</c>) is <see cref="None"/>.
/// </summary>
public enum LayoutRevision
{
    None,
    Inserted,
    Deleted
}
