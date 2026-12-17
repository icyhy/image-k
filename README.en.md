# ImageK

English | [简体中文](README.md)

## Overview

ImageK is an open-source .NET (C# / WinForms) port of **ImageJ 1.x** (`ImageJ 1.54` reference).  
It preserves the original ImageJ architecture, class/method naming, and comments as closely as possible so developers can cross-reference Java and .NET implementations side by side and use ImageK as a practical reference codebase for scientific image processing on .NET.

## Current Porting Progress

- **Reference Baseline**: `ImageJ 1.54` core source (excluding third-party `Stitching`)
- **Core Class Coverage**: **304 / 352 (86.4%)**
- **Regression Test Suite**: **457 / 457 tests passing** (`dotnet build` 0 errors)
- **Detailed Inventory & Roadmap**: See [docs/porting-checklist-and-plan.md](docs/porting-checklist-and-plan.md) (Phases 1–7 completed; Phases 8–9 planned)

## Repository Layout

- `ImageK/` — Main .NET 6 WinForms solution (`ImageK.sln`) and ported codebase
- `test/ImageK.Tests/` — Zero-dependency automated regression test suite
- `docs/` — Porting checklist, gap analysis, and phased roadmap

## Build & Test

Run from the `ImageK/` directory:

```powershell
cd ImageK
dotnet build ImageK.sln
dotnet run --project ../test/ImageK.Tests/ImageK.Tests.csproj
```

## Changelog Highlights

### 2026-12 — Phases 1–7 Systematic Porting Milestone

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
