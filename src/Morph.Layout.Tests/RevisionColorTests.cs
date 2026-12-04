using UglyToad.PdfPig;

// Tracked changes are drawn in their author's colour, as Word for Microsoft 365 draws them: authors take
// Word's palette in the order of their first change (a formatting change counts too), the palette starts
// over past twenty authors, and moved text is green whoever moved it.
public class RevisionColorTests
{
    static string Change(string kind, string author, string text) =>
        kind is "del" or "moveFrom"
            ? $"""<w:{kind} w:id="1" w:author="{author}" w:date="2026-01-01T00:00:00Z"><w:r><w:delText xml:space="preserve">{text} </w:delText></w:r></w:{kind}>"""
            : $"""<w:{kind} w:id="1" w:author="{author}" w:date="2026-01-01T00:00:00Z"><w:r><w:t xml:space="preserve">{text} </w:t></w:r></w:{kind}>""";

    // The fill colour of each word's first letter, as RRGGBB.
    static Dictionary<string, string> Colors(string body)
    {
        var result = TestDocx.Convert(body);
        using var pdf = PdfDocument.Open(result.Pdf);
        var colors = new Dictionary<string, string>();
        foreach (var page in pdf.GetPages())
        {
            foreach (var word in page.GetWords())
            {
                var (r, g, b) = word.Letters[0].FillColor.ToRGBValues();
                colors[word.Text] = $"{(int) Math.Round(r * 255):X2}{(int) Math.Round(g * 255):X2}{(int) Math.Round(b * 255):X2}";
            }
        }

        return colors;
    }

    [Test]
    public async Task AuthorsTakeWordsPaletteInOrderOfTheirFirstChange()
    {
        var colors = Colors(
            $"""
            <w:p><w:r><w:rPr><w:b/><w:rPrChange w:id="1" w:author="Opmaker" w:date="2026-01-01T00:00:00Z"><w:rPr/></w:rPrChange></w:rPr><w:t xml:space="preserve">vet </w:t></w:r>
            {Change("ins", "Zeta", "zeta")}{Change("del", "Alfa", "alfa")}{Change("ins", "Zeta", "nogmaals")}{Change("ins", "Opmaker", "opmaker")}
            {Change("moveFrom", "Zeta", "weg")}{Change("moveTo", "Zeta", "heen")}</w:p>
            """);

        await Assert.That(colors["vet"]).IsEqualTo("000000");
        await Assert.That(colors["opmaker"]).IsEqualTo("D13438");
        await Assert.That(colors["zeta"]).IsEqualTo("0078D4");
        await Assert.That(colors["nogmaals"]).IsEqualTo("0078D4");
        await Assert.That(colors["alfa"]).IsEqualTo("5C2E91");
        await Assert.That(colors["weg"]).IsEqualTo("2C6234");
        await Assert.That(colors["heen"]).IsEqualTo("2C6234");
    }

    [Test]
    public async Task ThePaletteStartsOverPastTwentyAuthors()
    {
        var changes = string.Concat(Enumerable.Range(1, 22).Select(_ => Change("ins", $"Auteur {_}", $"auteur{_}")));
        var colors = Colors($"<w:p>{changes}</w:p>");

        await Assert.That(colors["auteur1"]).IsEqualTo("D13438");
        await Assert.That(colors["auteur20"]).IsEqualTo("8E562E");
        await Assert.That(colors["auteur21"]).IsEqualTo("D13438");
        await Assert.That(colors["auteur22"]).IsEqualTo("0078D4");
    }
}
