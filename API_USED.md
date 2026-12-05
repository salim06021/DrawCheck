# SOLIDWORKS API members used by DrawCheck

Every member of the SOLIDWORKS API that DrawCheck calls, with its availability as stated by the
official API help. Target: **SOLIDWORKS 2020 or later**, so every member must be available in 2020 or before.

- **List:** taken from the compiled code (every call into `SolidWorks.Interop.sldworks` in the IL of
  `DrawCheck.Core.dll` and `DrawCheck.exe`), so nothing can be missed or invented.
- **Availability:** the "Availability" section of each member's page in the API help installed with
  **SOLIDWORKS 2026** (`api\sldworksapi.chm`, interop 34.2.1.2), copied word for word.
- **Obsolete check:** none of these members is listed in `api\obsoleteapi.chm`.
- Checked on 2026-12-05. Regenerate after any change that adds or removes an API call (see the end of this file).

## Summary

- **55 members**: 39 with an availability line, all **2018 or earlier**; 16 without one (see below).
- No member was introduced after 2020. The newest is `ICustomPropertyManager.Get6` (SOLIDWORKS 2018).

## Members

| Member | Kind | Available since (API help) | Called from |
|---|---|---|---|
| `IAnnotation.GetName` | method | SOLIDWORKS 99, datecode 1999207 | R2ModifiedDimensions, R3DanglingAnnotations |
| `IAnnotation.GetSpecificAnnotation` | method | **not stated** (not proven) | R3DanglingAnnotations, R5ToleranceNote |
| `IAnnotation.GetType` | method | **not stated** (not proven) | R3DanglingAnnotations, R5ToleranceNote, ViewAnnotations |
| `IAnnotation.IsDangling` | method | SOLIDWORKS 2009 FCS, Revision Number 17.0 | R3DanglingAnnotations |
| `IAnnotation.OwnerType` | property | SOLIDWORKS 2005 FCS, Revision Number 13 | R5ToleranceNote |
| `IAnnotation.Select3` | method | SOLIDWORKS 2004 FCS, Revision Number 12 | Selection |
| `ICustomPropertyManager.Get6` | method | SOLIDWORKS 2018 FCS, Revision Number 26.0 | R1TitleBlockProperties |
| `IDisplayDimension.GetAnnotation` | method | SOLIDWORKS 99, datecode 1999207 | R2ModifiedDimensions, R3DanglingAnnotations |
| `IDisplayDimension.GetOverride` | method | SOLIDWORKS 2006 FCS, Revision Number 14.0 | R2ModifiedDimensions |
| `IDisplayDimension.GetOverrideValue` | method | SOLIDWORKS 2006 FCS, Revision Number 14.0 | R2ModifiedDimensions |
| `IDisplayDimension.GetText` | method | **not stated** (not proven) | R2ModifiedDimensions |
| `IDisplayDimension.IsHoleCallout` | method | SOLIDWORKS 2007 FCS, Revision Number 15.0 | R2ModifiedDimensions |
| `IDisplayDimension.ShowDimensionValue` | property | **not stated** (not proven) | R2ModifiedDimensions |
| `IDisplayDimension.Type2` | property | SOLIDWORKS 2004 FCS, Revision Number 12.0 | R2ModifiedDimensions |
| `IDrawingDoc.ActivateSheet` | method | **not stated** (not proven) | Selection |
| `IDrawingDoc.GetCurrentSheet` | method | **not stated** (not proven) | Selection |
| `IDrawingDoc.GetSheetNames` | method | **not stated** (not proven) | DrawingContext |
| `IDrawingDoc.GetViews` | method | SOLIDWORKS 2009 FCS, Revision Number 17.0 | DrawingContext |
| `IDrawingDoc.Sheet` | property | SOLIDWORKS 2010 FCS, Revision Number 18.0 | DrawingContext |
| `IFeature.GetOwnerFeature` | method | SOLIDWORKS 2006 FCS, Revision Number 14.0 | R4UnderDefinedSketches |
| `IFeature.GetSpecificFeature2` | method | SOLIDWORKS 2004 FCS, Revision Number 12.0 | R4UnderDefinedSketches |
| `IFeature.GetTypeName2` | method | SOLIDWORKS 2008 FCS, Revision Number 16.0 | R4UnderDefinedSketches |
| `IFeature.Name` | property | **not stated** (not proven) | R4UnderDefinedSketches |
| `IFeatureManager.GetFeatures` | method | SOLIDWORKS 2006 FCS, Revision Number 14.0 | R4UnderDefinedSketches |
| `IModelDoc2.Extension` | property | SOLIDWORKS 2003 FCS, Revision Number 11.0 | R1TitleBlockProperties, Selection |
| `IModelDoc2.FeatureManager` | property | SOLIDWORKS 2003 FCS, Revision Number 11.0 | R4UnderDefinedSketches |
| `IModelDoc2.GetConfigurationNames` | method | SOLIDWORKS 2001Plus FCS, Revision Number 10.0 | DrawingContext |
| `IModelDoc2.GetPathName` | method | SOLIDWORKS 2001Plus FCS, Revision Number 10.0 | DrawingContext, Selection |
| `IModelDoc2.GetSaveFlag` | method | SOLIDWORKS 2001Plus FCS, Revision Number 10.0 | FolderCheck |
| `IModelDoc2.GetTitle` | method | SOLIDWORKS 2001Plus FCS, Revision Number 10.0 | DrawingContext, FolderCheck, MainForm, Selection, ViewInfo |
| `IModelDoc2.GetType` | method | SOLIDWORKS 2001Plus FCS, Revision Number 10.0 | DrawingContext, R4UnderDefinedSketches |
| `IModelDocExtension.CustomPropertyManager` | property | SOLIDWORKS 2007 FCS, Revision Number 15.0 | R1TitleBlockProperties |
| `IModelDocExtension.SelectByID2` | method | SOLIDWORKS 2005 FCS, Revision Number 13.0 | Selection |
| `INote.GetText` | method | **not stated** (not proven) | R3DanglingAnnotations, R5ToleranceNote |
| `ISheet.CustomPropertyView` | property | SOLIDWORKS 2001Plus SP5, Revision Number 10.5 | R1TitleBlockProperties |
| `ISheet.GetName` | method | **not stated** (not proven) | Selection |
| `ISheet.SheetFormatVisible` | property | SOLIDWORKS 2004 FCS, Revision Number 12.0 | R5ToleranceNote |
| `ISketch.GetConstrainedStatus` | method | SOLIDWORKS 2000 FCS, Revision Number 8.0 | R4UnderDefinedSketches |
| `ISldWorks.ActivateDoc3` | method | SOLIDWORKS 2012 FCS, Revision Number 20.0 | MainForm |
| `ISldWorks.ActiveDoc` | property | **not stated** (not proven) | MainForm, Selection |
| `ISldWorks.CloseDoc` | method | **not stated** (not proven) | DrawingContext, FolderCheck |
| `ISldWorks.DocumentVisible` | method | **not stated** (not proven) | DrawingContext, FolderCheck |
| `ISldWorks.GetDocumentCount` | method | SOLIDWORKS 2009 FCS, Revision Number 17.0 | FolderCheck |
| `ISldWorks.GetDocumentVisible` | method | SOLIDWORKS 2008 FCS, Revision Number 16.0 | DrawingContext, FolderCheck |
| `ISldWorks.GetOpenDocumentByName` | method | SOLIDWORKS 2000 FCS, Revision Number 8.0 | DrawingContext, FolderCheck, MainForm |
| `ISldWorks.OpenDoc6` | method | SOLIDWORKS 2001Plus FCS, Revision Number 10.0 | DrawingContext, FolderCheck, MainForm |
| `ISldWorks.RevisionNumber` | method | **not stated** (not proven) | MainForm |
| `IView.GetAnnotations` | method | SOLIDWORKS 2005 FCS, Revision Number 13.0 | ViewAnnotations |
| `IView.GetBaseView` | method | SOLIDWORKS 2001Plus FCS, Revision Number 10.0 | DrawingContext |
| `IView.GetDisplayDimensions` | method | SOLIDWORKS 2009 SP1, Revision Number 17.1 | ViewAnnotations |
| `IView.GetName2` | method | SOLIDWORKS 2005 FCS, Revision Number 13.0 | DrawingContext |
| `IView.GetReferencedModelName` | method | **not stated** (not proven) | DrawingContext |
| `IView.ReferencedConfiguration` | property | **not stated** (not proven) | DrawingContext |
| `IView.ReferencedDocument` | property | SOLIDWORKS 2004 FCS, Revision Number 12.0 | DrawingContext |
| `IView.Type` | property | SOLIDWORKS 99, datecode 1999207 | DrawingContext |

