using Morph.Layout;

// LayoutWord.Styles: where a word's formatting changes, run by run, as the DOCX sets it.
public class StyleTests
{
    // "B.V." in bold with a plain comma after it is one word in two pieces.
    [Test]
    public async Task FormattingThatChangesInsideAWordSplitsItIntoPieces()
    {
        var words = TestDocx.Words(
            """
            <w:p><w:r><w:rPr><w:b/></w:rPr><w:t>B.V.</w:t></w:r><w:r><w:t>, te</w:t></w:r></w:p>
            """);

        await Assert.That(words.Select(_ => _.Text)).IsEquivalentTo(["B.V.,", "te"]);
        await Assert.That(words[0].Styles).IsEquivalentTo(
        [
            new LayoutStyleRun(0, 4, Bold: true, Italic: false, Underline: false, Strikethrough: false, LayoutVerticalPosition.Baseline),
            new LayoutStyleRun(4, 1, Bold: false, Italic: false, Underline: false, Strikethrough: false, LayoutVerticalPosition.Baseline)
        ]);
        await Assert.That(words[0].Bold).IsTrue();
    }

    // Underline (any w:u but none), w:strike and w:dstrike each make a piece; runs in the same
    // formatting are one piece.
    [Test]
    public async Task UnderlineAndStrikethroughArePieces()
    {
        var words = TestDocx.Words(
            """
            <w:p><w:r><w:rPr><w:u w:val="single"/></w:rPr><w:t>on</w:t></w:r><w:r><w:rPr><w:u w:val="single"/></w:rPr><w:t>der</w:t></w:r>
            <w:r><w:rPr><w:u w:val="none"/><w:i/></w:rPr><w:t>ge</w:t></w:r><w:r><w:rPr><w:dstrike/></w:rPr><w:t>tekend</w:t></w:r></w:p>
            """);

        await Assert.That(words.Select(_ => _.Text)).IsEquivalentTo(["ondergetekend"]);
        await Assert.That(words[0].Styles).IsEquivalentTo(
        [
            new LayoutStyleRun(0, 5, Bold: false, Italic: false, Underline: true, Strikethrough: false, LayoutVerticalPosition.Baseline),
            new LayoutStyleRun(5, 2, Bold: false, Italic: true, Underline: false, Strikethrough: false, LayoutVerticalPosition.Baseline),
            new LayoutStyleRun(7, 6, Bold: false, Italic: false, Underline: false, Strikethrough: true, LayoutVerticalPosition.Baseline)
        ]);
    }

    // A w:u with only a colour and no w:val draws no line in Word or LibreOffice, in a style
    // (the default paragraph style here) and in a run alike.
    [Test]
    public async Task UnderlineWithoutValIsNoUnderline()
    {
        var layout = TestDocx.Layout(
            """
            <w:p><w:r><w:t>stijl</w:t></w:r><w:r><w:rPr><w:u w:color="000000"/></w:rPr><w:t xml:space="preserve"> run</w:t></w:r></w:p>
            """,
            styles: """<w:style w:type="paragraph" w:default="1" w:styleId="Standaard"><w:name w:val="Normal"/><w:rPr><w:u w:color="000000"/></w:rPr></w:style>""");

        var words = layout.Pages.SelectMany(_ => _.Lines).SelectMany(_ => _.Words).ToList();
        await Assert.That(words.Select(_ => _.Text)).IsEquivalentTo(["stijl", "run"]);
        await Assert.That(words.SelectMany(_ => _.Styles).Any(_ => _.Underline)).IsFalse();
    }

    // A superscript or subscript sits on its own baseline, so it is a word of its own, and its piece says
    // which it is.
    [Test]
    public async Task SuperscriptAndSubscriptAreWordsOfTheirOwn()
    {
        var words = TestDocx.Words(
            """
            <w:p><w:r><w:t>m</w:t></w:r><w:r><w:rPr><w:vertAlign w:val="superscript"/></w:rPr><w:t>2</w:t></w:r>
            <w:r><w:t xml:space="preserve"> H</w:t></w:r><w:r><w:rPr><w:vertAlign w:val="subscript"/></w:rPr><w:t>2</w:t></w:r><w:r><w:t>O</w:t></w:r></w:p>
            """);

        await Assert.That(words.Select(_ => _.Text)).IsEquivalentTo(["m", "2", "H", "2", "O"]);
        await Assert.That(words.Select(_ => _.Styles.Single().VerticalPosition)).IsEquivalentTo(
        [
            LayoutVerticalPosition.Baseline, LayoutVerticalPosition.Superscript, LayoutVerticalPosition.Baseline,
            LayoutVerticalPosition.Subscript, LayoutVerticalPosition.Baseline
        ]);
    }

