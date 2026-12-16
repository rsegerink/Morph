# watermark_concept

A six-page A4 agreement with Word's text watermark (Design › Watermark, "CONCEPT"), from a real
document saved by Word for Microsoft 365 with its text replaced word for word by neutral words of the
same length, so its lines break about where they did; numbers are shifted digit by digit.

The watermark is in all three headers (even, default and first page), as Word writes it: a `w:pict`
holding the `_x0000_t136` `v:shapetype` (its `v:textpath on="t" fitshape="t"`) and a `v:shape` with
id `PowerPlusWaterMarkObject…`, 447.65pt x 191.85pt, `rotation:315`, centred on the margin box
(`mso-position-horizontal:center`, `mso-position-vertical:center`, both relative to the margin),
`fillcolor="silver"`, `stroked="f"`, `v:fill opacity=".5"`, and a `v:textpath` of
`font-family:"Calibri";font-size:1pt` with `string="CONCEPT"`. Word stretches the word to fill the
shape (fitshape), whatever its declared 1pt, and draws it behind the text of every page.

Morph reads it as a `FloatingWordArtElement` of the header (`DocumentParser.VmlWordArt`), drawn
through the Plain envelope, turned in a `PlacedRotatedGroup` and faded by `PlacedWordArt.Opacity`;
the text and Markdown exports leave it out.

**The references are exported to PDF, not to XPS.** The `expected_*.png` were not made by
RenderHelper: `input.docx` was saved as PDF by Word for Microsoft 365 (6 pages) and rasterised by
PDFium at 150 DPI, as `ole_chart_preview`'s were. Word's layout is the same either way; antialiasing
of the glyph edges may differ by a shade from an XPS render.

| Expected (Word) | Skia | ImageSharp |
| --- | --- | --- |
| **Page 1**&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp; | **Page 1. ErrorMetric: 0.1536 · SSIM: 0.9264** | **Page 1. ErrorMetric: 0.1557 · SSIM: 0.9310** |
| <img src="expected_0001.png" width="500"> | <img src="skia_result%23page_0001.verified.png" width="500"> | <img src="imagesharp_result%23page_0001.verified.png" width="500"> |
| **Page 2**&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp; | **Page 2. ErrorMetric: 0.1753 · SSIM: 0.8980** | **Page 2. ErrorMetric: 0.1767 · SSIM: 0.9025** |
| <img src="expected_0002.png" width="500"> | <img src="skia_result%23page_0002.verified.png" width="500"> | <img src="imagesharp_result%23page_0002.verified.png" width="500"> |
| **Page 3**&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp; | **Page 3. ErrorMetric: 0.1852 · SSIM: 0.9119** | **Page 3. ErrorMetric: 0.1865 · SSIM: 0.9186** |
| <img src="expected_0003.png" width="500"> | <img src="skia_result%23page_0003.verified.png" width="500"> | <img src="imagesharp_result%23page_0003.verified.png" width="500"> |
| **Page 4**&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp; | **Page 4. ErrorMetric: 0.1860 · SSIM: 0.9132** | **Page 4. ErrorMetric: 0.1869 · SSIM: 0.9204** |
| <img src="expected_0004.png" width="500"> | <img src="skia_result%23page_0004.verified.png" width="500"> | <img src="imagesharp_result%23page_0004.verified.png" width="500"> |
| **Page 5**&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp; | **Page 5. ErrorMetric: 0.1717 · SSIM: 0.9115** | **Page 5. ErrorMetric: 0.1729 · SSIM: 0.9191** |
| <img src="expected_0005.png" width="500"> | <img src="skia_result%23page_0005.verified.png" width="500"> | <img src="imagesharp_result%23page_0005.verified.png" width="500"> |
| **Page 6**&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp; | **Page 6. ErrorMetric: 0.1349 · SSIM: 0.9292** | **Page 6. ErrorMetric: 0.1384 · SSIM: 0.9221** |
| <img src="expected_0006.png" width="500"> | <img src="skia_result%23page_0006.verified.png" width="500"> | <img src="imagesharp_result%23page_0006.verified.png" width="500"> |