## Members without an availability line (16)

Their help page exists in the 2026 help but has no "Availability" section. They belong to the oldest
part of the API (the application, document, sheet, note and annotation basics) and nothing in the help
says they were added recently, but their 2020 availability is **not proven** by the help:

- `IAnnotation.GetSpecificAnnotation`
- `IAnnotation.GetType`
- `IDisplayDimension.GetText`
- `IDisplayDimension.ShowDimensionValue`
- `IDrawingDoc.ActivateSheet`
- `IDrawingDoc.GetCurrentSheet`
- `IDrawingDoc.GetSheetNames`
- `IFeature.Name`
- `INote.GetText`
- `ISheet.GetName`
- `ISldWorks.ActiveDoc`
- `ISldWorks.CloseDoc`
- `ISldWorks.DocumentVisible`
- `ISldWorks.RevisionNumber`
- `IView.GetReferencedModelName`
- `IView.ReferencedConfiguration`

To prove it, check them in a SOLIDWORKS 2020 API help or interop DLL.

## Values compared with what the API returns

Documented in the 2026 help:

- `IFeature.GetTypeName2`: `"ProfileFeature"`, `"3DProfileFeature"` (sketches), `"FlatPattern"` (owner of the
  automatic sheet-metal sketches), all in the table of the `GetTypeName2` page.