    // On every document: the pieces follow each other from the start of the word without gap or overlap
    // and end where its text ends, also for the head of a hyphenated word, whose hyphen is not in the text.
    [Test]
    [MethodDataSource(typeof(PositionTests), nameof(PositionTests.Documents))]
    public async Task PiecesCoverEveryWord(string docx)
    {
        var layout = DocxLayoutConverter.Convert(docx).Layout;
        var wrong = new List<string>();
        foreach (var word in layout.Pages.SelectMany(_ => _.Lines).SelectMany(_ => _.Words))
        {
            var at = 0;
            foreach (var piece in word.Styles)
            {
                if (piece.Start != at || piece.Length <= 0)
                {
                    break;
                }

                at += piece.Length;
            }

            if (at != word.Text.Length ||
                word.Styles.Count == 0 ||
                word.Bold != word.Styles[0].Bold ||
                word.Italic != word.Styles[0].Italic)
            {
                wrong.Add(word.Text);
            }
        }

        await Assert.That(wrong).IsEmpty();
    }

    // Track Changes: Word prints an insertion underlined and a deletion struck through. Revision tells that
    // markup apart from the text's own underline and strikethrough, for a move as for an insertion or deletion;
    // deleted text is still laid out. A change of formatting alone is no revision.
    [Test]
    public async Task TrackedChangesAreRevisionsNotFormatting()
    {
        var words = TestDocx.Words(
            """
            <w:p><w:r><w:t xml:space="preserve">was </w:t></w:r>
            <w:ins w:id="1" w:author="A" w:date="2026-01-01T00:00:00Z"><w:r><w:t xml:space="preserve">nieuw </w:t></w:r></w:ins>
            <w:del w:id="2" w:author="A" w:date="2026-01-01T00:00:00Z"><w:r><w:delText xml:space="preserve">oud </w:delText></w:r></w:del>
            <w:moveFrom w:id="3" w:author="A" w:date="2026-01-01T00:00:00Z"><w:r><w:delText xml:space="preserve">weg </w:delText></w:r></w:moveFrom>
            <w:moveTo w:id="4" w:author="A" w:date="2026-01-01T00:00:00Z"><w:r><w:t xml:space="preserve">heen </w:t></w:r></w:moveTo>
            <w:r><w:rPr><w:strike/></w:rPr><w:t xml:space="preserve">doorgehaald </w:t></w:r>
            <w:r><w:rPr><w:b/><w:rPrChange w:id="5" w:author="A" w:date="2026-01-01T00:00:00Z"><w:rPr/></w:rPrChange></w:rPr><w:t>vet</w:t></w:r></w:p>
            """);

        await Assert.That(words.Select(_ => _.Text)).IsEquivalentTo(["was", "nieuw", "oud", "weg", "heen", "doorgehaald", "vet"]);
        var revision = words.ToDictionary(_ => _.Text, _ => _.Styles.Single().Revision);
        await Assert.That(revision["was"]).IsEqualTo(LayoutRevision.None);
        await Assert.That(revision["nieuw"]).IsEqualTo(LayoutRevision.Inserted);
        await Assert.That(revision["oud"]).IsEqualTo(LayoutRevision.Deleted);
        await Assert.That(revision["weg"]).IsEqualTo(LayoutRevision.Deleted);
        await Assert.That(revision["heen"]).IsEqualTo(LayoutRevision.Inserted);
        await Assert.That(revision["doorgehaald"]).IsEqualTo(LayoutRevision.None);
        await Assert.That(revision["vet"]).IsEqualTo(LayoutRevision.None);
        await Assert.That(words.Single(_ => _.Text == "oud").Styles.Single().Strikethrough).IsTrue();
        await Assert.That(words.Single(_ => _.Text == "doorgehaald").Styles.Single().Strikethrough).IsTrue();
    }
}
