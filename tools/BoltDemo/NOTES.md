# BoltDemo — design notes

C# console tool (same pattern as tools/GenerateTestData: net48, x64, `UsesSolidWorks=true`,
interop references `Private="true"`) that drives the running SOLIDWORKS 2026 (no Toolbox) and writes to
`C:\Users\User\Documents\cad-projects\sw-bolt-demo`:
bolt part, wing nut part, assembly, 3-sheet drawing + PDF, close-up PNG of the engaged thread — same design
as the SolidCraft file `vis_M10_ecrou_papillon.sc`.

## Usage
- `BoltDemo --overwrite`: builds everything in `%TEMP%\BoltDemo-<date>`, then replaces the files of the output
  folder only if all of it succeeded (the previous files are put back on any failure).
- `--models`: parts and assembly only, left in the temporary folder. `--stage`: everything, not published.
  `--publish <folder>`: publishes a staged folder. `--images <folder>`: sheet PNGs of the published drawing.
  `--inspect`: lists the annotations of the drawing (read only). SOLIDWORKS must have no document open.

## State (December 2026)
- Modelled threads (ISO 68-1 profile, 6g / 6H, right-hand, helix + swept cut) in the configuration
  `Detaillee`; cosmetic threads in `Simplifiee` (ISO 6410). Assembly and close-up use `Detaillee`
  (interference 0 mm³), the drawing views `Simplifiee` (models saved with it active while the drawing is made:
  switching a view's configuration afterwards left stale silhouettes and dangling center marks).
- Suppression states are set for a named configuration (`swThisConfiguration` right after
  `AddConfiguration2` went to the other configuration).
- No datum A / total runout on the bolt sheet (standard bolt: ISO 4759-1 grade A); no code reads silhouettes
  (`ISilhouetteEdge` faulted and crashed SOLIDWORKS). Thread callouts are notes with a leader
  (`InsertModelAnnotations3` gives no usable callout).

## Original notes (before the code)
### Environment found
- SOLIDWORKS 2026 running; PowerShell late binding fails (TYPE_E_ELEMENTNOTFOUND): probe from C# only.
- French data present: `C:\ProgramData\SOLIDWORKS\SOLIDWORKS 2026\templates\Pièce.PRTDOT`, `Assemblage.ASMDOT`,
  `Mise en plan.DRWDOT`; sheet format `...\lang\french\sheetformat\a3 - iso.slddrt`;
  BOM template `C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\lang\french\bom-standard.sldbomtbt`.
- GD&T symbols (gtol.sym, ISO library): `<IGTOL-TRUN>` total runout, `<IGTOL-PERP>` perpendicularity,
  `<MOD-DIAM>` diameter.
- Still to probe in C#: open document count, title block `$PRP` names (INote.PropertyLinkedText of the format notes).

### API members checked in interop 34.2
FeatureRevolve2, FeatureCut4, FeatureExtrusion3, FeatureFillet3, InsertFeatureChamfer,
InsertCosmeticThread3(Standard, StandardType, Size, Diameter, EndType, Depth, Note),
ISketchManager.CreateLine/CreateCenterLine, IAssemblyDoc.AddComponent5/AddMate5,
IDrawingDoc.CreateDrawViewFromModelView3/CreateSectionViewAt5/NewSheet4/SetupSheet5/InsertModelAnnotations3,
IView.InsertBomTable4/GetVisibleEntities2/SelectEntity, IModelDocExtension.InsertBOMBalloon2,
IModelDoc2.InsertDatumTag2/InsertNote/AddDimension2, IGtol.SetFrameSymbols2/SetFrameValues2,
IDimensionTolerance.Type/SetValues2/SetFitValues. (No InsertGtol on IModelDocExtension: look on IModelDoc2.)

### Geometry (SOLIDWORKS axis = Y up; SolidCraft Z -> SW Y), mm
- Bolt: revolve on Front plane: flange Ø21.8 y 0..2, shank Ø10 y 0..-40, tip chamfer 1×45°;
  hex 15 AF (flats parallel to X) extruded from Top plane 0..10.4 (merges with flange);
  head chamfer 30° = revolve cut triangle (7.5,10.4) (9.5,10.4) (9.5,9.2453);
  fillets R0.6 under head (circle r5, y0), R0.4 hex-to-flange (6 edges y2), R0.5 flange rim (r10.9, y2).
  Volume before chamfers/fillets 5524.89 mm³ (check). Cosmetic thread M10×1.5-6g from tip edge, b = 26.
- Wing nut: bearing face y=0 (on top), hub cone Ø20 at y0 to Ø17 at y-10; wings 4 thick (z ±2), profile
  (x, -u): (7,1)(13,2.5)(24,10)(24,20)(20,24)(10,24)(7,12) mirrored; R3 at (24,10)(24,20)(20,24) corners;
  hole Ø8.376 (D1) + cosmetic thread M10×1.5-6H through.
- Assembly: nut bearing face 17.25 below the bolt bearing face, coaxial.
- Materials/props: bolt class 8.8 ISO 898-1, nut S235 EN 10025-2, Fe/Zn 8 ISO 4042.
- Drawing content: see the SolidCraft drawing `Vis_M10_ecrou_papillon_plan.pdf` (3 A3 sheets, 2:1, first angle).
