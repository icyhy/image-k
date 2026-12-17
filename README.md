# ImageK

[English](README.en.md) | 简体中文

## 介绍

1. ImageK 是一个开源软件项目，将 ImageJ 1.x 代码尽可能基于 .NET 平台实现，前期尽量保留 ImageJ 的原始代码特色和功能，代码的命名和注释也直接来自 ImageJ 的原始代码，便于两个版本的代码进行比对和参考；
2. ImageJ 是一个应用非常广泛的开源图像处理软件，基于 ImageJ 拥有良好的生态、大量的插件和不少衍生版本，但是 .NET 平台缺少类似的开源软件，因此 ImageK 希望能作为一套参考代码，帮助致力于 .NET 平台上图像处理应用开发的人；
3. ImageK 第一个阶段的目标是实现 ImageJ 1.x 版本的大部分功能（不包括第三方插件），ImageJ 升级到 2.0 版本后在架构上有了不小的改动，未来也会在基础能力完善后考虑进一步的架构演化与扩展。

---

## 当前移植进度与基线

| 维度 | 当前状态 |
|---|---|
| 参考基准 | `ImageJ 1.54` 核心源码（目标运行平台：`.NET 6 WinForms`） |
| 核心业务类覆盖率 | **304 / 352（86.4%）** |
| 自动化回归测试 | **457 / 457 全部通过**（`dotnet build` 0 错误） |
| 详细清单与后续计划 | 见 [docs/porting-checklist-and-plan.md](docs/porting-checklist-and-plan.md)（阶段一～七已完成，阶段八～九待续） |

---

## 目录结构

- `ImageK/` — 核心工程源码与解决方案（`ImageK.sln`）
- `test/ImageK.Tests/` — 零第三方依赖自动化回归测试集（457 个用例）
- `docs/` — 功能移植盘点清单与阶段规划文档

---

## 快速开始

在 `ImageK/` 目录下执行编译与全量回归测试：

```powershell
cd ImageK
dotnet build ImageK.sln
dotnet run --project ../test/ImageK.Tests/ImageK.Tests.csproj
```

---

## 更新日志（Changelog）

### 2026-12（阶段一～阶段七系统移植里程碑）

已完成 `ImageJ 1.54` 阶段一至阶段七的核⼼能力移植与回归验证（核心业务类 **304 / 352**，自动化测试 **457 / 457** 通过）：

- **阶段七：技术债回填、可视化分析、3D/正交视图与批处理工具（7.1～7.3）**
  - **7.3 批处理与目录/工具基础**：移植 `WildcardMatch`、`ThreadUtil`、`DirectoryChooser`、`ListVirtualStack`、`BatchProcessor`（文件夹宏与虚拟栈模式）、`BatchConverter`、`BatchMeasure`、`NextImageOpener`、`RoiReader`、`XY_Reader`；补齐 `IJ.getDirectory`、`OpenDialog.lookupPathVariable`、`Recorder.recordPath`、`Analyzer.setMeasurement`/`displayResults()`、`ProgressBar.setBatchMode`、`GenericDialog.getNextText`，修复 `ImageStack`/`VirtualStack`/`PlotVirtualStack` 虚方法重写，并接入 `File > Open Next` 与 `Process > Batch` 4 项命令。
  - **7.2c 3D 投影与正交视图**：移植 `Projector`（X/Y/Z 三轴、Nearest Point/Brightest Point/Mean Value、透明度/景深/Z 插值/RGB/超栈）与 `Orthogonal_Views`（8/16/32 位与超栈三视图切片、`rotateYZ`/`flipXZ`、`|OV|` 十字 Overlay、WinForms/无头双模式），补齐 `ImageCanvas.setCustomRoi`/`getCustomRoi`。
  - **7.2b 核心交互与分析可视化**：移植 `LUT_Editor`（含 `LutColorPanel` 与 `Recorder.suspendRecording`/`resumeRecording`）、`CalibrationBar`、`SurfacePlotter`、`GelAnalyzer`，接入 `Analyze > Surface Plot...` 与 `Analyze > Gels` 菜单，并实现 `ImageCanvas.renderToGraphics` 与 `ImagePlus.flatten()`。
  - **7.2a 菜单直达分析、LUT 与栈扩展**：移植 `FloatArray`、`LutApplier`、`LutViewer`、`FractalBoxCounter`、`LineGraphAnalyzer`、`RGBStackSplitter`、`Duplicater`、`Coordinates`、`Grid`、`ChannelArranger`、`GroupedZProjector`、`StackInserter`、`StackMaker`、`StackPlotter`、`CircularRoiMaker`，补齐菜单与 `ImageWindow.setNextLocation`，并修复 `ByteProcessor.isBinary`、`ZProjector.RayFunction`、`ImageProcessor.setRoi(Rectangle.Empty)` 与 `ChannelSplitter.split` 等问题。
  - **7.1 存量 `shortcut:` 回填**：补齐 `ImageMath` 宏表达式求值、`CurveFitter` 自定义宏方程拟合、`CompositeImage` 在拼接/拉直/转换链路中的保留、`Calibrator` 绘图与均値接口、`Analyzer.drawLabels` 及 `GenericDialog.addSlider`。

