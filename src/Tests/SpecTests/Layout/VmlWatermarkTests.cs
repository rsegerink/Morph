/// <summary>
/// Word's text watermark (Design › Watermark, "CONCEPT"): a legacy VML WordArt in the header, a
/// <c>v:shape</c> of type <c>_x0000_t136</c> with a <c>v:textpath</c>, centred on the margin box, turned
/// 315° and filled half transparent silver. Morph drew no VML WordArt, so the watermark was lost; it is
/// read as a <see cref="FloatingWordArtElement"/> of the header, drawn behind the text of every page and
/// left out of the text exports.
/// </summary>
public class VmlWatermarkTests
{
    const string namespaces =
        """xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:v="urn:schemas-microsoft-com:vml" xmlns:o="urn:schemas-microsoft-com:office:office" """;

    // As Word writes it: the shapetype carries on/fitshape, the shape only the string and the font.
    const string watermark =
        """
        <w:p><w:r><w:pict>
        <v:shapetype id="_x0000_t136" coordsize="21600,21600" o:spt="136" adj="10800" path="m@7,l@8,m@5,21600l@6,21600e">
        <v:path textpathok="t" o:connecttype="custom"/><v:textpath on="t" fitshape="t"/></v:shapetype>
        <v:shape id="PowerPlusWaterMarkObject1" o:spid="_x0000_s1025" type="#_x0000_t136"
          style="position:absolute;margin-left:0;margin-top:0;width:447.65pt;height:191.85pt;rotation:315;z-index:-251653120;mso-position-horizontal:center;mso-position-horizontal-relative:margin;mso-position-vertical:center;mso-position-vertical-relative:margin"
          o:allowincell="f" fillcolor="silver" stroked="f">
        <v:fill opacity=".5"/><v:textpath style="font-family:&quot;Calibri&quot;;font-size:1pt" string="CONCEPT"/>
        </v:shape></w:pict></w:r></w:p>
        """;

    static ParsedDocument Build()
    {
        using var stream = new MemoryStream();
        using (var package = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document))
        {
            var main = package.AddMainDocumentPart();
            var header = main.AddNewPart<HeaderPart>();
            var headerId = main.GetIdOfPart(header);
            Write(header, $"<w:hdr {namespaces}>{watermark}</w:hdr>");
            Write(
                main,
                $"""
                 <w:document {namespaces}><w:body><w:p><w:r><w:t>Body text.</w:t></w:r></w:p>
                 <w:sectPr><w:headerReference w:type="default" r:id="{headerId}"/><w:pgSz w:w="12240" w:h="15840"/>
                 <w:pgMar w:top="1440" w:right="1440" w:bottom="1440" w:left="1440" w:header="720" w:footer="720" w:gutter="0"/></w:sectPr>
                 </w:body></w:document>
                 """);
        }

        stream.Position = 0;
        return new DocumentParser().Parse(stream);
    }

    static void Write(OpenXmlPart part, string xml)
    {
        using var writer = new StreamWriter(part.GetStream(FileMode.Create));
        writer.Write(xml);
    }

    [Test]
    public async Task Watermark_is_read_as_a_rotated_translucent_WordArt_of_the_header()
    {
        var document = Build();

        var wordArt = document.Header!.Elements.OfType<FloatingWordArtElement>().SingleOrDefault();
        await Assert.That(wordArt).IsNotNull();
        await Assert.That(wordArt!.Text).IsEqualTo("CONCEPT");
        await Assert.That(wordArt.IsWatermark).IsTrue();
        await Assert.That(wordArt.FontFamily).IsEqualTo("Calibri");
        await Assert.That(wordArt.RotationDegrees).IsEqualTo(315);
        await Assert.That(wordArt.FillAlpha).IsEqualTo(0.5).Within(1e-9);
        await Assert.That(wordArt.FillColorHex).IsNotNull();
        await Assert.That(wordArt.OutlineColorHex).IsNull();
        await Assert.That(wordArt.Transform).IsEqualTo(WordArtTransform.Plain);
        await Assert.That(wordArt.BehindText).IsTrue();
        await Assert.That(wordArt.WidthPoints).IsEqualTo(447.65).Within(0.01);
        await Assert.That(wordArt.HeightPoints).IsEqualTo(191.85).Within(0.01);

        // Still reported as the document's watermark, too.
        await Assert.That(document.Watermarks.Select(_ => _.Text ?? "")).IsEquivalentTo(["CONCEPT"]);
    }

    [Test]
    public async Task Watermark_is_drawn_turned_and_centred_on_the_margin_box()
    {
        var document = Build();
        var laidOut = new Fragmenter(LayoutTestFonts.Measurer, document.Compatibility)
            .Layout(
                document.Elements, document.PageSettings, document.Header, document.Footer,
                document.FirstPageHeader, document.FirstPageFooter, document.EvenPageHeader, document.EvenPageFooter,
                DocumentNotes.From(document));

        var group = laidOut.Pages[0].Items.OfType<PlacedRotatedGroup>().SingleOrDefault();
        await Assert.That(group).IsNotNull();
        await Assert.That(group!.RotationDegrees).IsEqualTo(315);

        // Letter, 72pt margins: a 468 x 648 margin box, the 447.65 x 191.85 shape centred in it.
        await Assert.That(group.X).IsEqualTo(72 + (468 - 447.65f) / 2).Within(0.5f);
        await Assert.That(group.Y).IsEqualTo(72 + (648 - 191.85f) / 2).Within(0.5f);

        var wordArt = group.Items.OfType<PlacedWordArt>().Single();
        await Assert.That(wordArt.Opacity).IsEqualTo(0.5).Within(1e-9);
        await Assert.That(wordArt.Width).IsEqualTo(447.65f).Within(0.01f);
    }

    [Test]
    public async Task Watermark_is_not_text_of_the_document()
    {
        var document = Build();

        var text = TextExporter.Export(document, new());
        await Assert.That(text).Contains("Body text.");
        await Assert.That(text).DoesNotContain("CONCEPT");

        var markdown = MarkdownExporter.Export(document, new());
        await Assert.That(markdown).DoesNotContain("CONCEPT");
    }
}
