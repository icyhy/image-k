# ImageK 功能移植程度盘点清单与分阶段实现计划

> 对照基准：`src-ref/ImageJ`（ImageJ 1.54 核心源码）  
> 目标工程：`ImageK/`（.NET 6 WinForms）与 `test/ImageK.Tests/`（零依赖回归测试集）  
> 更新日期：2026-12-17

---

## 一、整体移植现状总览

### 1. 量化基线

| 维度 | 参考源码 (`src-ref/ImageJ/ij`) | 当前实现 (`ImageK/ImageK`) | 覆盖率 / 状态 |
|---|---:|---:|---|
| 核心业务类（排除第三方 `Stitching`） | 352 个 `.java` | 339 个同名对应 `.cs`（初始 161，累计新增 178） | **96.3%**（可移植有效类 **339 / 339 = 100%**） |
| 菜单注册项健康度（`Prefs.cs` / `Menus.cs`） | 约 240 项内置菜单命令 | 已接入 `File>New`（含 `Text Window`/`Table...`）/`Open Next`/`Page Setup...`/`Print...`/`Import`（含 `URL...`/`AVI...`/`Stack From List...`/`XY Coordinates...`）/`Save As`（含 `Gif...`/`AVI...`/`PGM...`/`FITS...`）、`Edit>Selection`/`Options`、`Image>Type`/`Adjust`/`Color`/`Properties...`/`Rename...`/`Stacks`/`Stacks>Tools`/`Hyperstacks`/`Transform`/`Zoom`/`Overlay`、`Process>Noise`/`Shadows`/`Binary`/`Math`/`FFT`/`Filters`/`Batch`、`Analyze>Analyze Particles...`/`Distribution...`/`Set Scale...`/`Calibrate...`/`Surface Plot...`/`Gels`/`Tools`、`Plugins>Macros`/`Shortcuts`/`Utilities`/`New_`、`Window` 窗口菜单及 `Help` | **阶段一～9.1 全量桌面与核心菜单命令可用** |
| 显式未实现断点（`NotImplementedException`） | — | 已实现阶段 8.3 全库清零：覆盖 `Plot`、`PlotDialog`/`PlotContentsDialog`、`Shape`/`Line2D`/`RectangularShape`/`GeneralPath`/`Polygon`/`BasicStroke`/`Area` 通用多边形布尔、`ShapeRoi`/`Roi`/`RoiBrush`/`EllipseRoi`/`ImageCanvas`/`NewImage`/`RandomAccessFile`/`ColorModel`/`ImageReader`/`Opener`/`OpenDialog`/`RoiDecoder`/`ImagePlus`/`LutLoader`/`RoiScaler`/`Scaler`/`FolderOpener`/`RoiManager` | **0 处**（已 100% 清零并加自动化守卫） |
| 自动化测试基线（`test/ImageK.Tests`） | — | **496 个回归用例**（初始 356，累计新增 140） | **496 / 496 全部通过**，`dotnet build` 0 错误 |

### 2. 分包移植进度明细（按完成度排序）

