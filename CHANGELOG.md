# Changelog

## 1.1.3

Fix of folder mode on drawings with a geometric tolerance ([#1](https://github.com/salim06021/DrawCheck/issues/1)).

- Folder mode, drawings with a **geometric tolerance**: SOLIDWORKS (seen with 2026 SP2.1) fails
  `IView.GetAnnotations` (error `0x80010105`) on every view that holds a geometric tolerance when the drawing
  is opened hidden. Up to 1.1.2, R2, R3 and R5 were then all UNVERIFIABLE for the whole drawing. Now the
  dimensions and the other annotations are read apart: R2 is checked normally, R3 is UNVERIFIABLE only for
  the view that could not be read (named, with the error) and checks the others, R5 finds the note elsewhere
  on the sheet or says UNVERIFIABLE (never ERROR) when that view may hold it. Active drawing: no change.
- Effect on the 20 SOLIDWORKS 2026 sample drawings: 18 unchanged. On the 2 with a geometric tolerance,
  the rules now run: `gtolwitnessline` reports 2 dangling dimensions that 1.1.1 missed (its model is
  missing; the active drawing reports them too), `cabinet_bath` 2 sheets without a tolerance note.
- 3 new unit tests (R5 with a view that could not be read).

## 1.1.2

No change of behavior: same checks and results as 1.1.1.

- Built against the SOLIDWORKS 2026 interop (34.2) instead of 2024 (32.1). At run time DrawCheck still loads
  the interop of the SOLIDWORKS installed on the PC, whatever its version.
- Source rebuilt from the 1.1.1 binaries after the original was lost; no change of behavior
  (see [docs/RECONSTRUCTION.md](docs/RECONSTRUCTION.md)). New xUnit test suite and `testdata/expected.json`.
- New development tool `tools/GenerateTestData`: builds the test parts and drawings of
  `testdata/TEST_DRAWINGS.md` through the SOLIDWORKS API. Not part of the release. The replaced dimension 100
  of drawings 03 and 08 is now a drawing reference dimension: the text of a model dimension is saved in the
  part, so it was lost.
- Integration tests: a drawing that SOLIDWORKS refuses to open with no load error is retried (up to 5 times,
  2 s apart), after such refusals were seen once right after generating the test drawings.

## 1.1.1

- Folder CSV export uses the Windows list separator and decimal symbol (Region settings), so it opens in
  columns in Excel whatever the regional settings; still UTF-8 with BOM for accents.
- Distribution: DrawCheck no longer ships any SOLIDWORKS file. The interop DLLs are loaded at run time from
  the SOLIDWORKS installed on the PC (found in the registry). Release binaries carry no debug path.

## 1.1.0

- New **Check folder…** mode: checks every `.slddrw` of a folder (optionally with subfolders), each drawing
  opened hidden, read-only and silent, then closed without saving. Progress bar and Cancel.
- Summary table (status, errors, unverifiable, rules in error), detail on click, open in SOLIDWORKS on double-click.
- Export of the folder results as HTML (summary + details) and CSV.
- Read-only check at the end of a run: no document left open by DrawCheck, no drawing marked as needing to be saved.

## 1.0.1

- R4 no longer counts the automatic sketches of a sheet-metal flat pattern (Bend-Lines, Bounding-Box).
- A dimension without a name is shown as "Unnamed dimension".

## 1.0.0

- First version: checks the active drawing with 5 rules (R1 title block properties, R2 dimensions modified by
  hand, R3 dangling annotations, R4 sketches not fully defined, R5 general tolerance note).
- OK / ERROR / UNVERIFIABLE results, double-click to select the item in SOLIDWORKS, HTML report.
- A part that is not loaded (detailing mode) is opened hidden and read-only, then closed.
