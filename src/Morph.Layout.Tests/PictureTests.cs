using Morph.Layout;
using UglyToad.PdfPig;

// Every raster image the PDF draws must fall on a picture Morph.Layout reports. BladPluizer blurs these
// boxes in its anonymization screen, so a picture missing here is shown sharp. The drawn image and the box
// are equal for a plain picture, but not always: a cropped picture is drawn whole and clipped to its box,
// a tiled fill draws its tile many times inside it, and PdfPig's box of a turned or flipped image is not
// the one around its corners. So a drawn image only has to overlap a picture; the count in an equal box
// is printed. Images inside a floating OLE object's preview are not pictures (LayoutPicture).
public class PictureTests
{
    const double tolerance = 0.5;

    public static IEnumerable<string> Documents() => PositionTests.Documents();

    [Test]
    [MethodDataSource(nameof(Documents))]
    public async Task EveryDrawnImageIsAPicture(string docx)
    {
        var result = DocxLayoutConverter.Convert(docx);
        using var pdf = PdfDocument.Open(result.Pdf);
        var misses = new List<string>();
        int images = 0, exact = 0, pictures = 0;
        foreach (var layoutPage in result.Layout.Pages)
        {
            var page = pdf.GetPage(layoutPage.Number);
            pictures += layoutPage.Pictures.Count;
            foreach (var image in page.GetImages())
            {
                images++;
                var bounds = image.BoundingBox;
                double left = Math.Min(bounds.Left, bounds.Right), right = Math.Max(bounds.Left, bounds.Right);
                double top = page.Height - Math.Max(bounds.Top, bounds.Bottom), bottom = page.Height - Math.Min(bounds.Top, bounds.Bottom);
                if (layoutPage.Pictures.Any(_ => Math.Abs(_.Box.X - left) <= tolerance && Math.Abs(_.Box.Right - right) <= tolerance &&
                                                 Math.Abs(_.Box.Y - top) <= tolerance && Math.Abs(_.Box.Bottom - bottom) <= tolerance))
                {
                    exact++;
                    continue;
                }

                if (!layoutPage.Pictures.Any(_ => Math.Min(_.Box.Right, right) - Math.Max(_.Box.X, left) > tolerance &&
                                                  Math.Min(_.Box.Bottom, bottom) - Math.Max(_.Box.Y, top) > tolerance))
                {
                    misses.Add($"p{layoutPage.Number} image {left:F1},{top:F1} {right - left:F1}x{bottom - top:F1} pictures: " +
                               string.Join("; ", layoutPage.Pictures.Select(_ => $"{_.Box.X:F1},{_.Box.Y:F1} {_.Box.Width:F1}x{_.Box.Height:F1}")));
                }
            }
        }

        Console.WriteLine($"{images} drawn images, {exact} in an equal box, {pictures} pictures, {misses.Count} not covered");
        foreach (var miss in misses.Take(20))
        {
            Console.WriteLine("  " + miss);
        }

        await Assert.That(misses.Count).IsEqualTo(0);
    }
}
