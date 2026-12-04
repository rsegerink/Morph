# rsegerink/Morph fork

This fork tracks [Papyrine/Morph](https://github.com/Papyrine/Morph) for BladPluizer. The fork's own changes never go upstream.

```
origin   = https://github.com/rsegerink/Morph.git   (the fork)
upstream = https://github.com/Papyrine/Morph.git    (fetch only; push URL disabled)
```

The fork's additions live in their own projects (`src/Morph.Layout`) plus one `InternalsVisibleTo`
line each in `src/Morph/Morph.csproj` and `src/Morph.Pdf/Morph.Pdf.csproj`, so upstream merges stay
conflict-free.

One deliberate exception: a fix to Morph's own tab layout (`src/Morph/Layout/CanonicalParagraphMeasurer.cs`,
`src/Morph/Rendering/TabStopResolver.cs`), until upstream has its equivalent. It fixes two things:

- A tab on a hanging first line was resolved from `LeftIndent` instead of from where that line starts.
  Word's implicit stop at the hanging indent was also missing.
- A second tab right after a first one could resolve to the same default stop. This happened because the
  pen, rounded to the pixel grid, fell a hair short of that stop.

`src/Morph.Layout.Tests/TabTests.cs` covers both. When syncing, drop the commit once upstream fixes the same cases (the tests then pass
without it); on a conflict, take upstream's code and rerun the tests.

A second small exception: `RunProperties.Revision` (`src/Morph/Parsing/RunProperties.cs`), set where a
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

A third exception: legacy VML text boxes. A `w:pict` holding a `v:textbox` with no DrawingML twin in an
`mc:AlternateContent` is what Word 2007, or a later Word saving in compatibility mode, writes. Upstream dropped
its text silently. The parser now reads such a box as a `FloatingTextBoxElement` (new file
`src/Morph/OpenXml/Parsing/DocumentParser.VmlTextBoxes.cs`, hooked in after the OLE previews in
`DocumentParser.Paragraphs.cs`). It is placed by the shape's CSS style through `OlePreviewParser`'s `Style`,
`Length`, `Float` and `Fill`, which were made `internal` for this; without `position:absolute` it stands inline,
as a DrawingML inline text box does. `VmlTextBoxTests` covers it. When syncing, take upstream's code if it
starts reading VML text boxes itself, then drop this file and rerun the tests.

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
