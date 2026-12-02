using Morph.Layout;

// LayoutParagraph's signals that the geometry does not show: keep-with-next, a border above or below, the
// alignment and how its list label counts, set on the paragraph or through its style.
public class ParagraphSignalTests
{
    const string styles =
        """
        <w:style w:type="paragraph" w:styleId="Kop"><w:name w:val="Kop"/>
        <w:pPr><w:keepNext/><w:pBdr><w:bottom w:val="single" w:sz="4" w:space="1" w:color="auto"/></w:pBdr></w:pPr></w:style>
        """;

    const string numbering =
        """
        <w:abstractNum w:abstractNumId="0"><w:lvl w:ilvl="0"><w:start w:val="1"/><w:numFmt w:val="bullet"/><w:lvlText w:val="•"/></w:lvl></w:abstractNum>
        <w:abstractNum w:abstractNumId="1"><w:lvl w:ilvl="0"><w:start w:val="1"/><w:numFmt w:val="upperRoman"/><w:lvlText w:val="%1."/></w:lvl></w:abstractNum>
        <w:num w:numId="1"><w:abstractNumId w:val="0"/></w:num>
        <w:num w:numId="2"><w:abstractNumId w:val="1"/></w:num>
        """;

    static IReadOnlyList<LayoutParagraph> Paragraphs() =>
        TestDocx.Layout(
            """
            <w:p><w:pPr><w:pStyle w:val="Kop"/></w:pPr><w:r><w:t>Kop</w:t></w:r></w:p>
            <w:p><w:pPr><w:pBdr><w:top w:val="single" w:sz="4" w:space="1" w:color="auto"/></w:pBdr><w:jc w:val="center"/></w:pPr><w:r><w:t>Midden</w:t></w:r></w:p>
            <w:p><w:pPr><w:jc w:val="both"/><w:numPr><w:ilvl w:val="0"/><w:numId w:val="1"/></w:numPr></w:pPr><w:r><w:t>Bolletje</w:t></w:r></w:p>
            <w:p><w:pPr><w:numPr><w:ilvl w:val="0"/><w:numId w:val="2"/></w:numPr></w:pPr><w:r><w:t>Romeins</w:t></w:r></w:p>
            """,
            styles: styles,
            numbering: numbering).Paragraphs;

    [Test]
    public async Task KeepNextAndBordersComeThroughTheStyle()
    {
        var paragraphs = Paragraphs();

        await Assert.That(paragraphs.Select(_ => (_.KeepNext, _.BorderAbove, _.BorderBelow))).IsEquivalentTo(
            [(true, false, true), (false, true, false), (false, false, false), (false, false, false)]);
    }

    [Test]
    public async Task AlignmentIsTheParagraphs()
    {
        var paragraphs = Paragraphs();

        await Assert.That(paragraphs.Select(_ => _.Alignment)).IsEquivalentTo(
            [LayoutAlignment.Left, LayoutAlignment.Center, LayoutAlignment.Justify, LayoutAlignment.Left]);
    }

    [Test]
    public async Task ListFormatSaysHowTheLabelCounts()
    {
        var paragraphs = Paragraphs();

        await Assert.That(paragraphs.Select(_ => (_.ListLabel, _.ListFormat))).IsEquivalentTo(
            new (string?, LayoutListFormat?)[] { (null, null), (null, null), ("•", LayoutListFormat.Bullet), ("I.", LayoutListFormat.UpperRoman) });
    }

    // A list whose abstractNum only names a numbering style (w:numStyleLink) numbers with the levels of
    // the abstractNum that style points at, as Word and LibreOffice do.
    [Test]
    public async Task NumStyleLinkTakesTheLinkedLevels()
    {
        var paragraphs = TestDocx.Layout(
            """
            <w:p><w:pPr><w:numPr><w:ilvl w:val="0"/><w:numId w:val="2"/></w:numPr></w:pPr><w:r><w:t>Een</w:t></w:r></w:p>
            <w:p><w:pPr><w:numPr><w:ilvl w:val="0"/><w:numId w:val="2"/></w:numPr></w:pPr><w:r><w:t>Twee</w:t></w:r></w:p>
            """,
            styles: """<w:style w:type="numbering" w:customStyle="1" w:styleId="Lijststijl"><w:name w:val="Lijststijl"/><w:pPr><w:numPr><w:numId w:val="1"/></w:numPr></w:pPr></w:style>""",
            numbering:
            """
            <w:abstractNum w:abstractNumId="0"><w:styleLink w:val="Lijststijl"/><w:lvl w:ilvl="0"><w:start w:val="1"/><w:numFmt w:val="upperLetter"/><w:lvlText w:val="%1."/><w:pPr><w:ind w:left="567" w:hanging="567"/></w:pPr></w:lvl></w:abstractNum>
            <w:abstractNum w:abstractNumId="1"><w:numStyleLink w:val="Lijststijl"/></w:abstractNum>
            <w:num w:numId="1"><w:abstractNumId w:val="0"/></w:num>
            <w:num w:numId="2"><w:abstractNumId w:val="1"/></w:num>
            """).Paragraphs;

        await Assert.That(paragraphs.Select(_ => (_.ListLabel, _.ListFormat))).IsEquivalentTo(
            new (string?, LayoutListFormat?)[] { ("A.", LayoutListFormat.UpperLetter), ("B.", LayoutListFormat.UpperLetter) });
    }

    // StyleName is the paragraph style's w:name: English for Word's built-in styles whatever the styleId
    // ("Kop1" is "heading 1"), the template's own name for its own styles, the default style's without a pStyle.
    [Test]
    public async Task StyleNameIsTheStylesWName()
    {
        var paragraphs = TestDocx.Layout(
            """
            <w:p><w:pPr><w:pStyle w:val="Kop1"/></w:pPr><w:r><w:t>Kop</w:t></w:r></w:p>
            <w:p><w:pPr><w:pStyle w:val="Artikeltekst"/></w:pPr><w:r><w:t>Tekst</w:t></w:r></w:p>
            <w:p><w:r><w:t>Gewoon</w:t></w:r></w:p>
            """,
            styles:
            """
            <w:style w:type="paragraph" w:default="1" w:styleId="Standaard"><w:name w:val="Normal"/></w:style>
            <w:style w:type="paragraph" w:styleId="Kop1"><w:name w:val="heading 1"/><w:basedOn w:val="Standaard"/><w:pPr><w:outlineLvl w:val="0"/></w:pPr></w:style>
            <w:style w:type="paragraph" w:customStyle="1" w:styleId="Artikeltekst"><w:name w:val="Artikel tekst"/><w:pPr><w:outlineLvl w:val="0"/></w:pPr></w:style>
            """).Paragraphs;

        await Assert.That(paragraphs.Select(_ => (_.StyleId ?? "", _.StyleName ?? "", _.OutlineLevel ?? -1))).IsEquivalentTo(
            [("Kop1", "heading 1", 0), ("Artikeltekst", "Artikel tekst", 0), ("Standaard", "Normal", -1)]);
    }
}
