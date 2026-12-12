using Morph.Layout;

// Legacy VML text boxes (a w:pict with a v:textbox, as Word 2007 and Word 97-2003 compatibility mode write
// them): their text is laid out, in a text box, where the shape's style puts it.
public class VmlTextBoxTests
{
    const string namespaces = """xmlns:v="urn:schemas-microsoft-com:vml" xmlns:o="urn:schemas-microsoft-com:office:office" xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006" xmlns:wps="http://schemas.microsoft.com/office/word/2010/wordprocessingShape" xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" """;

    static string Box(string style, string text, string textBoxAttributes = "") =>
        $"""<v:shape {namespaces}id="tb" type="#_x0000_t202" style="{style}"><v:textbox{textBoxAttributes}><w:txbxContent><w:p><w:r><w:t>{text}</w:t></w:r></w:p></w:txbxContent></v:textbox></v:shape>""";

    static List<(LayoutWord Word, LayoutParagraph Paragraph)> Words(LayoutDocument layout) =>
        layout.Pages.SelectMany(_ => _.Lines).SelectMany(line => line.Words.Select(word => (word, layout.Paragraphs[line.ParagraphIndex]))).ToList();

    // An absolutely positioned box: 50pt right of the column's left edge (72pt) and 200pt below its
    // paragraph's top, plus the default 7.2pt inset at the left.
    [Test]
    public async Task FloatingBoxTextIsLaidOutWhereTheShapeSays()
    {
        var layout = TestDocx.Layout(
            $"""
            <w:p><w:r><w:t>Voor</w:t></w:r><w:r><w:pict>{Box("position:absolute;margin-left:50pt;margin-top:200pt;width:200pt;height:60pt;z-index:1", "Vakinhoud")}</w:pict></w:r></w:p>
            """);

        var words = Words(layout);
        await Assert.That(words.Select(_ => _.Word.Text)).IsEquivalentTo(["Voor", "Vakinhoud"]);
        var (word, paragraph) = words.Single(_ => _.Word.Text == "Vakinhoud");
        await Assert.That(paragraph.InTextBox).IsTrue();
        await Assert.That(word.Box.X).IsEqualTo(72 + 50 + 7.2).Within(0.5);
        await Assert.That(word.Box.Y).IsGreaterThan(72 + 200);
    }

    // In two columns a box with no mso-position-horizontal-relative is placed from the left edge of the
    // column its anchor paragraph is in, as Word does, not from the page margin. Column 2 starts at
    // 72 + (451.3 - 36) / 2 + 36 = 315.65.
    [Test]
    public async Task FloatingBoxInTheSecondColumnIsPlacedFromThatColumn()
    {
        var layout = TestDocx.Layout(
            $"""
            <w:p><w:r><w:t>Links</w:t></w:r></w:p>
            <w:p><w:r><w:br w:type="column"/></w:r><w:r><w:t>Rechts</w:t></w:r><w:r><w:pict>{Box("position:absolute;margin-left:50pt;margin-top:100pt;width:100pt;height:40pt;z-index:1", "Vakinhoud")}</w:pict></w:r></w:p>
            <w:p><w:pPr><w:sectPr><w:type w:val="continuous"/><w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="1440" w:right="1440" w:bottom="1440" w:left="1440" w:header="708" w:footer="708" w:gutter="0"/><w:cols w:num="2" w:space="720"/></w:sectPr></w:pPr></w:p>
            """);

        var words = Words(layout).Select(_ => _.Word).ToList();
        var right = words.Single(_ => _.Text == "Rechts");
        await Assert.That(right.Box.X).IsEqualTo(315.65).Within(0.5);
        await Assert.That(words.Single(_ => _.Text == "Vakinhoud").Box.X).IsEqualTo(315.65 + 50 + 7.2).Within(0.5);
    }

    // Without position:absolute the box stands in the flow, below the text ahead of it.
    [Test]
    public async Task InlineBoxStandsInTheFlow()
    {
        var layout = TestDocx.Layout(
            $"""
            <w:p><w:r><w:t>Boven</w:t></w:r></w:p>
            <w:p><w:r><w:pict>{Box("width:200pt;height:40pt", "Inline", " inset=\"0,0,0,0\"")}</w:pict></w:r></w:p>
            <w:p><w:r><w:t>Onder</w:t></w:r></w:p>
            """);

        var words = Words(layout).Select(_ => _.Word).ToList();
        await Assert.That(words.Select(_ => _.Text)).IsEquivalentTo(["Boven", "Inline", "Onder"]);
        var (above, box, below) = (words.Single(_ => _.Text == "Boven"), words.Single(_ => _.Text == "Inline"), words.Single(_ => _.Text == "Onder"));
        await Assert.That(box.Box.Y).IsGreaterThan(above.Box.Bottom);
        await Assert.That(below.Box.Y).IsGreaterThan(box.Box.Y + 40);
        await Assert.That(box.Box.X).IsEqualTo(72).Within(0.5);
    }

    // A 2010+ document writes the box twice: DrawingML in mc:Choice, VML in mc:Fallback. Only the
    // drawing is read.
    [Test]
    public async Task FallbackOfADrawingIsNotReadTwice()
    {
        var drawing = $"""
            <w:drawing><wp:inline><wp:extent cx="2540000" cy="508000"/><wp:docPr id="1" name="tb"/>
            <a:graphic><a:graphicData uri="http://schemas.microsoft.com/office/word/2010/wordprocessingShape"><wps:wsp><wps:cNvSpPr txBox="1"/><wps:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="2540000" cy="508000"/></a:xfrm><a:prstGeom prst="rect"><a:avLst/></a:prstGeom></wps:spPr>
            <wps:txbx><w:txbxContent><w:p><w:r><w:t>Eenmaal</w:t></w:r></w:p></w:txbxContent></wps:txbx><wps:bodyPr/></wps:wsp></a:graphicData></a:graphic></wp:inline></w:drawing>
            """;
        var layout = TestDocx.Layout(
            $"""
            <w:p><w:r><mc:AlternateContent {namespaces}><mc:Choice Requires="wps">{drawing}</mc:Choice><mc:Fallback><w:pict>{Box("width:200pt;height:40pt", "Eenmaal")}</w:pict></mc:Fallback></mc:AlternateContent></w:r></w:p>
            """);

        await Assert.That(Words(layout).Select(_ => _.Word.Text)).IsEquivalentTo(["Eenmaal"]);
    }

    // A box in a v:group is placed in the group's coordinate space: here the group is 400pt wide over
    // 4000 units, so the box at left 1000 is 100pt into the group, which floats 20pt into the column.
    [Test]
    public async Task BoxInAGroupIsPlacedInTheGroupsCoordinates()
    {
        var layout = TestDocx.Layout(
            $"""
            <w:p><w:r><w:pict><v:group {namespaces}style="position:absolute;margin-left:20pt;margin-top:0;width:400pt;height:100pt;z-index:1" coordorigin="0,0" coordsize="4000,1000">
            <v:rect style="position:absolute;left:0;top:0;width:4000;height:1000"/>
            <v:shape type="#_x0000_t202" style="position:absolute;left:1000;top:0;width:2000;height:500"><v:textbox inset="0,0,0,0"><w:txbxContent><w:p><w:r><w:t>Gegroepeerd</w:t></w:r></w:p></w:txbxContent></v:textbox></v:shape>
            </v:group></w:pict></w:r></w:p>
            """);

        var word = Words(layout).Single(_ => _.Word.Text == "Gegroepeerd").Word;
        await Assert.That(word.Box.X).IsEqualTo(72 + 20 + 100).Within(0.5);
    }
}