- `IModelDocExtension.SelectByID2` type `"DRAWINGVIEW"`: listed in `swSelectType_e` (`swSelDRAWINGVIEWS`).
- COM ProgID `SldWorks.Application`, read with `Marshal.GetActiveObject` (`SwConnection`).

## Enumerations (`SolidWorks.Interop.swconst`)

Compiled into DrawCheck as plain numbers. The help gives no version for enumerations; none of the values
below is marked obsolete in the 2026 help (other values of `swFileLoadError_e` and `swOpenDocOptions_e` are).

- `swAnnotationOwner_e`: `swAnnotationOwner_DrawingTemplate`
- `swAnnotationType_e`: `swBlock`, `swCenterLine`, `swCenterMarkSym`, `swCThread`, `swCustomSymbol`, `swDatumOrigin`, `swDatumTag`, `swDatumTargetSym`, `swDisplayDimension`, `swDowelSym`, `swGTol`, `swLeader`, `swNote`, `swRevisionCloud`, `swSFSymbol`, `swTableAnnotation`, `swWeldBeadSymbol`, `swWeldSymbol`
- `swConstrainedStatus_e`: `swAutosolveOff`, `swFullyConstrained`, `swInvalidSolution`, `swNoSolution`, `swOverConstrained`, `swUnderConstrained`, `swUnknownConstraint`
- `swCustomInfoGetResult_e`: `swCustomInfoGetResult_CachedValue`, `swCustomInfoGetResult_NotPresent`, `swCustomInfoGetResult_ResolvedValue`
- `swDimensionTextParts_e`: `swDimensionTextCalloutAbove`, `swDimensionTextCalloutBelow`, `swDimensionTextPrefix`, `swDimensionTextSuffix`
- `swDimensionType_e`: `swArcLengthDimension`, `swDiameterDimension`, `swDiametricLinearDimension`, `swHorLinearDimension`, `swHorOrdinateDimension`, `swLinearDimension`, `swOrdinateDimension`, `swRadialDimension`, `swRadialLinearDimension`, `swVertLinearDimension`, `swVertOrdinateDimension`, `swZAxisDimension`
- `swDocumentTypes_e`: `swDocASSEMBLY`, `swDocDRAWING`, `swDocPART`
- `swDrawingViewTypes_e`: `swDrawingSheet`
- `swFileLoadError_e`: `swFileNotFoundError`, `swFileWithSameTitleAlreadyOpen`, `swFutureVersion`
- `swOpenDocOptions_e`: `swOpenDocOptions_ReadOnly`, `swOpenDocOptions_Silent`

## Regenerate

1. Build in Release, then dump the IL: `ilspycmd --ilcode -r "<SOLIDWORKS>\api\redist" <bin>\DrawCheck.Core.dll` (same for `DrawCheck.exe`).
2. List every `[SolidWorks.Interop.sldworks]SolidWorks.Interop.sldworks.<Interface>::<member>` reference.
3. Decompile the help: `hh.exe -decompile help sldworksapi.chm`, then read the "Availability" section of
   `SolidWorks.Interop.sldworks~SolidWorks.Interop.sldworks.<Interface>~<Member>.html`.
4. Look each member up in `obsoleteapi.chm` the same way.
