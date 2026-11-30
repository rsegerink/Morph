// Runs PositionCheck over Morph's own test documents (src/Tests/Inputs/word/*/input.docx), and over every
// .docx below the directory in MORPH_LAYOUT_CORPUS when that is set (BladPluizer's DOCX corpus is not in
// this repo).
public class PositionTests
{
    public static IEnumerable<string> Documents()
    {
        var inputs = Path.Combine(ProjectDirectory(), "..", "Tests", "Inputs", "word");
        foreach (var file in Directory.EnumerateFiles(inputs, "input.docx", SearchOption.AllDirectories).Order())
        {
            yield return Path.GetFullPath(file);
        }

        if (Environment.GetEnvironmentVariable("MORPH_LAYOUT_CORPUS") is { Length: > 0 } corpus)
        {
            foreach (var file in Directory.EnumerateFiles(corpus, "*.docx", SearchOption.AllDirectories).Order())
            {
                yield return file;
            }
        }
    }

    [Test]
    [MethodDataSource(nameof(Documents))]
    public async Task EveryWordIsWhereThePdfDrawsIt(string docx)
    {
        var result = PositionCheck.Check(docx);
        Console.WriteLine($"{result.Words} words, {result.Skipped} rotated, max deviation {result.MaxDeviation:F4} pt");
        foreach (var miss in result.Misses.Take(20))
        {
            Console.WriteLine($"  p{miss.Page} \"{miss.Word}\" drawn \"{miss.Drawn}\" left {miss.Left:F4} right {miss.Right:F4} baseline {miss.Baseline:F4}");
        }

        await Assert.That(result.Misses.Count).IsEqualTo(0);
    }

    static string ProjectDirectory([System.Runtime.CompilerServices.CallerFilePath] string path = "") =>
        Path.GetDirectoryName(path)!;
}
