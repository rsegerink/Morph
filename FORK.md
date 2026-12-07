# rsegerink/Morph fork

This fork tracks [Papyrine/Morph](https://github.com/Papyrine/Morph) for BladPluizer. The fork's own changes never go upstream.

```
origin   = https://github.com/rsegerink/Morph.git   (the fork)
upstream = https://github.com/Papyrine/Morph.git    (fetch only; push URL disabled)
```

The fork's additions live in their own projects (`src/Morph.Layout`) plus one `InternalsVisibleTo`
line each in `src/Morph/Morph.csproj` and `src/Morph.Pdf/Morph.Pdf.csproj`, so upstream merges stay
conflict-free.

One small exception: `RunProperties.Revision` (`src/Morph/Parsing/RunProperties.cs`), set where a
tracked insertion or deletion is marked up (`ApplyRevisionMark` in `src/Morph/OpenXml/Parsing/DocumentParser.Runs.cs`).
Morph.Layout reads it for `LayoutStyleRun.Revision`, so consumers can tell Word's revision markup (underline,
strikethrough) from the text's own formatting. `StyleTests.TrackedChangesAreRevisionsNotFormatting` covers it.

The same file draws tracked changes as Word for Microsoft 365 does. Upstream drew every author in Word's first
revision colour. The fork gives each author the next colour of Word's 20-colour palette at their first tracked
change: insertion, deletion, move or formatting change alike. The palette starts over past twenty authors. Authors
in the body are counted first, then those in headers, footers and notes. Moved text is green (`2C6234`) whoever
moved it: double struck where it left, double underlined where it landed. A document with a single author looks
as it did upstream. The colours were measured from Word's own PDFs. `RevisionColorTests` and the Word reference
`src/Tests/Inputs/word/tracked_changes/02` (ten authors and a move) cover it.

Another exception: `FloatX` in `src/Morph/Layout/Fragmenter.cs` places a body float anchored to the column (or a
character) from the left of the column its anchor paragraph is in, as Word does. Upstream placed it from the
page margin, so in a multi-column section a text box, picture, shape or chart anchored in the second column
landed in the first. With one column the column is the content box, so nothing else moves; upstream's 334 Word
test documents lay out identically. `VmlTextBoxTests.FloatingBoxInTheSecondColumnIsPlacedFromThatColumn`
covers it.

## Syncing with upstream

A new branch on the upstream tag, with the fork's commits cherry-picked onto it (1.33.2 was over 1,000
commits ahead of 1.23.3; a merge would bury the fork's few commits in that history):

```
git fetch upstream --tags
git switch -c sync/morph-<tag> <tag, e.g. 1.33.2>
git cherry-pick <first fork commit>^..sync/morph-<previous tag>
git push origin sync/morph-<tag>
```

Then fix `Morph.Layout` for what upstream changed and run the position check (see Testing).

## Building

- `global.json` pins a .NET 11 preview SDK, but `Morph` and `Morph.Pdf` target `net10.0`.
  Running `dotnet build <path>/Morph.Pdf.csproj` from a directory outside the repo builds them with SDK 10.
- Release builds pull in SponsorCheck, which needs a GitHub token. `MORPH_TEST_CONTAINER=1`
  (upstream's own switch in `Morph.csproj`) leaves it out.

## Testing

`src/Morph.Layout.Tests` is the position check: for every document it converts, each `LayoutWord` must
be drawn in the PDF from the same pass, at its left, right and baseline within 0.01 pt (PdfPig's letter
pen positions). It runs over upstream's own test documents (`src/Tests/Inputs/word/*/input.docx`), plus
every `.docx` under `MORPH_LAYOUT_CORPUS` when that is set. Run it after every upstream sync:

```
cd /tmp   # outside the repo, so global.json's SDK 11 pin does not apply
MORPH_TEST_CONTAINER=1 dotnet build <repo>/src/Morph.Layout.Tests -c Release --artifacts-path <dir>
MORPH_LAYOUT_CORPUS=<docx dir> dotnet <dir>/bin/Morph.Layout.Tests/release/Morph.Layout.Tests.dll
```

## Packaging for BladPluizer

`src/Morph.Layout/pack.sh` packs `Morph.Layout` as `<Version>-dev.<timestamp>`, pushes it to the private
GitHub Packages feed (`https://nuget.pkg.github.com/rsegerink/index.json`, source name `github`) and prints
that version. The token for that source sits in the local NuGet config on each machine, not in a repo. The package carries this fork's `Morph.dll` and
`Morph.Pdf.dll` itself (Morph.Layout reads their internals, so the nuget.org `Morph` packages will not
do) and depends on AngleSharp, DocumentFormat.OpenXml and Krilla directly. BladPluizer pins the exact
version in its `Directory.Packages.props`.

## History

Before 1.23.3 this fork carried `Morph.PDFSparkle`, a PDF backend on Sparkle.Net, because upstream
`Morph.Pdf` used PdfSharp. Upstream now renders PDF through Krilla (MIT), so PDFSparkle was dropped.
The old state is kept as tag `archive/pdfsparkle`.
