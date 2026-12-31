# Urbalis 888 CBTC

适用于 BVE Trainsim 5.8 / 6 的 CASCO Urbalis 888 CBTC 信号系统插件，基于
[zbx1425/TGMT-CBTC](https://github.com/zbx1425/TGMT-CBTC) 改造。

**不兼容 OpenBVE。**

- [BVE 6 矮型 LED 信号机、进路表示器和站台 TDT 模型](Samples/Signals/README.md)
- 玩家安装、按键和操作说明：[PLAYER_GUIDE.md](PLAYER_GUIDE.md)
- 配置项完整说明（所有 INI 键、默认值、单位）：[CONFIG_REFERENCE.md](CONFIG_REFERENCE.md)
- 线路 / 轨旁 JSON 设定说明：[UrbalisWayside.README.md](Urbalis888Map/UrbalisWayside.README.md)
- 车辆侧插件接口示例：[Urbalis888VehicleExample/README.md](Urbalis888VehicleExample/README.md)

---

## 组件

| 目录 | 说明 |
| --- | --- |
| `Urbalis888/` | 车辆插件：DMI、Ato/ATP、驾驶模式、声音和运行状态 |
| `Urbalis888Map/` | MAP 插件：信号、车站、移动授权、识别、站台门、TDT |
| `Urbalis888VehicleExample/` | 车辆侧插件接口示例：钥匙联锁、手动/自动车门、门使能旁路、ATO 状态读取 |
| `Samples/` | BveEx 加载 XML 模板、带完整注释的 INI 配置模板 |
| `Tools/DmiPreview/` | 离线渲染 DMI 预览图的开发工具 |

## 运行要求

- BVE Trainsim 5.8 / 6；
- BveEX；
- Windows 10 1803 及以上；
- .NET Framework 4.8；
- 支持 Direct3D 11 的显卡。

## 快速安装

车辆插件需要和设备文件同目录的 `{车辆名}.VehiclePluginUsing.xml` 加载；
MAP 插件需要地图目录中的 MAP 插件加载 XML 和 `BveEx.MapPlugin.Load(...)`。
详细步骤见 [PLAYER_GUIDE.md](PLAYER_GUIDE.md)。

示例文件见：

- `Samples/VehiclePluginUsing.sample.xml`
- `Samples/Urbalis888Map.MapPluginUsing.xml`
- `Samples/UrbalisConfig.sample.ini`
- `Samples/UrbalisMapConfig.sample.ini`
- `Samples/Urbalis888VehicleExample.sample.ini`

## 构建

```powershell
dotnet build Urbalis888.sln -c Release
```

BVE 程序集默认从 `C:\Program Files\mackoy\BveTs6` 引用；其他安装位置可指定：

```powershell
dotnet build Urbalis888.sln -c Release -p:BveInstallDir="D:\BveTs5"
```

也可以使用 Visual Studio 打开 `Urbalis888.sln`。

### DMI 离线预览

```powershell
dotnet run --project Tools/DmiPreview
```

生成的 `dmi-preview.png` 只用于开发时检查 DMI 布局，不需要启动 BVE。

## 联系方式

- Twitter: @wup99925510
- Email: 3166832341@qq.com

## 第三方组件与许可

- **JREMonitors**（[Litrix007/JREMonitors](https://github.com/Litrix007/JREMonitors)）
  — DMI 屏幕后端（`Urbalis888/Display` 及指针物理相关代码的移植/裁剪来源），
  按 **MIT License** 使用。
- **TGMT-CBTC**（[zbx1425/TGMT-CBTC](https://github.com/zbx1425/TGMT-CBTC)）
  — 本项目的基础工程来源。
- **ATO 控制器**：本项目的 ATO 速度/制动控制为本项目独立实现，未使用
  bve-autopilot 的源代码或二进制文件，也不依赖 LGPL 组件；项目整体仍按 MIT License 发布。