| Java 包 | 已建类 / 总类数 | 比例 | 已移植核心能力 | 主要缺口与未移植模块 |
|---|---:|---:|---|---|
| `ij.text` | 3 / 3 | 100.0% | `TextWindow`、`TextPanel`、`TextCanvas` | 少量剪贴板/打印细节 `todo` |
| `ij.process` | 33 / 33 | 100.0% | `ImageProcessor`、`ByteProcessor`、`ShortProcessor`、`FloatProcessor`、`ColorProcessor`、`FHT`（1D/2D 快速哈特利变换与功率谱）、`AutoThresholder`、`ImageStatistics`、`ByteStatistics`、`ShortStatistics`、`FloatStatistics`、`ColorStatistics`、`StackStatistics`、`EllipseFitter`、`TypeConverter`、`ImageConverter`、`StackConverter`、`MedianCut`、`ColorSpaceConverter`、`StackProcessor`（含 3D 椭球核滤波）、`ByteBlitter`、`ShortBlitter`、`FloatBlitter`、`ColorBlitter`、`BinaryProcessor`、`FloodFiller`、`BinaryInterpolator`、`LUT`、`PolygonFiller`、`DownsizeTable`、`FloatPolygon` | 个别边缘方法仍有局部待补逻辑 |
| `ij.macro` | 15 / 15 | 100.0% | `MacroConstants`、`Symbol`、`Variable`、`Program`、`Tokenizer`、`Interpreter`、`Functions`（含 `Math`/`Array`/`String`/`File`/`Table`/`Roi`/`Stack`/`Overlay`/`Property`/`Image`/`IJ`/`Fit`/`List`/`Ext`/`Dialog`/`Color`/`Plot` 命名空间与 `.NET` 反射 `call()`）、`MacroRunner`、`StartupRunner`、`FunctionFinder`、`Debugger`、`MacroExtension`、`ExtensionDescriptor`、`MacroException`、`ReturnException` | 已全部补齐（点号命名空间 `shortcut:` 已清零，含 `StartupMacros` 兼容回归集） |
| `ij.measure` | 8 / 8 | 100.0% | `Calibration`、`ResultsTable`（含 `getTableAsImage`、`createTableFromImage`、`applyMacro`、`sort`）、`ResultsTableMacros`、`Measurements`、`Minimizer`、`CurveFitter`（全部 25 种内置函数 + `UserFunction`）、`SplineFitter`、`UserFunction` | 全部核心类已建立 |
| `ij.plugin.tool` | 7 / 7 | 100.0% | `PlugInTool`、`MacroToolRunner`、`ArrowTool`、`BrushTool`、`OverlayBrushTool`、`PixelInspectionTool`、`RoiRotationTool` | 已全部建立对应实现 |
| `ij.plugin.frame` | 16 / 16 | 100.0% | `RoiManager`、`Recorder`、`Editor`（含 `Debugger`/`#include`/`Run`/`Install`）、`ContrastAdjuster`、`ThresholdAdjuster`、`ColorThresholder`、`Channels`、`ColorPicker`、`PasteController`、`Fitter`、`SyncWindows`、`LineWidthAdjuster`、`MemoryMonitor`、`Commands`、`PlugInFrame`、`PlugInDialog` | 全部核心面板类已建立（`Fonts` 对应实现为 `ij.plugin.Text`） |
| `ij.gui` | 46 / 49 | 93.9% | `Roi`、`OvalRoi`、`EllipseRoi`、`Line`、`Arrow`（5 种箭头样式与双箭头/轮廓）、`PolygonRoi`、`FreehandRoi`、`PointRoi`、`RotatedRectRoi`、`TextRoi`、`ImageRoi`、`ShapeRoi`、`RoiProperties`、`RoiBrush`、`Wand`、`NewImage`、`Overlay`、`ProfilePlot`、`Plot`/`PlotWindow`/`PlotDialog`/`PlotContentsDialog`、`HistogramWindow`、`GenericDialog`、`ColorChooser`、`YesNoCancelDialog`、`SaveChangesDialog`、`MessageDialog`、`WaitForUserDialog`、`HTMLDialog`、`GUI`、`ImageCanvas`（Zoom 缩放与工具钩子）、`ImageWindow`、`StackWindow`、`ToolBar`（含 `addMacroTool`） | 仅余 AWT 专属布局/按钮：`ImagePanel`、`ImageLayout`、`TrimmedButton`（均 N/A） |
| `ij`（根包） | 19 / 20 | 95.0% | `IJ`（含 `runMacro`/`runMacroFile`/`openAsString`/`saveString`/`recording`）、`Macro`、`Menus`（含 `updateMenus()`、`Image>Zoom`、`Window` 与 `Plugins>Macros` 菜单管理）、`Prefs`、`ImagePlus`、`CompositeImage`（Sum/Max/Color/Composite 合成与 LUT 映射）、`ImageStack`、`VirtualStack`、`WindowManager`（含 `putBehind`）、`Undo`、`Executer`、`LookUpTable`、`ImageListenerAdapter`、`OtherInstance`（单实例回环通信）、`ImageK` 主窗体（快捷键派发与拖放支持） | 仅余 `ImageJApplet`（Web Applet 专属 N/A） |
| `ij.io` | 18 / 20 | 90.0% | `TiffDecoder`、`TiffEncoder`、`TextEncoder`、`ImportDialog`、`FileInfo`、`FileOpener`、`FileSaver`、`ImageReader`、`ImageWriter`、`Opener`、`RoiDecoder`、`RoiEncoder`、`OpenDialog`、`SaveDialog`、`BitBuffer`、`RandomAccessStream`、`DirectoryChooser`、`DragAndDropHandler` | 仅余 JVM 专属：`LogStream`、`PluginClassLoader`（均 N/A） |
| `ij.plugin.filter` | 41 / 41 | 100.0% | 包含原有全部图像处理/格式/栈/超栈/分析/3D 滤波/窗口插件，以及新增 `Analyzer`、`LutApplier`、`LutViewer`、`FractalBoxCounter`、`LineGraphAnalyzer`、`RGBStackSplitter`、`Duplicater`、`Benchmark`、`Info`、`Printer`、`AVI_Writer` 等 | 已全部建立对应实现 |
| `ij.plugin` | 124 / 130 | 95.4% | 包含原有全部图像处理/格式/栈/超栈/分析/3D 滤波/窗口插件，以及阶段六～9.1 新增 `Macro_Runner`、`MacroInstaller`、`Coordinates`、`Grid`、`ChannelArranger`、`GroupedZProjector`、`StackInserter`、`StackMaker`、`StackPlotter`、`CircularRoiMaker`、`LUT_Editor`、`CalibrationBar`、`SurfacePlotter`、`GelAnalyzer`、`Projector`、`Orthogonal_Views`、`ListVirtualStack`、`BatchProcessor`、`BatchConverter`、`BatchMeasure`、`NextImageOpener`、`RoiReader`、`XY_Reader`、选项与热键、`AboutBox`、`BrowserLauncher`、`JavaProperties`、`ThreadLister`、`CommandLister`、`NewPlugin`、`ScreenGrabber`、`Benchmark`、`ControlPanel`、`GIF_Reader`、`GifWriter`、`FITS_Reader`、`FITS_Writer`、`PNM_Writer`、`URLOpener`、`DragAndDrop`，以及完整深化后的 `AVI_Reader`、`DICOM` | 仅余 JVM/脚本扩展专属类（均 N/A） |
| `ij.util` | 9 / 10 | 90.0% | `Tools`、`ArrayUtil`、`IJMath`、`StringSorter`、`DicomTools`、`FontUtil`、`FloatArray`、`WildcardMatch`、`ThreadUtil` | **未移植**：`Java2`（JVM 专属 N/A） |

