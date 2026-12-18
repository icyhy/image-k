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
| 核心业务类覆盖率 | **339 / 352（96.3%）**（可移植有效类 **339 / 339 = 100%**，其余 13 个为 Java Applet/AWT/JVM 专属 N/A 类） |
| 显式未实现断点（`NotImplementedException`） | **0 处**（已 100% 清零并配备自动化守卫） |
| 多态虚方法隐藏缺陷（`CS0114` / `CS0108`） | **0 处**（`dotnet build` 0 隐藏警告 + 反射自动化守卫） |
| 自动化回归测试 | **505 / 505 全部通过**（`dotnet build` 0 错误） |
| 详细清单与后续计划 | 见 [docs/porting-checklist-and-plan.md](docs/porting-checklist-and-plan.md)（阶段一～阶段十一已完成，阶段十二～十四方法级深化规划推进中） |

---

## 目录结构

- `ImageK/` — 核心工程源码与解决方案（`ImageK.sln`）
- `test/ImageK.Tests/` — 零第三方依赖自动化回归测试集（505 个用例）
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

### 2026-12（阶段十～阶段十一：多态修复、核心算法打通与方法级深化）

在全量可移植核心类覆盖基础上开展方法级交叉审计并完成阶段十、阶段十一补齐，全库 `NotImplementedException` 与 `CS0114`/`CS0108` 虚方法隐藏警告均维持 **0 处**，自动化测试增至 **505 / 505 全部通过**：

- **阶段十一：核心图像算法、虚拟栈/ZIP 与选区变换插件全链路打通（11.1～11.3）**
  - **11.3 选区与图像变换插件补齐**：解注并打通 `RoiEnlarger`（正负像素膨胀/收缩）、`Selection`（`createMask`/`createMaskFromThreshold`/`makeBand`/`addToRoiManager`/`Fit Circle`/`Rotate`/`Translate` 联动）、`Duplicator`（超栈范围提取、`straightenRotatedRect`、`recordCrop`、`ignoreNextSelection` 与 `cropOverlay`）、`Resizer`/`Scaler`（Overlay 裁剪缩放与 `CompositeImage.copyLuts`）、`Clipboard`（STA 线程安全的系统剪贴板图像/文本读写与内部剪贴板展示）、`Colors`（`PlugIn` 对话框与 RGB/Hex/光谱波长转换）及 `Convolver.dialogItemChanged`。
  - **11.2 虚拟栈与 ZIP 读写打通**：实现 `FileOpener.openProcessor` 与 `revertToSaved`，解注 `FileInfoVirtualStack`（`getProcessor`/`getSize`/`getSliceLabel`/`deleteSlice`/`getDirectory`/`getFileName` 虚方法重写与键查找保护），完善 `FileSaver.saveAsZip` 与 `Opener.openZip`/`openMultiple`（打通 TIFF ZIP 与多 ROI ZIP 导入 `RoiManager` 闭环）。
  - **11.1 `MaximumFinder` 与 `EDM` 全链路打通**：恢复 `MaximumFinder` 实现 `ExtendedPlugInFilter` 与 `DialogListener`（支持 6 种输出模式、`getMaxima`、1D 峰值检测与分水岭分割），解注 `EDM`（`makeFloatEDM`/`make16bitEDM`/`toEDM`/`toWatershed`/`run`），打通 `Distance Map`、`Ultimate Points`、`Watershed` 与 `Voronoi`，配套新增 `Phase11AlgorithmsVirtualStackAndSelectionTests`。

- **阶段十：C# 多态虚方法派发修复与底层核心模型补齐（10.1～10.3）**
  - **10.3 核心门面 API 补齐**：补齐 `ImagePlus`（`lockSilently`/`isLockedByAnotherThread`/`updateVirtualSlice`/`setDisplayMode`/`setActiveChannels`/`setSliceWithoutUpdate`/`createRoiMask`/`createThresholdMask`/`getAllStatistics`/`revert`/`toggleOverlay`/`resize`）、`IJ`（选区绘制/`resetMinAndMax`/前背景色/`setSlice`/`openVirtual`/`getLuts`/事件监听/`setProperty`/`getProperty`/`wrongType`）、`Undo.saveOverlay`、`Executer`（监听/重复命令/`loadLut`）、`StackWindow.setSlidersEnabled` 与 `Menus.getImageJMenu`。
  - **10.2 `IntProcessor`、`AutoThresholder` 与 `ImageProcessor` 补齐**：完整实现 32-bit 整型像素处理器 `IntProcessor`，补齐 `AutoThresholder`（`IJDefault`/`Huang2`/`bilevel`/`setBilevelSubractOne`）及 `ImageProcessor`（`hideProgress`/`isThreshold`/`isKillable`/`isGrayscale`）。
  - **10.1 清零全库 `CS0114`/`CS0108` 多态隐藏缺陷**：系统修复 `Roi`、`ImageProcessor`、`ImageStack`/`VirtualStack`、`ImageCanvas`/`PlotCanvas`、`ImageWindow`/`HistogramWindow`、`Recorder`、`Rectangle2D.Double` 派生链的 `virtual`/`override` 与 `new` 声明，完善 `PlotCanvas.isFrozen`、`ShapeRoi.draw` 与 `ImageRoi.draw`，并新增 `Phase10PolymorphismAndCoreModelTests`（含反射多态隐藏守卫）。

