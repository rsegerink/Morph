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
through the Plain envelope, turned in a `PlacedRotatedGroup` and faded by the alpha of its `FillColorHex`;
the text and Markdown exports leave it out.

**The references are exported to PDF, not to XPS.** The `expected_*.png` were not made by
RenderHelper: `input.docx` was saved as PDF by Word for Microsoft 365 (6 pages) and rasterised by
PDFium at 150 DPI, as `ole_chart_preview`'s were. Word's layout is the same either way; antialiasing
of the glyph edges may differ by a shade from an XPS render.
