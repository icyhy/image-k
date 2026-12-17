# ImageK

English | [简体中文](README.md)

## Overview

ImageK is an open-source .NET (C# / WinForms) port of **ImageJ 1.x** (`ImageJ 1.54` reference).  
It preserves the original ImageJ architecture, class/method naming, and comments as closely as possible so developers can cross-reference Java and .NET implementations side by side and use ImageK as a practical reference codebase for scientific image processing on .NET.

## Current Porting Progress

- **Reference Baseline**: `ImageJ 1.54` core source (excluding third-party `Stitching`)
- **Core Class Coverage**: **339 / 352 (96.3%)** — **339 / 339 (100%)** of portable ImageJ core classes implemented (remaining 13 classes are Java Applet/AWT/JVM-specific and marked N/A)
- **NotImplementedException Count**: **0** across the entire `ImageK` codebase (verified with automated repository guard test)
- **Regression Test Suite**: **496 / 496 tests passing** (`dotnet build` 0 errors)
- **Detailed Inventory & Roadmap**: See [docs/porting-checklist-and-plan.md](docs/porting-checklist-and-plan.md) (Phases 1–9 completed)

## Repository Layout

- `ImageK/` — Main .NET 6 WinForms solution (`ImageK.sln`) and ported codebase
- `test/ImageK.Tests/` — Zero-dependency automated regression test suite (496 test cases)
- `docs/` — Porting checklist, gap analysis, and phased roadmap

## Build & Test

Run from the `ImageK/` directory:

```powershell
cd ImageK
dotnet build ImageK.sln
dotnet run --project ../test/ImageK.Tests/ImageK.Tests.csproj
```

## Changelog Highlights

### 2026-12 — Phases 1–9 Full Core Porting Milestone

Completed all portable core classes and planned phases (`ImageJ 1.54`, **339 / 352 (96.3%)** total / **100%** portable core classes, **0** `NotImplementedException`s, **496 / 496** regression tests passing):

- **Phase 9 (Desktop Main Form, Full Macro Compatibility & Platform Boundary Closure)**:
  - **9.2**: Cleared all remaining namespace `shortcut:` gaps in `Functions.Namespaces.cs` (`Math.*`, `Array.*`, `File.*` including `"~0~"` handle I/O & `print(f, ...)`, `IJ.*` including `checksum`/`deleteRows`/`renameResults`, `RoiManager.*` with un-commented `RoiManager` operations, `Overlay.*`, `Plot.*`), implemented .NET reflection-based `call()`, added `StartupMacros` compatibility tests, and finalized the 13 N/A Java/AWT/JVM class boundaries.
  - **9.1**: Ported `DragAndDrop`, `DragAndDropHandler`, `OtherInstance` (loopback TCP + token IPC), and `ImageListenerAdapter` (`imageSaved` notification); deepened `ImageK` main form (`doCommand`, key dispatch, `WindowManager.putBehind`), `Editor` (menus, save/revert, find/goto, comment/zapGremlins, step `debug`), and `Recorder` (multi-arg `record`, `saveCommand`, ROI & script modes).
- **Phase 8 (Options, Extended Formats & Exception Zeroing)**:
  - **8.3**: Ported `PlotDialog` and `PlotContentsDialog`, added `ShapeGeometryHelper` generalized planar boolean operations for `Area`, filled all remaining `ShapeRoi`/`Roi`/`RandomAccessFile`/`ImageReader`/`Opener`/`RoiDecoder` stubs, and eliminated every `NotImplementedException` (0 remaining, guarded by automated test).
  - **8.2**: Ported `GIF_Reader`, `GifWriter`, `FITS_Reader`, `FITS_Writer`, `PNM_Writer`, `URLOpener`, and `Filter/AVI_Writer`; deepened `AVI_Reader`, `DICOM` (`DicomDictionary`), `GZIPInputStream`, and `Opener` routing.
  - **8.1**: Ported 9 options plugins + full `Hotkeys`, plus `Benchmark`, `CommandLister`, `Commands`, `ControlPanel`, `NewPlugin`, `ScreenGrabber`, `AboutBox`, `BrowserLauncher`, `JavaProperties`, `ThreadLister`, `Info`, and `Printer`.

- **Phase 1 (Core Pixel Processors & Statistics)**: Completed `ShortProcessor`, `ByteProcessor`, `FloatProcessor`, `ColorProcessor`, `StackProcessor`, `ShortBlitter`, `ColorBlitter`, `TypeConverter`, `FloatStatistics`, `ColorStatistics`, `EllipseFitter`.
- **Phase 2 (Image Type Conversions, Geometry & Filters)**: Full conversions across 8/16/32-bit, Indexed Color, RGB, HSB, HSB32, and Lab stacks (`ImageConverter`, `StackConverter`, `Converter`, `MedianCut`, `ColorSpaceConverter`); geometric transforms (`Transformer`, `StackReverser`, `Rotator`, `Translator`, `CanvasResizer`, `Binner`); spatial/morphological filters (`ImageMath`, `GaussianBlur`, `ImageCalculator`, `ContrastEnhancer`, `RankFilters`, `UnsharpMask`, `Binary`, `BackgroundSubtracter`).
- **Phase 3 (Command Dispatch, Menus & File Formats)**: Wired `IJ.run` macro options, `Menus`/`Prefs` command tables, TIFF stack I/O, and PNG/JPEG/BMP/PGM/RAW/Text/LUT/ROI/XY readers & writers.
- **Phase 4 (Stacks, ROIs/Overlays, Analysis, FFT & 3D Filters)**: Ported stack/hyperstack tools, `Wand`, `ThresholdToSelection`, `ShapeRoi(GeneralPath)`, `CurveFitter`, `Minimizer`, `Calibrator`, `Distribution`, `ParticleAnalyzer`, `FHT`/`FFT*`, `Filters3D`, and `GaussianBlur3D`.
- **Phase 5 (Interactive Panels, Tools & Window Management)**: Added `CompositeImage` rendering, `ThresholdAdjuster`, `ColorThresholder`, `Channels`, `ColorPicker`, `PasteController`, `Fitter`, `SyncWindows`, `Zoom`, `WindowOrganizer`, `CommandFinder`, `Arrow`, 5 `PlugInTool` implementations, and dynamic menu updates.
- **Phase 6 (ImageJ Macro Language)**: Full `Tokenizer`, `Program`, `Interpreter`, built-in `Functions` namespaces, `ResultsTableMacros`, `Macro_Runner`, `MacroInstaller`, `MacroToolRunner`, `Editor`, and `Recorder`.
- **Phase 7 (Backfills, Visualization/Analysis, 3D/Ortho Views & Batch Tools)**:
  - **7.1**: `ImageMath` & `CurveFitter` macro evaluation, `CompositeImage` preservation, `GenericDialog.addSlider`, `Analyzer.drawLabels`.
  - **7.2a–c**: `LUT_Editor`, `CalibrationBar` + `ImagePlus.flatten()`, `SurfacePlotter`, `GelAnalyzer`, `Projector` (`3D Project...`), `Orthogonal_Views`, and 15 LUT/analysis/coordinate/stack plugins.
  - **7.3**: `WildcardMatch`, `ThreadUtil`, `DirectoryChooser`, `IJ.getDirectory`, `ListVirtualStack`, `BatchProcessor`, `BatchConverter`, `BatchMeasure`, `NextImageOpener`, `RoiReader`, and `XY_Reader`.

### Earlier History

- **2024-06-12**: Added `ScaleBar`, `MonitorEvent`, `MonitorMemory`.
- **2024-02-04**: Added PNG/JPEG reading, `ImageInfo`, TIFF saving.
- **2023-11-02**: Added basic `ROI Manager` save/load support.
- **2023-02-16**: Initial commit supporting 16-bit grayscale image loading.

## License

Consistent with **ImageJ 1.x**, ImageK is dedicated to the **Public Domain** under [The Unlicense](LICENSE) (SPDX: `Unlicense`), with no copyright restrictions and provided "as is" without warranty.