### 2026-12（阶段一～阶段九全量核心移植里程碑）

已完成 `ImageJ 1.54` 阶段一至阶段九的全量可移植核心能力移植与回归验证（核心业务类 **339 / 352（96.3%）**，可移植有效类 **339 / 339 = 100%**，全库 `NotImplementedException` **0 处**，自动化测试 **496 / 496** 全部通过）：

- **阶段九：桌面主窗体交互完善、宏全量兼容与平台边界收口（9.1～9.2）**
  - **9.2 宏函数全量兼容与平台边界确认**：将 `Macros/Functions.Namespaces.cs` 中全部 7 处 `shortcut:` 清零，补齐 `Math.*`（含 `erf`/`round`/`map`/`constrain`）、`Array.*`（`sequence`/`invert`/`delete`/`filter`/`findMaxima`/`findMinima`/`fourier`/`getVertexAngles`/`show`）、`File.*`（含 `open`/`print(f, ...)`/`close` 文件句柄 I/O、`openDialog`/`openSequence`/`openUrlAsString`/`copy`/`rename`/`dateLastModified`）、`IJ.*`（`pad`/`deleteRows`/`renameResults`/`maxMemory`/`checksum`）、`RoiManager.*`（同步解注 `RoiManager` 选中/分组/位置/缩放/旋转/平移/删除/`multiCrop` 方法）、`Overlay.*` 与 `Plot.*` 全量子命令，并实现基于 `.NET` 反射的 `call()`；新增 `StartupMacros` 兼容回归集与全套命名空间深度测试，明确 13 个 Java/AWT/JVM 专属 N/A 类边界。
  - **9.1 主窗体与编辑器/录制器深化**：移植 `DragAndDrop`、`DragAndDropHandler`、`OtherInstance`（本机回环 TCP + 令牌校验单实例通信）与 `ImageListenerAdapter`（含 `ImageListener.imageSaved` 事件通知）；深化 `ImageK` 主窗体（端口/参数/`doCommand`/快捷键派发/拖放接入/`WindowManager.putBehind`）、`Editor`（菜单栏/打开保存还原/查找跳行/注释与控制符清理/单步调试 `debug`）及 `Recorder`（多参数 `record` 重载/`recordOption`/`recordRoi`/`saveCommand`/多脚本模式与配色录制）。

- **阶段八：选项工具、格式读写扩展与底层异常清零（8.1～8.3）**
  - **8.3 `NotImplementedException` 清零与底层硬化**：移植 `PlotDialog` 与 `PlotContentsDialog`，新增 `ShapeGeometryHelper` 扩展 `Area` 通用平面安排多边形布尔与曲线展平，打通 `BasicStroke.createStrokedShape`、`ShapeRoi`、`Roi` 插值/圆角、`EllipseRoi`、`RandomAccessFile`、`ImageReader`、`Opener`、`RoiDecoder` 等全部残留断点，全库 `NotImplementedException` 彻底清零（`0` 处）并设全库自动化守卫。
  - **8.2 图像与视频格式扩展**：移植 `GIF_Reader`、`GifWriter`、`FITS_Reader`、`FITS_Writer`、`PNM_Writer`、`URLOpener` 与 `Filter/AVI_Writer`；深化 `AVI_Reader`（AVI 1.0/2.0、`VirtualStack`、压缩帧）、`DICOM`（拆分 `DicomDictionary`，支持多帧与斜率截距）及 `GZIPInputStream`，打通 `Opener` 全格式路由与 `ImageReader` `GRAY64_FLOAT`/`RGB_PLANAR`。
  - **8.1 选项对话框、热键、工具与信息面板**：移植 `AppearanceOptions`、`ArrowToolOptions`、`PointToolOptions`、`RectToolOptions`、`WandToolOptions`、`Startup`、`Memory`、`ProxySettings`、`Text` 并解注补全 `Hotkeys`；移植 `Benchmark`（插件/滤镜双入口）、`CommandLister`、`Commands`、`ControlPanel`、`NewPlugin`、`ScreenGrabber`、`AboutBox`、`BrowserLauncher`、`JavaProperties`、`ThreadLister`、`Info`、`Printer`，接入 `Edit > Options`、`Plugins > Shortcuts/Utilities` 与 `Help` 菜单链路。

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