---

## 二、已解决的历史关键阻塞点

1. **底层像素处理器与几何断点**：已清除 `ShortProcessor`、`ByteProcessor`、`FloatProcessor`、`ColorProcessor`、`StackProcessor`、`TypeConverter`、`ShapeRoi`、`ThresholdToSelection`、`Wand`、`NewImage` 中的全部未实现异常，修复 `Roi.setLocation` 误置零多边形选区尺寸、`Colors` 十六进制格式串与 `LutLoader` 文件不存在抛异常问题。
2. **`Image > Type` 类型转换体系**：已完整打通单图与栈的 `8-bit`、`16-bit`、`32-bit`、`8-bit Color`、`RGB Color`、`RGB Stack`、`HSB Stack`、`HSB (32-bit)`、`Lab Stack` 全量互转。
3. **命令调度、菜单表与常用文件格式闭环**：已打通 `IJ.run(...)` 宏选项自动应答、菜单子项注册及 TIFF/PNG/JPEG/BMP/PGM/RAW/Text/LUT/ROI/XY 读写闭环。
4. **非线性拟合、颗粒分析与频域/3D 滤波闭环**：已完成 `Minimizer` + `CurveFitter`、`Calibrator`、`Distribution`、`ParticleAnalyzer`、`FHT` + `FFT`/`FFTFilter`/`FFTCustomFilter`/`FFTMath` 及 `Filters3D` + `GaussianBlur3D`，阶段一～阶段四核心分析链路全部打通。
5. **交互面板、窗口缩放、交互工具与菜单闭环**：已完成 `CompositeImage` 多通道渲染、`CompositeConverter`、`RGBStackConverter`、6 类 GUI 对话框、6 类交互面板（含 `SyncWindows`）、`Zoom`/`WindowOrganizer`/`SimpleCommands`/`Options`/`CommandFinder`、`Arrow`（5 种样式）与 5 个 `PlugInTool`，以及 `Menus.updateMenus()` 与 `Window` 菜单联动。
6. **ImageJ Macro 宏语言与脚本工具闭环**：已完成 `Tokenizer`/`Program`/`Symbol`/`Variable` 词法与字节码体系、`Interpreter` 递归下降解释器、`Functions` 与各点号命名空间函数库、`ResultsTable.applyMacro` + `ResultsTableMacros`、`Macro_Runner`、`MacroInstaller`、`MacroToolRunner`、`Editor`（含 `#include` 展开与调试接口）及 `Recorder`/`Plugins>Macros` 菜单闭环。

### 二（续）、阶段六后深度盘点：剩余缺口与技术债画像

1. **未移植类精分（13 个未移植类 = 0 个可移植目标 + 13 个 JVM/AWT 专属类）**
   - **已移植同名业务类**：**339 / 352（96.3%）**，**可移植有效类覆盖率已达 339 / 339（100%）**。
   - **13 个 Java/AWT/JVM 专属不需 1:1 移植类（标记 N/A）**：`ImageJApplet`、`Java2`、`PluginClassLoader`、`ClassChecker`、`Compiler`、`PluginInstaller`、`ImageJ_Updater`、`JavaScriptEvaluator`、`PlugInInterpreter`、`LogStream`、`ImageLayout`、`ImagePanel`、`TrimmedButton`。
