using System.IO.Compression;
using System.Text;
using Morph.Layout;

// A DOCX built here from a body of w:p elements, on an A4 page with 72pt margins, and its layout as
// DocxLayoutConverter reports it. `styles` and `numbering` are the inner XML of w:styles and w:numbering.
static class TestDocx
{
    const string main = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    public static List<LayoutWord> Words(string body, int defaultTabStop = 720) =>
        Layout(body, defaultTabStop).Pages.SelectMany(_ => _.Lines).SelectMany(_ => _.Words).ToList();

    public static LayoutDocument Layout(string body, int defaultTabStop = 720, string? styles = null, string? numbering = null) =>
        Convert(body, defaultTabStop, styles, numbering).Layout;

    public static DocxLayoutResult Convert(string body, int defaultTabStop = 720, string? styles = null, string? numbering = null)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Add(string name, string xml)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
                writer.Write(xml);
            }

            var overrides = new StringBuilder();
            var relationships = new StringBuilder();
            void Part(string id, string name, string contentType, string type, string xml)
            {
                overrides.Append($"""<Override PartName="/word/{name}" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.{contentType}+xml"/>""");
                relationships.Append($"""<Relationship Id="{id}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/{type}" Target="{name}"/>""");
                Add("word/" + name, xml);
            }

            Part("rId1", "settings.xml", "settings", "settings",
                $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:settings xmlns:w="{main}"><w:defaultTabStop w:val="{defaultTabStop}"/></w:settings>""");
            if (styles != null)
            {
                Part("rId2", "styles.xml", "styles", "styles",
                    $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:styles xmlns:w="{main}">{styles}</w:styles>""");
            }

            if (numbering != null)
            {
                Part("rId3", "numbering.xml", "numbering", "numbering",
                    $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:numbering xmlns:w="{main}">{numbering}</w:numbering>""");
            }

            Add("[Content_Types].xml",
                $"""
                 <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                 <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                 <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                 <Default Extension="xml" ContentType="application/xml"/>
                 <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
                 {overrides}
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
                $"""
                 <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                 <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">{relationships}</Relationships>
                 """);
            Add("word/document.xml",
                $"""
                 <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                 <w:document xmlns:w="{main}"><w:body>{body}
                 <w:sectPr><w:pgSz w:w="11906" w:h="16838"/><w:pgMar w:top="1440" w:right="1440" w:bottom="1440" w:left="1440" w:header="708" w:footer="708" w:gutter="0"/></w:sectPr>
                 </w:body></w:document>
                 """);
        }

        stream.Position = 0;
        return DocxLayoutConverter.Convert(stream);
    }
}
