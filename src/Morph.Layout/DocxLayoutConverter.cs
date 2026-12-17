using DocumentFormat.OpenXml.Packaging;

namespace Morph.Layout;

/// <summary>
/// Converts a DOCX to PDF the way <see cref="PdfDocumentConverter"/> does, and returns the word
/// positions from the same layout pass, so they match the PDF exactly.
/// </summary>
public static class DocxLayoutConverter
{
    public static DocxLayoutResult Convert(string docxPath, PdfExportOptions? options = null, Cancel cancel = default)
    {
        using var stream = File.OpenRead(docxPath);
        return Convert(stream, options, cancel);
    }

    // Mirrors PdfDocumentConverter.ConvertToPdf and PdfRenderer.Render step for step; only the walk over
    // the laid-out tree is added, against the painter's own context so words resolve the drawn faces.
    // captureSources stamps each paragraph's w:p ordinal (LayoutParagraph.Source); layout never reads it.
    // The package is opened here, as DocumentParser.Parse(Stream) would, so the outline levels and style names
    // the parser does not keep are read from the same tree before it parses.
    public static DocxLayoutResult Convert(Stream docxStream, PdfExportOptions? options = null, Cancel cancel = default)
    {
        cancel.ThrowIfCancellationRequested();
        options ??= new();
        var normalized = StrictToTransitional.Normalize(docxStream);
        try
        {
            using var package = WordprocessingDocument.Open(normalized, false);
            var paragraphStyles = ParagraphStyles.Of(package);
            var document = new DocumentParser(options.DefaultFont ?? DefaultFontSettings.CustomizedDefaultFont, captureSources: true, culture: options.Culture).Parse(package);
            return Convert(document, paragraphStyles, options, cancel);
        }
        finally
        {
            if (!ReferenceEquals(normalized, docxStream))
            {
                normalized.Dispose();
            }
        }
    }

    static DocxLayoutResult Convert(ParsedDocument document, Dictionary<int, ParagraphStyles.SourceStyle> paragraphStyles, PdfExportOptions options, Cancel cancel)
    {
        using var fontResolver = LayoutFonts.CreateResolver(options.FontDirectory, options.FontFallback);
        var measurer = new CanonicalParagraphMeasurer(LayoutFonts.ToDelegate(fontResolver), options.FontWidthScale, document.Compatibility, LayoutFonts.Covers(fontResolver));
        var laidOut = new Fragmenter(measurer, document.Compatibility)
            .Layout(
                document.Elements,
                document.PageSettings,
                document.Header,
                document.Footer,
                document.FirstPageHeader,
                document.FirstPageFooter,
                document.EvenPageHeader,
                document.EvenPageFooter,
                DocumentNotes.From(document),
                document.Bookmarks,
                ProgressReports.Layout(options.OnProgress))
            .WithComments(document, measurer, options.ShowComments);
        cancel.ThrowIfCancellationRequested();

        using var context = PdfPainter.NewContext(laidOut, document.Compatibility, options.FontWidthScale, options.FontFallback, options.FontDirectory);
        // As PdfRenderer.Render: a page range draws only the pages in it, numbered 1..N in the PDF.
        var painting = ProgressReports.Paint(options.OnProgress, null);
        foreach (var page in laidOut.Pages)
        {
            if (options.Pages is { } bounds &&
                !bounds.Contains(page.Number))
            {
                continue;
            }

            cancel.ThrowIfCancellationRequested();
            PdfPainter.PaintPage(context, page, options.RasterizeWordArt, options.OnWarning);
            painting?.Painted();
        }

        var layout = new LayoutWalker(context, document, paragraphStyles).Walk(laidOut, options.Pages);
        var pdf = context.Document.Finish();
        return new(pdf, layout);
    }
}