2. **菜单注册与断链收口**：8.1～9.1 已连通 `Edit > Options`、`Plugins > Shortcuts`、`Plugins > Utilities`、`Help`、全部主流格式读写路由（`GIF`/`FITS`/`PGM`/`PNM`/`AVI`/`DICOM`/`URL`）、Plot 交互对话框及主窗体快捷键/拖放与 `WindowManager.putBehind`；同时 `Hotkeys`、`AVI_Reader`、`DICOM`、`GZIPInputStream`、`ImageK`、`Editor` 与 `Recorder` 均已脱离薄弱桩或异常断点。
3. **存量 `shortcut:` 技术债**：阶段 7.1 已回填核心插件链路，阶段 9.2 已将 `Macros/Functions.Namespaces.cs` 剩余 7 处 `shortcut:` 全部清零，全库 `ImageK/ImageK` 仅余 4 处性能优化/平台渲染 `shortcut:` 备注（[Arrow.cs](file:///e:/xcode/image-k/ImageK/ImageK/Gui/Arrow.cs#L230)、[HTMLDialog.cs](file:///e:/xcode/image-k/ImageK/ImageK/Gui/HTMLDialog.cs#L101)、[PlugInFilterRunner.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/Filter/PlugInFilterRunner.cs#L311)、[RankFilters.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/Filter/RankFilters.cs#L287)，另有 1 处 UI 文本 `(shortcut: alt+y)`）。
4. **显式未实现断点（`NotImplementedException`）**：已在阶段 8.3 **彻底清零（0 处）**，并在 [Phase8HardeningAndPlotDialogsTests.cs](file:///e:/xcode/image-k/test/ImageK.Tests/Plugin/Phase8HardeningAndPlotDialogsTests.cs) 中设置全库自动化守卫。
5. **其余精简/适配器类**：`IntProcessor`(23.8%)、`CommandFinder`(26.1%)。

---

## 三、分阶段移植路线图与执行清单

遵循“**先底层非 UI 核心、再高频算法与插件命令、后复杂交互面板与宏系统**”的依赖顺序，前期阶段一～阶段六已全部完成；结合阶段六后深度盘点，补充**阶段七～阶段九**继续向全功能对齐推进，每完成一批均以 `test/ImageK.Tests` 自动化测试与 `dotnet build` 验证。

### 阶段一：底层像素处理器与核心链路收口（P0）
- [x] **1.1 `ShortProcessor` 缺口补齐**：已移除 `convolve3x3` 残留异常；补齐 `flipVertical`、`threshold`、`scale`、`convolve`、`noise`、`medianFilter`、`copyBits`。
- [x] **1.2 `ByteProcessor` / `FloatProcessor` / `TypeConverter` 缺口补齐**：已实现 `ByteProcessor.convolve`、`FloatProcessor.copyBits`（并补齐 `ImageProcessor` 14 个数学运算虚方法与 `FloatProcessor` 多态 `override`）、`TypeConverter.convertRGBToFloat`。
- [x] **1.3 `ColorProcessor` HSB 与亮度通道**：已实现 `getHSB(byte[])`、`getHSB(float[])`、`setHSB(byte[])`、`setHSB(float[])`、`getBrightness`、`setBrightness`。
- [x] **1.4 `StackProcessor` 几何与位复制扩展**：已补齐 `flipHorizontal`、`invert`、`crop`、`rotateRight`、`rotateLeft`、`copyBits`，并打通 `Overlay.rotate`。
- [x] **1.5 `ShortBlitter` 与 `ColorBlitter` 移植**：已新增 `ShortBlitter.cs` 与 `ColorBlitter.cs`（含 `ColorModel.getRGB`），打通 16-bit 与 RGB 图像的 `copyBits` 混合模式。
- [x] **1.6 基础统计收口**：已移植 `FloatStatistics`、`ColorStatistics`、`EllipseFitter`，补全 `ImageStatistics` 与 `ShortStatistics`，修复 `ByteStatistics` 偏度/峰度溢出。

### 阶段二：图像类型转换、基础变换与高频滤镜（P0～P1）
- [x] **2.1 图像与栈类型转换（已全部完成）**：已移植 `ImageConverter`、`StackConverter`、`Converter`、`MedianCut`、`ColorSpaceConverter`。
- [x] **2.2 几何变换插件（已全部完成）**：已补全 `Transformer`、`StackReverser`、`Rotator`、`Translator`、`CanvasResizer`、`Binner`。
- [x] **2.3 像素数学运算与高斯模糊收口（已全部完成）**：已移植 `ImageMath`（18 个命令），补齐 `GaussianBlur.blur1Direction` 多线程卷积与 `DialogListener`。
- [x] **2.4 图像间计算与对比度增强（已全部完成）**：已移植 `ImageCalculator` 与 `ContrastEnhancer`。
- [x] **2.5 核心空域与形态学滤镜（已全部完成）**：已移植 `RankFilters`、`UnsharpMask`、`Shadows`、`SaltAndPepper`、`BinaryProcessor` + `FloodFiller` + `Binary` 及 `BackgroundSubtracter`。

### 阶段三：命令分发、菜单体系与常用文件格式闭环（P1）
- [x] **3.1 修复 `Prefs.cs` 与 `Menus.cs` 菜单命令表（已全部完成）**：已修复双逗号 `,,`、小写命名空间、快捷键剥离与重复初始化问题，接入核心菜单。
- [x] **3.2 打通 `IJ.run` 与 TIFF 保存/重开闭环（已全部完成）**：已实现 `IJ.run` 系列重载、`GenericDialog`/`SaveDialog` 宏自动应答与 TIFF 栈完整读写。
- [x] **3.3 补齐常用图像格式读写插件（已全部完成）**：已移植 `PNG_Writer`、`JpegWriter`、`BMP_Writer`/`BMP_Reader`、`PGM_Reader`、`TextEncoder`、`ImportDialog` + `Raw`、`StackWriter`、`RoiWriter`、`XYWriter`、`XYCoordinates`、`TextWriter`、`TextFileReader`。

### 阶段四：栈工具、选区增强、测量校准与颗粒分析（P1～P2）
- [x] **4.1 栈与超栈操作插件（已全部完成）**：已移植 `StackEditor`、`ImagesToStack`、`SubstackMaker`、`SubHyperstackMaker`、`Concatenator`、`StackCombiner`、`StackReducer`、`HyperStackMaker`、`HyperStackConverter`、`HyperStackReducer`、`Animator`、`Slicer`、`Stack_Statistics`、`StackLabeler`，补齐 `IJ.createImage(..., c, z, t)` 与 `IJ.createHyperStack`。
- [x] **4.2 选区与 Overlay 命令（已全部完成）**：已升级 `Wand`（16-bit/32-bit/RGB 容差追踪与内孔剔除），补全 `ThresholdToSelection` + `ShapeRoi(GeneralPath)`，移植 `BinaryInterpolator`、`SpecifyROI`、`RoiInterpolator`、`Straightener`、`RoiProperties`、`OverlayLabels`、`OverlayCommands`，完善 `Colors.decode`/`colorToString` 与 `RoiManager` 协同接口。
- [x] **4.3 空间/灰度校准与颗粒分析（已全部完成）**：已移植 `ScaleDialog`（`Set Scale...`）、`ImageProperties`（`Image > Properties...`）、`IJMath`、`Minimizer`、完整 `CurveFitter`、`Calibrator`（`Analyze > Calibrate...`）、`Distribution`（`Analyze > Distribution...`）与 `ParticleAnalyzer`（`Analyze > Analyze Particles...`）。
- [x] **4.4 频域处理与 3D 滤波（已全部完成）**：已移植 `FHT`、`FFT`、`FFTFilter`（`Bandpass Filter...`）、`FFTCustomFilter`（`Custom Filter...`）、`FFTMath`（`FD Math...`）、`ArrayUtil`、完整 `Filters3D`（3D Mean/Median/Min/Max/Variance）与 `GaussianBlur3D`（`Gaussian Blur 3D...`）。

### 阶段五：交互面板（Frame/Dialog/Tool）与窗口组织（P2）
- [x] **5.1 核心交互面板（已全部完成）**：已移植 `ThresholdAdjuster`、`ColorThresholder`、`Channels`、`ColorPicker`、`PasteController`、`Fitter`，以及 `CompositeConverter`、`RGBStackConverter`、6 类通用对话框（`ColorChooser`、`YesNoCancelDialog`、`SaveChangesDialog`、`MessageDialog`、`WaitForUserDialog`、`HTMLDialog`），完善 `SyncWindows` 与 `CompositeImage` 多通道显示并修正绿色通道 `Color.Lime` 映射。
- [x] **5.2 窗口与选项工具（已全部完成）**：已移植 `Zoom`、`WindowOrganizer`（Cascade/Tile/Show All）、`SimpleCommands`、`Options`、`CommandFinder`、`Arrow`（5 种样式与多子路径 `ShapeRoi`）及 `ArrowTool`、`BrushTool`、`OverlayBrushTool`、`PixelInspectionTool`、`RoiRotationTool`，补齐 `GUI`、`ImageCanvas` 缩放与工具钩子、`ImageWindow`/`StackWindow` 尺寸测量、`ResultsTable` 图像互转及 `Prefs` 透明色/反转选项。
- [x] **5.3 GUI 细节完善（已全部完成）**：已完善 `Menus.updateMenus()`（勾选当前 `Image>Type` 与 `Window` 活动窗口）、`addWindowMenuItem`/`updateWindowMenuItem`/`removeWindowMenuItem`、`Image>Zoom` 与 `Image>Rename...` 菜单接入、快捷键转换 `convertShortcutToCode` 及 `ScaleBar` 字体绘制细节。

### 阶段六：ImageJ Macro 宏语言与脚本系统（P3）
- [x] **6.1 词法语法与运行时基础（已全部完成）**：已移植 `MacroConstants`、`Symbol`、`Variable`、`Program`、`Tokenizer`、`MacroException`、`ReturnException`、`Debugger`、`MacroExtension`、`ExtensionDescriptor`。
- [x] **6.2 解释器与内置函数库（已全部完成）**：已完整移植 `Interpreter`、`Functions`（含 `Math.*`/`Array.*`/`String.*`/`File.*`/`Table.*`/`Roi.*`/`Stack.*`/`Overlay.*`/`Property.*`/`Image.*`/`IJ.*`/`Fit.*`/`List.*`/`Ext.*`/`Dialog.*`/`Color.*`/`Plot.*`）、`MacroRunner`、`StartupRunner`、`FunctionFinder`、`ResultsTable.applyMacro`、`ResultsTableMacros`，并打通 `Macro_Runner`、`MacroInstaller`、`MacroToolRunner`、`Editor`、`Recorder` 及 `IJ.runMacro`/`Menus.getMacrosMenu()` 闭环。

---

## 四、后续移植阶段规划（阶段七～阶段九）

### 阶段七：菜单断链收口、存量 `shortcut:` 回填与核心分析/批处理插件（P1）
- [x] **7.1 存量 `shortcut:` 回填与通用能力解阻（已全部完成）**：已回填 `ImageMath`（宏表达式求值）、`CurveFitter`（自定义宏拟合方程）、`Concatenator`/`HyperStackConverter`/`Straightener`（`CompositeImage` 集成）、`StackConverter`（`CompositeConverter` 集成）、`FFT` + `GUI.showCompositeAdvisory`、`Calibrator`（`Fitter.plot` 与 `Analyzer.getUMeans`）；完善 `GenericDialog.addSlider`（消除 `RankFilters`/`Rotator`/`Translator` 降级）并解注 `Analyzer.drawLabels`（消除 `RoiProperties`/`OverlayLabels` 降级）。
- [x] **7.2a 菜单直达分析、LUT、坐标与栈扩展插件（14 + 1 类，已全部完成）**：已移植 `FloatArray`、`LutApplier`、`LutViewer`、`FractalBoxCounter`、`LineGraphAnalyzer`、`RGBStackSplitter`、`Duplicater`、`Coordinates`、`Grid`、`ChannelArranger`、`GroupedZProjector`、`StackInserter`、`StackMaker`、`StackPlotter`、`CircularRoiMaker`，补齐 `Menus.cs` 5 项菜单入口与 `ImageWindow.setNextLocation`，并顺带修复 `ByteProcessor.isBinary` 缺 `override`、`ZProjector.RayFunction.postProcess` 缺 `virtual`/`override`、`ImageProcessor.setRoi(Rectangle.Empty)` 与 `ChannelSplitter.split` 通道拆分。
- [x] **7.2b 大型交互/标尺/凝胶/3D/正交视图插件（阶段 7.2b 4 类已全部完成）**：已移植 `LUT_Editor`（含 `LutColorPanel` 与 `Recorder.suspendRecording`/`resumeRecording`）、`CalibrationBar`（含 `|CB|` Overlay、`Separate Image` `CBar` 与实时预览对话框）、`SurfacePlotter` 与 `GelAnalyzer`（含 `PlotsCanvas` 泳道分析），接入 `Analyze > Surface Plot...` 与 `Analyze > Gels` 菜单，并实现 `ImageCanvas.renderToGraphics` 与 `ImagePlus.flatten()`（清除该断点）。
- [x] **7.2c 3D 投影与正交视图插件（2 类，已全部完成）**：已移植 `Projector`（支持 X/Y/Z 三轴、Nearest Point/Brightest Point/Mean Value、透明度阈值、不透明度混合、表面/内部深度衰减、Z 轴插值、RGB 栈及多时间帧超栈投影）与 `Orthogonal_Views`（支持 8/16/32 位、RGB 与超栈三视图同步切片、`rotateYZ`/`flipXZ`、`|OV|` 十字线 Overlay、`ImageListener`/`CommandListener` 联动与 WinForms/无头双模式），配套补齐 `ImageCanvas.setCustomRoi`/`getCustomRoi`。
- [x] **7.3 批处理与目录/工具基础（10 类，已全部完成）**：已移植 `WildcardMatch`、`ThreadUtil`、`DirectoryChooser`、`ListVirtualStack`、`BatchProcessor`（文件夹宏与虚拟栈模式）、`BatchConverter`、`BatchMeasure`、`NextImageOpener`、`RoiReader`、`XY_Reader`；配套补齐 `ImageStack`/`VirtualStack`/`PlotVirtualStack` 虚方法重写、`IJ.getDirectory`、`OpenDialog.lookupPathVariable`/`getDefaultDirectory`/`setDefaultDirectory(string)`、`Recorder.recordPath`、`Analyzer.setMeasurement`/`displayResults()` 无头保行、`ProgressBar.setBatchMode`、`GenericDialog.getNextText`，并在 `Prefs.cs`/`Menus.cs` 接入 `File > Open Next` 与 `Process > Batch` 4 项命令（**阶段七至此全部完成**）。

### 阶段八：选项工具、格式读写补齐与底层异常清零（P2）
- [x] **8.1a 选项对话框与热键/工具配置（9 类新增 + `Hotkeys` 补全，已全部完成）**：已移植 `AppearanceOptions`、`ArrowToolOptions`、`PointToolOptions`、`RectToolOptions`、`WandToolOptions`（回填 `Wand.autoOutline` 起点追踪清除 `shortcut:`）、`Startup`（回填 `StartupRunner` 清除 `shortcut:`）、`Memory`、`ProxySettings`、`Text`（在 `SimpleCommands("fonts")` 接入）并完整解注补齐 `Hotkeys`（清除 14.6% 桩状态）；配套补齐 `Prefs.setThreads`/`getLocation`、`Menus.getFontSize`/`setFontSize`/`shortcutInUse`/`installPlugin`/`uninstallPlugin`、`Colors.colorToString2`/`getColors`、`GenericDialog.hideCancelButton()`、`IJ.doWand`、`Executer(string)`，并修复 `ToolBar.setRoundRectArcSize`（清除断点）与 `ToolBar.getToolName()`/`IJ.setTool(string)` 空引用保护。
- [x] **8.1b 实用命令、信息、面板、截屏、打印与基准测试（13 类，已全部完成）**：已移植 `Benchmark`（[Plugin/Benchmark.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/Benchmark.cs) 与 [Plugin/Filter/Benchmark.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/Filter/Benchmark.cs)）、`CommandLister`、`Commands`（`Plugin.Frame`）、`ControlPanel`、`NewPlugin`、`ScreenGrabber`、`AboutBox`、`BrowserLauncher`、`JavaProperties`、`ThreadLister`、`Info`、`Printer`；同步补齐 `TextWindow` 无头保护、`WindowManager.nonImageList` 非图像窗体登记、`Menus` 补接 `Help`/`Page Setup...`/`Print...` 与 `getPlugins()`、`Prefs.getImagesURL()`/`getControlPanelProperties()` 与 `New_`/`Table...` 注册、`GenericDialog.enableYesNoCancel`、`ImageCanvas.hideZoomIndicator`、`ImageWindow.centerNextImage`、`ImageProcessor.setRandomSeed` 及 `IJ.URL2`/`IJ.getFullVersion`（**阶段 8.1 至此全部完成**）。
- [x] **8.2 图像与视频格式扩展（7 类 + 2 桩深化，已全部完成）**：已移植 `GIF_Reader`、`GifWriter`、`FITS_Reader`、`FITS_Writer`、`PNM_Writer`、`URLOpener` 与 [Filter/AVI_Writer.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/Filter/AVI_Writer.cs)；全面深化 [AVI_Reader.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/AVI_Reader.cs)（AVI 1.0/2.0、VirtualStack、未压缩/YUV/PNG/JPEG 帧）与 [DICOM.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/DICOM.cs)（拆分 [DicomDictionary.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/DicomDictionary.cs)，支持单/多帧、`RescaleSlope`/`Intercept`、`RGB_PLANAR` 与封装 JPEG/压缩语法校验）；同步实现 [GZIPInputStream.cs](file:///e:/xcode/image-k/ImageK/ImageK/Java/GZIPInputStream.cs)（清除 3 处 `NotImplementedException`）、[ImageReader.cs](file:///e:/xcode/image-k/ImageK/ImageK/IO/ImageReader.cs)（`GRAY64_FLOAT` 与 `RGB_PLANAR`）、[Opener.cs](file:///e:/xcode/image-k/ImageK/ImageK/IO/Opener.cs) 全格式路由/`OpenURL`/`convertGrayJpegTo8Bits`、[FileSaver.cs](file:///e:/xcode/image-k/ImageK/ImageK/IO/FileSaver.cs) `FITS_Writer` 类名修正及 `ImagePlus(string pathOrURL)` 构造函数。
- [x] **8.3 `NotImplementedException` 清零与底层硬化（2 类 + 全库异常清零，已全部完成）**：已移植 [PlotDialog.cs](file:///e:/xcode/image-k/ImageK/ImageK/Gui/PlotDialog.cs) 与 [PlotContentsDialog.cs](file:///e:/xcode/image-k/ImageK/ImageK/Gui/PlotContentsDialog.cs)，补齐 `Plot.clone`/`makeHighResolution`/`PlotProperties`/`PlotObject` 克隆与序列化、新增 [ShapeGeometryHelper.cs](file:///e:/xcode/image-k/ImageK/ImageK/Java/ShapeGeometryHelper.cs) 将 `Area.cs` 扩展至通用平面安排多边形布尔与曲线路径展平、`BasicStroke.createStrokedShape`、`GeneralPath`/`Polygon` 矩形包含与相交、`ShapeRoi` 曲线展平与 `contains`、`Roi` 插值/圆角/组色/点迭代器、`RoiBrush`、`EllipseRoi.nudgeCorner`、`ImageCanvas.resizeCanvas`、`NewImage.createIntImage`、`RandomAccessFile`、`ColorModel.GetR/G/B`、`ImageReader` (`zipUncompress`/`readJPEG`)、`Opener` (`openCachedImage`/`openFFT`/`deserialize`)、`OpenDialog.jOpen`、`RoiDecoder.getImageRoi`、`ImagePlus` (`getPixel`/`getValueAsString`)、`LutLoader.spectrum`、`RoiScaler.scaleShape`、`Scaler.record`、`FolderOpener`/`RoiManager` 事件与 `Recorder.fixString`，并清除 5 处过时注释，**全库 `NotImplementedException` 彻底清零（`0` 处）**（**阶段八至此全部完成**）。

### 阶段九：桌面主窗体交互完善、宏深化与平台边界收口（P3）
- [x] **9.1 主窗体与编辑器/录制器深化（4 类 + 3 桩升级，已全部完成）**：已移植 [DragAndDrop.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/DragAndDrop.cs)、[DragAndDropHandler.cs](file:///e:/xcode/image-k/ImageK/ImageK/IO/DragAndDropHandler.cs)、[OtherInstance.cs](file:///e:/xcode/image-k/ImageK/ImageK/OtherInstance.cs)（基于本机回环 TCP + 令牌校验）与 [ImageListenerAdapter.cs](file:///e:/xcode/image-k/ImageK/ImageK/ImageListenerAdapter.cs)（含 `ImageListener.imageSaved` 默认实现与 `ImagePlus` 通知）；全面深化 [ImageK.cs](file:///e:/xcode/image-k/ImageK/ImageK/ImageK.cs)（`getPort`/`setPort`/`getArgs`/`doCommand`/快捷键派发/拖放接入/`WindowManager.putBehind`）、[Editor.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/Frame/Editor.cs)（菜单栏/`open`/`save`/`saveAs`/`revert`/`find`/`gotoLine`/注释与控制符清理/单步调试 `debug`）与 [Recorder.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/Frame/Recorder.cs)（多参数 `record` 重载/`recordOption`/`recordRoi`/`saveCommand`/脚本模式与配色录制），可移植有效类覆盖率已达 **339 / 339（100%）**，全量原类覆盖率 **96.3%**。
- [x] **9.2 宏函数全量兼容与 .NET 平台边界确认（已全部完成）**：已将 [Functions.Namespaces.cs](file:///e:/xcode/image-k/ImageK/ImageK/Macros/Functions.Namespaces.cs) 中 7 处 `shortcut:` 全部清零（补齐 `Math.*`、`Array.*`、`File.*` 含句柄 I/O 与 `print(f, ...)`、`IJ.*` 含 `pad`/`deleteRows`/`renameResults`/`checksum`、`RoiManager.*` 与 [RoiManager.cs](file:///e:/xcode/image-k/ImageK/ImageK/Plugin/Frame/RoiManager.cs) 解注方法、`Overlay.*` 绘图与查界操作、`Plot.*` 属性/矢量/直方图操作，以及基于 `.NET` 反射的 `call()`），配套补齐 `Tools.getHash`/`copyFile`、`IJ.openUrlAsString`/`deleteRows`/`renameResults`/`append`、`Overlay.createStackOverlay` 与 `Plot.removeNaNs`；新增 [Phase9MacroCompatibilityTests.cs](file:///e:/xcode/image-k/test/ImageK.Tests/Macros/Phase9MacroCompatibilityTests.cs)（含 `StartupMacros` 兼容回归集），并确认 `ImageJApplet`、`Java2`、`PluginClassLoader`、`ClassChecker`、`Compiler`、`PluginInstaller`、`ImageJ_Updater`、`JavaScriptEvaluator`、`PlugInInterpreter`、`LogStream`、`ImageLayout`、`ImagePanel`、`TrimmedButton` 共 13 个 Java/AWT/JVM 专属类标记为平台不适用（N/A）。可移植有效类覆盖率达 **339 / 339（100%）**，全量原类覆盖率 **96.3%**（**阶段九及全量规划至此全部完成**）。
