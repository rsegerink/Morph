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
        var words = TestDocx.Words(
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
        var words = TestDocx.Words(
            """
            <w:p><w:r><w:t>Bijl:</w:t></w:r><w:r><w:tab/></w:r><w:r><w:tab/></w:r><w:r><w:t>Pensioenregeling</w:t></w:r></w:p>
            """,
            defaultTabStop: 794);

        await Assert.That(words.Select(_ => _.Text)).IsEquivalentTo(["Bijl:", "Pensioenregeling"]);
        await Assert.That(Math.Abs(words[1].Box.X - (marginPoints + 79.4))).IsLessThanOrEqualTo(pixelPoints);
    }
}
