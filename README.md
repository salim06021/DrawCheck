# DrawCheck

**Checks a SOLIDWORKS drawing before it leaves your desk.**

A drawing goes to the shop or to a colleague, then comes back because of a small miss: an empty
title-block field, a dimension typed over by hand, a note left hanging after a model change. Each
return costs time and credibility. DrawCheck checks the open drawing, or a whole folder of drawings,
in one click and lists what is wrong.

![Checking one drawing](docs/images/single-drawing.png)

## What it checks

| Rule | Error when… |
|---|---|
| **R1** Title block properties | a mandatory custom property is missing, empty once evaluated, or says "Not specified". The list and the source (drawing, model or both) are configurable. |
| **R2** Dimensions modified by hand | the value text was replaced by typed text (no `<DIM>`), or the value is overridden. Shows sheet, view and displayed value. |
| **R3** Dangling annotations | a dimension or annotation lost its geometry. |
| **R4** Sketches not fully defined | a sketch of a part shown in the drawing is under-defined, over-defined or unsolved. |
| **R5** General tolerance note | no note on the sheet, sheet format included, contains one of the configured keywords (`ISO 2768`, `ISO 22081`…), ignoring case and accents. |

**Folder mode** checks every `.slddrw` of a folder (subfolders optional) before a release: summary
table, detail per drawing, HTML and CSV export.

![Folder mode](docs/images/folder-mode.png)

## Principles

- **Read only.** DrawCheck never edits, rebuilds or saves a file. Its only actions are to activate a
  sheet and select an item when you double-click a result. Drawings and parts it opens itself are
  opened hidden and read-only, then closed without saving. It checks that no drawing was marked as
  needing to be saved.
- **Three results:** OK, ERROR, UNVERIFIABLE, always with the reason.
- **Never OK by default.** If the API cannot settle a check, or a call fails, the result is
  UNVERIFIABLE.
- **No AI in the detection.** Every check reads real data through the SOLIDWORKS API and applies a fixed rule.
- **No invented API.** Only documented members, early-bound so that a wrong one fails to compile.
  Each one is listed in [API_USED.md](API_USED.md) with its version.

## Validation

DrawCheck was validated on SOLIDWORKS 2024 SP1 (version 1.1.1), then checked again on SOLIDWORKS 2026
after the source was rebuilt (version 1.1.2, see below). The figures below were measured on 2024 SP1.

- **8 trap drawings** built for the purpose: one perfect drawing, one per rule with a deliberate error,
  one note in the sheet format, and one drawing with every error. Every expected error is found, and
  there is no false alarm on the two correct drawings. Each drawing is checked twice: opened normally
  and in detailing mode, where the parts are not loaded. Folder mode gives the same results line for line.
- **16 SOLIDWORKS tutorial drawings**, from the samples installed with SOLIDWORKS: 132 errors and
  13 unverifiable results, each one reviewed by hand.
  - **False alarms:** the first survey found 2 false alarms caused by DrawCheck (automatic
    flat-pattern sketches counted by R4). They were fixed in 1.0.1, and no other false alarm caused by
    DrawCheck is known.
  - **Configuration matches:** 9 alerts are property names that differ from the default configuration
    (`Drawn By` vs `DrawnBy`).
  - **Not confirmed by eye:** 4 dangling-annotation alerts come straight from SOLIDWORKS's own flag
    and were not checked visually.
- **Speed:** about 2 to 4 s per drawing, both for the active drawing and in folder mode.
- **Tests:** 163 unit tests, without SOLIDWORKS, and 18 integration tests that drive SOLIDWORKS.

**Check on SOLIDWORKS 2026 after the rebuild.** The original source was lost in December 2026 and
rebuilt from the 1.1.1 binaries, with a new test suite. The rebuilt code was checked against 1.1.1 on
SOLIDWORKS 2026: same compiled code apart from compiler temporaries, and the same results on the unit
tests, on 63,400 random inputs and on the 20 SOLIDWORKS 2026 sample drawings. The 8 trap drawings pass
the 18 integration tests on 2026. See [docs/RECONSTRUCTION.md](docs/RECONSTRUCTION.md).

**1.1.3 on the 20 SOLIDWORKS 2026 sample drawings** (folder mode, compared with 1.1.1). 18 drawings give
the same results. The 2 others hold a geometric tolerance, which SOLIDWORKS 2026 cannot read in a drawing
opened hidden: with 1.1.1, R2, R3 and R5 could not run on them (6 UNVERIFIABLE). With 1.1.3, R2 is
checked, R3 is UNVERIFIABLE only for the view holding the tolerance, and R5 for its sheet. In all, 148
errors and 27 unverifiable results, against 144 and 27 with 1.1.1. The 4 new errors: 2 dangling
dimensions on `gtolwitnessline` (its model is missing; the active drawing reports them too) and 2 sheets
of `cabinet_bath` without a tolerance note.

