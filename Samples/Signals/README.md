# BVE 6 信号灯与站台发车计时器

## LED 信号灯

下载并解压 [BER_Halo_BVE6_v1_2.zip](BER_Halo_BVE6_v1_2.zip)。其中包含 75 个灯具状态模型、56 个远景光晕模型、贴图、结构物表和信号显示表。另附 v1.1 对照模型。点亮的灯具本体自带近景柔光，远景光晕由信号显示表中紧随其后的空键行指定。19 个熄灯状态不发光。

| 类型 | 对应模型或键 | 布局 |
| --- | --- | --- |
| 二灯位矮型 | `ber_d2` | 上绿、下红，显示编号 0 红、1 绿 |
| 三灯位矮型 | `ber_d3` | 上黄、中绿、下红，显示编号 0 红、1 黄、2 绿 |
| 矮型进路表示器 | `Drawing_BJA1` 至 `Drawing_BJA4` | 一至四灯图纸版 |
| 三方向进路表示器 | `BJA4_` 和 `Wide_` | 紧凑和宽间距两套，各有左、右、下、左下、右下、左右下六种 |
| 组合示例 | `ber_combo` | 主灯上绿与左白灯同时点亮，另有全灭状态 |

在已有线路中，复制 `Structures/BER_Halo`，把 `AppendStructures.txt` 和 `AppendSignals.txt` 分别追加到已有结构物表和信号显示表。文件路径以表所在目录为准。请勿重复加载同一张表。信号键应按线路实际闭塞编号配置，接入前核对所用显示，包括熄灭及特殊编号。包内示例没有自动改写线路的 CBTC 灯态映射。

在独立的测试地图中，可把 `BER_Halo` 文件夹放在地图文件旁。以下片段要求地图已有轨道和闭塞，且尚未加载其他结构物表和信号显示表。

```
Structure.Load('BER_Halo\Lists\Structures.csv');
Signal.Load('BER_Halo\Lists\Signals.csv');
include 'BER_Halo\Map\Compare.txt';
```

`Compare.txt` 在 50、125、250、450 和 600 米处放置对照灯。左侧为 v1.2，右侧为 v1.1。`AllLit.txt` 单独使用，展示全部 56 个点亮状态。`test_`、`v11_` 键仅用于固定显示测试。具体接入方法见压缩包内的 `README.txt`。

## TDT

| 提前 33 秒 | 到点 | 超时 33 秒 | 扣车 |
| --- | --- | --- | --- |
| ![绿 33](Preview/before.png) | ![绿 000](Preview/zero.png) | ![红 33](Preview/after.png) | ![红 H](Preview/hold.png) |

1. 按[工程说明](../../README.md)构建并部署 MAP 插件。确保已安装 BveEX 和 DXDynamicTexture。
2. 将 [TDT](TDT) 目录内的 `TDT.x` 和 `TDT.png` 一起复制到地图的 `Structures/TDT`。在结构物表中登记一次 `TDT,Structures\TDT\TDT.x`。表在 `Lists` 下时，路径前加 `..\`。已有 `TDT` 键的线路直接替换对应模型及贴图。
3. 示例放置语句为 `Structure['TDT'].Put('0', 2.8, 1.0, 23, 0, 0, 0, 0, 0);`。请按现场站台位置调整。屏心距底座 1.50 米，实体显示区为 384 × 192 毫米。透明外晕使用额外的贴图边缘。
4. 依据[轨旁配置](../../Urbalis888Map/UrbalisWayside.README.md)设置发车时间和扣车。各站 TDT 共用同一张动态贴图。车载接口 `TdtText` 保留三位数字、`H` 或空串。屏幕固定显示 3 位，空位补 0，例如 `033`。

旧版 64 × 32 与 256 × 128 贴图仍可显示点阵及屏内柔光。新版 512 × 256 贴图的中心区域用于显示，透明边缘用于屏外光晕。升级时应同时替换模型和贴图。

可选的 120 km/h 仪表量程由车载插件现有的 `[display]` 下 `dialspeedmax = 120` 设定。此选项不会修改 `[operation]` 的运行限速。

## 开发检查

在 Windows 桌面环境构建 MAP 插件后，从仓库根目录执行下列命令。按本机安装位置调整 `-MapDll`、`-Bve` 和 `-Ex`。测试使用模拟车站和独立的临时目录，不依赖线路包。

```powershell
.\Tools\TdtSmoke\Run.ps1 -MapDll .\Urbalis888Map\bin\Release\CASCO_Urbalis888_Map.dll
```

测试覆盖开关门、扣车及解除、发车前后、跨午夜、跳停、模拟出站、三种贴图尺寸的字形和颜色、光晕透明度以及 SlimDX 模型加载。驾驶室中还需按目标线路确认视距、遮挡和多站显示。

## 无字轨道应答器

[下载应答器 ZIP](Eurobalise/Eurobalise_Blank_BVE6.zip) · [查看精细模型预览](Eurobalise/Preview.png)

解压后使用 `Eurobalise_Blank/Eurobalise.x`。模型尺寸为 450 × 318 × 70 mm，安装面原点位于电气中心正下方。接口盖檐朝 −Z。颜色由材质保留，并配合包内 `Eurobalise.png` 中性贴图使用。压缩包附结构物表、放置示例和精细版 GLB。该模型仅用于线路外观，不触发列控逻辑。

BVE 6 兼容版已将原始多个顶层网格合并为单一 `Mesh`，为每个材质添加贴图引用并补充纹理坐标；原始多网格版本会在 BVE 6 中报对象引用错误。
