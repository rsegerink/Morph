using System.IO.Compression;
using System.Text;
using Morph.Layout;

// Where a tab sends the text after it, on documents built here: Word's stops, checked against the word
// boxes DocxLayoutConverter reports. The tolerance is one layout pixel (0.6pt), the grid Morph sets a
// line's segments on.
public class TabTests
{
    const double marginPoints = 72;
    const double pixelPoints = 0.6;

    // A hanging first line starts at LeftIndent − hanging, and the hanging indent is a stop of its own,
    // before the paragraph's custom stops (KNLTB sponsorovereenkomst 2021's "5.1⇥De" under a header style's
    // centre stop at 4153).
    [Test]
    public async Task HangingFirstLineTabStopsAtTheLeftIndent()
    {
        var words = Words(
            """
            <w:p><w:pPr><w:tabs><w:tab w:val="center" w:pos="4153"/><w:tab w:val="right" w:pos="8306"/></w:tabs>
            <w:ind w:left="570" w:hanging="570"/></w:pPr>
            <w:r><w:t>5</w:t></w:r><w:r><w:t>.1</w:t></w:r><w:r><w:tab/><w:t>De vereniging zal</w:t></w:r></w:p>
            """,
            defaultTabStop: 720);

        await Assert.That(words.Select(_ => _.Text)).IsEquivalentTo(["5.1", "De", "vereniging", "zal"]);
        await Assert.That(Math.Abs(words[1].Box.X - (marginPoints + 28.5))).IsLessThanOrEqualTo(pixelPoints);
    }

    // A second tab right after a first goes on to the next stop: the pen the first left, rounded onto the
    // pixel grid, can fall just short of the stop it reached (default stops 39.7pt apart).
    [Test]
    public async Task SecondTabGoesToTheNextDefaultStop()
    {
        var words = Words(
            """
            <w:p><w:r><w:t>Bijl:</w:t></w:r><w:r><w:tab/></w:r><w:r><w:tab/></w:r><w:r><w:t>Pensioenregeling</w:t></w:r></w:p>
            """,
            defaultTabStop: 794);

        await Assert.That(words.Select(_ => _.Text)).IsEquivalentTo(["Bijl:", "Pensioenregeling"]);
        await Assert.That(Math.Abs(words[1].Box.X - (marginPoints + 79.4))).IsLessThanOrEqualTo(pixelPoints);
    }

    static List<LayoutWord> Words(string body, int defaultTabStop)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string name, string xml)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
                writer.Write(xml);
            }

            const string main = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            Add("[Content_Types].xml",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                <Default Extension="xml" ContentType="application/xml"/>
                <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
                <Override PartName="/word/settings.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.settings+xml"/>
                </Types>
                """);
            Add("_rels/.rels",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
                </Relationships>
                """);
            Add("word/_rels/document.xml.rels",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/settings" Target="settings.xml"/>
                </Relationships>
                """);
            Add("word/settings.xml",
                $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:settings xmlns:w="{main}"><w:defaultTabStop w:val="{defaultTabStop}"/></w:settings>""");
            Add("word/document.xml",
                $"""
                 <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                 <w:document xmlns:w="{main}"><w:body>{body}
                 <w:sectPr><w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="1440" w:right="1440" w:bottom="1440" w:left="1440" w:header="708" w:footer="708" w:gutter="0"/></w:sectPr>
                 </w:body></w:document>
                 """);
        }

        stream.Position = 0;
        var layout = DocxLayoutConverter.Convert(stream).Layout;
        return layout.Pages.SelectMany(_ => _.Lines).SelectMany(_ => _.Words).ToList();
    }
}