## Compatibility

- **SOLIDWORKS 2020 or later:** every API member used is available in 2020 according to the API help.
  16 old members carry no version line in the SOLIDWORKS 2026 API help and are marked as "not proven" in
  API_USED.md.
- **Tested on SOLIDWORKS 2024 SP1** (1.1.1) **and SOLIDWORKS 2026** (1.1.2 and 1.1.3: the 8 trap drawings and the 20 sample drawings). Not tested on 2020 to 2023 or 2025.
- **Windows 10/11, x64, .NET Framework 4.8.**

DrawCheck ships **no SOLIDWORKS file**: the interop DLLs are loaded from the SOLIDWORKS installed on
the PC, found in the registry.

## Install

1. Download `DrawCheck-1.1.3.zip` from the [Releases](../../releases) page and unzip it anywhere.
   No installer and no admin rights are needed.
2. Run `DrawCheck.exe` with the same rights as SOLIDWORKS: both normal, or both "as administrator".

To build from source you need the .NET 8 SDK and SOLIDWORKS 2020 or later (1.1.3 was built with 2026), whose interop DLLs are referenced at
build time. Another install folder can be passed with `-p:SolidWorksDir=...`:

```powershell
dotnet build DrawCheck.sln -p:Platform=x64
dotnet test tests\DrawCheck.Tests\DrawCheck.Tests.csproj -p:Platform=x64 --filter "Category!=SolidWorks"
```

## Use

- **Check active drawing:** open a drawing in SOLIDWORKS, then click the button. Double-click a result
  line to select the item in SOLIDWORKS.
- **Check folder…:** choose a folder, with **Include subfolders** ticked or not. Click a line to see its
  detail; double-click it to open the drawing in SOLIDWORKS. **Cancel** stops after the current drawing.
- **Export report:** HTML for one drawing. For a folder, HTML plus a CSV that uses the Windows list
  separator, so it opens in columns in Excel.

A one-page guide in French is in [USAGE.md](USAGE.md).

## Configure

`drawcheck.config.json`, next to the exe, is read at start-up. It is checked strictly: a misspelled key
is an error, so a typo can never switch a check off silently.

```json
{
  "R1": { "enabled": true, "properties": [
      { "name": "Description", "source": "model" },
      { "name": "DrawnBy",     "source": "drawing" },
      { "name": "Revision",    "source": "both" } ] },
  "R2": { "enabled": true },
  "R3": { "enabled": true },
  "R4": { "enabled": true },
  "R5": { "enabled": true, "keywords": [ "ISO 2768", "GENERAL TOLERANCES", "TOLÉRANCES GÉNÉRALES" ] }
}
```

## Known limits

- **R1:** a property defined both for the file and for the configuration, with different values, is
  UNVERIFIABLE. A sheet showing several models, whose sheet properties name no view, is UNVERIFIABLE.
- **R2:** hole callouts are UNVERIFIABLE for replaced text, because the API cannot read it; their
  override is still checked.
- **R4:** the parts inside an assembly view are not checked (UNVERIFIABLE).
- **R5:** only notes are read, not text in blocks or tables.
- **Folder mode:** SOLIDWORKS fails to read the annotations of a view holding a **geometric tolerance**
  when the drawing is opened hidden (seen with SOLIDWORKS 2026). R3 then says UNVERIFIABLE for that view,
  and R5 too if no tolerance note is found elsewhere on the sheet: check that drawing with
  **Check active drawing**.

## Roadmap

- **R6:** model features without any dimension in the drawing.
- **Assemblies:** check the parts inside assembly views, and load assemblies that are not in memory.

## Test drawings

The trap drawings are described in [testdata/TEST_DRAWINGS.md](testdata/TEST_DRAWINGS.md) (French),
with their expected results in `testdata/expected.json`. The SOLIDWORKS files themselves are not in
the repository: SOLIDWORKS stores the absolute path of the PC they were saved on.

## License

MIT, see [LICENSE](LICENSE). SOLIDWORKS is a trademark of Dassault Systèmes; this project is not
affiliated with Dassault Systèmes.

---

Developed with Claude Code. Specification, test design and validation by Salym Boumedj, mechanical engineer.