- **阶段六：ImageJ Macro 宏语言系统（6.1～6.2）**
  - 完整移植宏词法、字节码与递归下降解释器（`MacroConstants`、`Symbol`、`Variable`、`Program`、`Tokenizer`、`Interpreter`、`Functions` 及 `Math.*`/`Array.*`/`String.*`/`File.*`/`Table.*`/`Roi.*`/`Stack.*`/`Overlay.*`/`Property.*`/`Image.*`/`IJ.*`/`Fit.*`/`List.*`/`Ext.*`/`Dialog.*`/`Color.*`/`Plot.*` 等命名空间）。
  - 移植 `ResultsTableMacros`、`MacroRunner`、`StartupRunner`、`FunctionFinder`、`Debugger`、`MacroExtension`、`Macro_Runner`、`MacroInstaller`、`MacroToolRunner`，完善 `Editor`、`Recorder` 与 `Plugins > Macros` 菜单闭环。

- **阶段五：交互面板、工具与窗口组织（5.1～5.3）**
  - 完成 `CompositeImage` 多通道融合与 `CompositeConverter`、`RGBStackConverter`。
  - 移植 `ThresholdAdjuster`、`ColorThresholder`、`Channels`、`ColorPicker`、`PasteController`、`Fitter`、`SyncWindows` 及 6 类通用对话框；移植 `Zoom`、`WindowOrganizer`、`SimpleCommands`、`Options`、`CommandFinder`、`Arrow` 与 5 个 `PlugInTool`；完善 `Menus.updateMenus()` 与 `Window` 窗口列表联动。

- **阶段四：栈/超栈工具、选区增强、校准分析与频域/3D 滤波（4.1～4.4）**
  - 完成 `StackEditor`、`ImagesToStack`、`SubstackMaker`、`SubHyperstackMaker`、`Concatenator`、`StackCombiner`、`StackReducer`、`HyperStackMaker`、`HyperStackConverter`、`HyperStackReducer`、`Animator`、`Slicer`、`Stack_Statistics`、`StackLabeler`。
  - 升级 `Wand` 与 `ShapeRoi(GeneralPath)`，补全 `ThresholdToSelection`，移植 `BinaryInterpolator`、`SpecifyROI`、`RoiInterpolator`、`Straightener`、`RoiProperties`、`OverlayLabels`、`OverlayCommands`。
  - 移植 `ScaleDialog`、`ImageProperties`、`IJMath`、`Minimizer`、`CurveFitter`、`Calibrator`、`Distribution`、`ParticleAnalyzer`；完成 `FHT`、`FFT`、`FFTFilter`、`FFTCustomFilter`、`FFTMath`、`Filters3D`、`GaussianBlur3D`。

- **阶段三：命令分发、菜单体系与常用文件格式读写（3.1～3.3）**
  - 修复 `Prefs.cs` 与 `Menus.cs` 菜单注册表，打通 `IJ.run` 宏选项自动应答与 TIFF 栈读写。
  - 移植 `PNG_Writer`、`JpegWriter`、`BMP_Writer`/`BMP_Reader`、`PGM_Reader`、`TextEncoder`、`ImportDialog`、`Raw`、`StackWriter`、`RoiWriter`、`XYWriter`、`XYCoordinates`、`TextWriter`、`TextFileReader`。

- **阶段二：图像类型转换、几何变换与核心空域滤镜（2.1～2.5）**
  - 打通 `8-bit`、`16-bit`、`32-bit`、`8-bit Color`、`RGB Color`、`RGB Stack`、`HSB Stack`、`HSB (32-bit)`、`Lab Stack` 全量互转（`ImageConverter`、`StackConverter`、`Converter`、`MedianCut`、`ColorSpaceConverter`）。
  - 补齐几何变换（`Transformer`、`StackReverser`、`Rotator`、`Translator`、`CanvasResizer`、`Binner`）及核心滤波（`ImageMath`、`GaussianBlur`、`ImageCalculator`、`ContrastEnhancer`、`RankFilters`、`UnsharpMask`、`Shadows`、`SaltAndPepper`、`BinaryProcessor` + `FloodFiller` + `Binary`、`BackgroundSubtracter`）。

- **阶段一：底层像素处理器、位复制与基础统计（1.1～1.6）**
  - 补齐 `ShortProcessor`、`ByteProcessor`、`FloatProcessor`、`ColorProcessor`、`StackProcessor`、`ShortBlitter`、`ColorBlitter`、`TypeConverter` 与 `FloatStatistics`/`ColorStatistics`/`EllipseFitter` 等基础统计能力。

### 早期开发历史

#### 2024-06-12

- 增加 ScaleBar 等功能，字体显示等尚未完善
- 增加 MonitorEvent，MonitorMemory 等插件

#### 2024-02-04

- 支持打开 png、jpg 等格式图像
- imageInfo 等基本功能
- tif 文件保存功能

#### 2023-11-02

- ROI Manager 相关基本功能，如加载保存 ROI 等

#### 2023-02-16

- 支持打开 16bit 灰度图像，项目开始

---

## 开源协议（License）

本项目与上游 **ImageJ 1.x** 保持相同的公有领域（**Public Domain**）开源发布原则，采用 [The Unlicense](LICENSE) 将代码释出至公共领域，任何人均可自由复制、修改、分发和商用，无版权限制，不作任何担保。

> 上游参考：[ImageJ Disclaimer / Public Domain](https://imagej.nih.gov/ij/disclaimer.html)
