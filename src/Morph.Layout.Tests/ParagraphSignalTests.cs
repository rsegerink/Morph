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
}
