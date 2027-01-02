# Urbalis 888 CBTC 玩家说明

适用版本：**BVE Trainsim 5.8 / 6**（需要安装 [BveEX](https://github.com/automatic9045/BveEX)）。
**不兼容 OpenBVE。**

本指南介绍安装与驾驶操作；所有 INI 键的默认值、单位和取值范围见
[CONFIG_REFERENCE.md](CONFIG_REFERENCE.md)，轨旁 JSON 字段见
[UrbalisWayside.README.md](Urbalis888Map/UrbalisWayside.README.md)。

## 目录

- [1. 安装](#1-安装)
  - [1.1 插件组成](#11-插件组成)
  - [1.2 车辆插件](#12-车辆插件)
  - [1.3 MAP 插件](#13-map-插件)
  - [1.4 DMI 位置与面板输出](#14-dmi-位置与面板输出)
- [2. 基本按键](#2-基本按键)
  - [2.1 默认按键](#21-默认按键)
  - [2.2 改键与声音](#22-改键与声音)
  - [2.3 车门模式](#23-车门模式)
  - [2.4 钥匙、手柄与 ATC 初始化](#24-钥匙手柄与-atc-初始化)
  - [2.5 驾驶室与 DMI 显示](#25-驾驶室与-dmi-显示)
  - [2.6 ATC 重启与旁路](#26-atc-重启与旁路)
  - [2.7 制动力减小图标（C4）](#27-制动力减小图标c4)
- [3. 驾驶模式与运营等级](#3-驾驶模式与运营等级)
  - [3.1 驾驶模式](#31-驾驶模式)
  - [3.2 运营等级](#32-运营等级)
  - [3.3 定位、识别与 CBTC 升级](#33-定位识别与-cbtc-升级)
  - [3.4 BM 与 CBTC 要点](#34-bm-与-cbtc-要点)
  - [3.5 紧急制动](#35-紧急制动)
  - [3.6 ATB（自动折返）](#36-atb自动折返)
  - [3.7 记忆定位、快速初始化与库内进路闭塞](#37-记忆定位快速初始化与库内进路闭塞)
- [4. 车站、TDT 与发车](#4-车站tdt-与发车)
  - [4.1 车站显示与扣车](#41-车站显示与扣车)
  - [4.2 TDT（站台倒计时器）](#42-tdt站台倒计时器)
  - [4.3 发车与起步](#43-发车与起步)
  - [4.4 跳站](#44-跳站)
  - [4.5 车站时间](#45-车站时间)
- [5. ATO 控制与扩展档位](#5-ato-控制与扩展档位)
  - [ATO 节能惰行与制动平滑](#ato-节能惰行与制动平滑)
  - [ATO 扩展制动档位](#ato-扩展制动档位)
  - [ATO 扩展牵引档位](#ato-扩展牵引档位)
    - [兼容布局（推荐）](#兼容布局推荐)
    - [重排布局](#重排布局)
    - [选档与保底](#选档与保底)
- [6. 线路配置入口](#6-线路配置入口)
  - [6.1 配置文件与模板](#61-配置文件与模板)
  - [6.2 常用配置项](#62-常用配置项)
  - [6.3 应答器布置要点](#63-应答器布置要点)
  - [6.4 Wayside JSON 要点](#64-wayside-json-要点)
- [7. 日志与排查](#7-日志与排查)
  - [7.1 MAP 日志](#71-map-日志)
  - [7.2 车辆插件日志](#72-车辆插件日志)
  - [7.3 常见问题](#73-常见问题)
- [8. 运行要求](#8-运行要求)

## 1. 安装

### 1.1 插件组成

| 部分 | 文件 | 作用 |
| --- | --- | --- |
| 车辆插件 | `CASCO_Urbalis888_Ats.dll` | DMI、驾驶模式、CBTC/BM 逻辑、声音等 |
| MAP 插件 | `CASCO_Urbalis888_Map.dll` | 轨旁信号、车站、移动授权、识别、TDT、站台门模拟等 |

两个插件配合使用；只装车辆插件时没有完整的 CBTC 与 MAP 功能。推荐目录：

```text
任意插件目录/
├── Urbalis888/       CASCO_Urbalis888_Ats.dll、UrbalisConfig.ini、Sounds/、依赖 DLL
└── Urbalis888Map/    CASCO_Urbalis888_Map.dll、UrbalisMapConfig.ini、UrbalisWayside.json
```

`Sounds` 和其余依赖 DLL 必须与车辆插件 DLL 放在一起。

### 1.2 车辆插件

把 `CASCO_Urbalis888_Ats.dll`、`UrbalisConfig.ini`、`Sounds` 和依赖 DLL 放到插件目录，并在车辆文件同目录放 `车辆文件名.VehiclePluginUsing.xml`（如 `YourVehicle.txt` 对应 `YourVehicle.VehiclePluginUsing.xml`）：

```xml
<?xml version="1.0" encoding="utf-8"?>
<BveExPluginUsing>
  <Assembly Path="..\..\Plugins\Urbalis888\CASCO_Urbalis888_Ats.dll" />
</BveExPluginUsing>
```

`Path` 按实际目录调整；可复制 [Samples/VehiclePluginUsing.sample.xml](Samples/VehiclePluginUsing.sample.xml) 改名使用。

### 1.3 MAP 插件

把 `CASCO_Urbalis888_Map.dll`、`UrbalisMapConfig.ini` 和 `UrbalisWayside.json` 放到同一目录；JSON 文件名由 `UrbalisMapConfig.ini` 的 `[wayside] file` 指定。

在地图目录放 `UrbalisMapPluginUsing.xml`，可复制 [Samples/Urbalis888Map.MapPluginUsing.xml](Samples/Urbalis888Map.MapPluginUsing.xml)：

```xml
<?xml version="1.0" encoding="utf-8"?>
<BveExPluginUsing>
  <Assembly Identifier="UrbalisMap" Path="..\..\Plugins\Urbalis888Map\CASCO_Urbalis888_Map.dll" />
</BveExPluginUsing>
```

在线路 `Map.txt` 中加入（文件名按实际加载 XML 调整）：

```text
BveEx.MapPlugin.Load('UrbalisMapPluginUsing.xml');
```

### 1.4 DMI 位置与面板输出

DMI 不会自动寻找驾驶台纹理，需在 `UrbalisConfig.ini` 中设置 `[display] hmiquad`，格式为面板坐标的 `左上;右上;右下;左下`：

```ini
[display]
hmiquad = 320,180;1120,180;1120,780;320,780
```

未设置或坐标不对时 DMI 不显示，不同车辆须按实际面板测量。也可设 `externalwindow = true` 使用独立外置 DMI 窗口（可鼠标操作，未配置 `hmiquad` 时仍可显示）。

`[panel]` 设置面板按钮/指示灯输出索引，`-1` 表示不输出：`rm = 29`（RM 按钮灯）、`ato = 40`（ATO 启动按钮灯）、`cbtc = 28`（CBTC 指示灯）、`atb = 30`（ATB 按钮灯）、`doormode = -1`（门模式原版输出）、`atcrestart = -1`（ATC 重启按钮/状态灯）、`atcbypass = -1`（ATC 旁路开关/状态灯）。钥匙、门使能旁路、车门面板输出由车辆侧示例插件配置。

## 2. 基本按键

### 2.1 默认按键

| 按键 | 作用 |
| --- | --- |
| `A1` + `B1`（`ato_mode=single` 时仅 `A1`） | 满足条件时接通 ATO / AM |
| `A2` | RM 按钮；BM/CBTC 下速度低于 RM 限速且接近授权终点时指示灯亮起，可进入 RM；IXL 自动为 RM |
| `B2` | BM 选择；停稳后按，再在 DMI 上选择强制 BM / 非强制 BM |
| `C1` | 循环切换车门模式 MM → AM → AA → MM |
| `C2` | ATB 按钮；驾驶室退激活、ATB 有效时点亮，按下进入 ATB |
| `F9`（系统键，默认） | ATC 重启：按住 `atcrestartdelay`（默认 5 秒）后开始重启，提前松开取消 |
| `F10`（系统键，默认） | ATC 旁路：按一次进入旁路（EUM），再按一次恢复 |
| 鼠标左键点击 DMI | 操作 DMI 按钮：司机号、菜单、亮度/音量、确认等 |
| BVE 自带功能 | 快速快进、手动跳站等原操作仍可使用 |

A1/A2/B1/B2 等是 BVE 的 ATS 键位名称，不是键盘字母键。`F9` / `F10` 是**系统键盘按键**（`System.Windows.Forms.Keys` 名称），不占用 BVE ATS 键位；可在 `[keys] atcrestart` / `atcbypass` 改绑为其他系统键（如 `G`、`J`，设为 `None` 可禁用），不要与车辆侧插件的按键冲突。

### 2.2 改键与声音

键位可在 `UrbalisConfig.ini` 的 `[keys]` 中改绑为任意 BVE ATS 键（可用 `S`、`A1`、`A2`、`B1`、`B2`、`C1`、`C2`、`D`、`E`、`F`、`G`、`H`、`I`、`J`、`K`、`L`）。`ato_mode = dual` 需同时按 `ato1` + `ato2`；`single` 只按 `ato1`。各绑定不要冲突，修改后重新载入场景。ATC 重启/旁路使用系统键盘按键（`[keys] atcrestart` / `atcbypass`，默认 `F9` / `F10`），与上述 ATS 键分开。

按钮/开关音效由 `[sounds]` 中对应的 BVE ATS 原版声音数组索引配置，`-1` 为不播放；默认值和说明见 [CONFIG_REFERENCE.md](CONFIG_REFERENCE.md)。车辆侧示例插件、钥匙联锁与接口见 [Urbalis888VehicleExample/README.md](Urbalis888VehicleExample/README.md)。

### 2.3 车门模式

- `C1` 循环：`MM`（手动开门）→ `AM`（自动开门、手动关门）→ `AA`（自动开/关门）→ `MM`。自动门控只在当前真实处于 **CBTC** 时执行；BM/IXL、OFF、RMR 下即使显示 AM/AA，也不会自动开关门，手动按钮不会被屏蔽。门使能旁路打开时同样不执行自动模式：不发送自动开关门请求，车辆侧示例插件忽略自动请求，手动按钮恢复响应（门模式选择本身不变）。
- 示例车辆在 AM/AA 下忽略手动开门按钮，在 AA 下忽略手动关门按钮；AM 仍允许手动关门。
- 车门打开后至少等待 `doorcloserequestdelay`（默认且最小 5 秒）才允许发出自动关门请求或显示请求关门图标；CBTC 且 AA 时到点直接请求车辆侧关门，不显示 M6 请求关门图标。
- 停车窗、门使能和 AM/AA 自动开门要求车辆严格零速；每个停站自动开门只触发一次，原地切换 BM/CBTC 或门模式不会再次触发；自动开门在零速停准后等待 `autodooropendelay`（默认 1000 ms）再请求。
- 驾驶室未激活（钥匙关闭）时，车辆侧手动和自动开关门均无效。
- **开门施加制动 / ATO 停稳保持制动**：仅在 ATO 有效（AM 模式且无 ATP 紧急制动/ATB 到达 EB 干预）时输出；ATO 停稳后控制脱开、等待下一次 ATO 启动或司机接管期间持续输出保持制动（默认 B4，车辆制动档位不足时取最大常用档），并反映在车辆侧接口 `ATOBrakeNotch`；再次接通 ATO（下一次触发控制）或转 CM/RM 后不再保持。**RM/CM 下即使开门，ATC 也不会强制施加该制动**，司机手动制动手柄不受覆盖。

### 2.4 钥匙、手柄与 ATC 初始化

- 示例车辆限制钥匙只能在指定制动手柄位置开关：`off_brake = EB`（默认）时为牵引 N + 换向 N + 制动 EB，`off_brake = N` 时为牵引 N + 换向 N + 制动 0；其他位置按钥匙键无效。换向器只能在制动手柄处于 `reverser_brake` 位置时切换（默认 `EB`，留空沿用 `off_brake`）。
- 驾驶室未激活时，Urbalis 屏蔽司机换向、牵引、制动输入并保持换向 N + 紧急制动；示例车辆也锁定这些手柄。列车运行中须停稳后才能开关钥匙。
- 正常游玩且初始手柄为 N + EB 时，仅在初始车站第一次激活驾驶室后执行一次完整 ATC 初始化测试（不要求离开 OFF 模式）；成功后 CM/AM 可用，之后正常车站不会重复测试。若初始手柄不是 N+EB，则不执行完整测试，但仍依次显示“进行中/成功”并视为完成。
- 中途退激活再激活不会重跑初始化，只会提示一次“CM/AM 模式可用”（需驾驶室激活、已定位且有有效 MA）。
- BVE 跳站会重置 ATC 初始化：初始为紧急制动位（N+EB）时执行正常测试，否则直接完成（仍显示“进行中”和“成功”，但不等待测试时长）。

### 2.5 驾驶室与 DMI 显示

- 驾驶室未激活时 DMI 显示橙色“软件版本 XXX”屏保，文字随机移动；点按 DMI 后显示正常页面 `caboffwakeseconds` 秒，再恢复屏保。
- OFF 模式不显示下一站/终点站（均 `---`）、发车时间、DEP/倒计时及 M6 请求关门/允许发车/扣车指示，右侧目的地为 `--`；已定位后不显示定位图标；已定位且有有效 MA 时仍显示停车窗、ATB、门使能等状态。停车窗和门使能不要求完成识别，非通信 BM 已定位时也正常显示；无线状态图标始终显示。
- 司机号按钮与内容只在驾驶室激活时显示和输入；退激活会关闭输入框，未确认的输入恢复为打开前的已保存值。
- ATO 启动按钮灯：已接通常亮；仍处于 AM、尚未接通且当前不具备条件时常亮；具备接通条件但未接通时闪烁；其他模式不具备条件时熄灭。
- 进入 RM 后不会因通信可用自动升级为 BM；如需再次自动升级 BM，需在 RM 下重新选择 BM。
- C5 司机室激活图标：上三角=当前司机室、下三角=尾端；白=未激活、绿=激活、红=ATC 旁路。正常显示帧 0（两端未激活）或帧 2（本端激活）；ATC 旁路时显示帧 7（两端红），ATC 重启时显示帧 0。
- M8 紧急信息图标按优先级显示：EB（帧 0）> 打滑（帧 1）> PSD 未关闭（帧 2，黄色门图标）> PSD 状态未知（帧 3）> 其它（帧 4）。**PSD 未关闭图标只在站台门完全关闭前显示**：MAP 在站台门关门延迟（`psdCloseDelay`）与关闭动作时长（`psdCloseDuration`）整个期间保持 `PsdOpen`，直到两者相加的时间结束、站台门完全关闭才清除；ATC 直接用该状态驱动 M8 帧 2，不再按 BVE 车门状态或关门后固定延时判断，因此图标不会在 PSD 完全关好前消失。该图标需要已定位、已识别且通信/设备能力有效；EB/打滑按优先级优先显示；ATC 重启时 M 区全部隐藏，旁路时 M8 不显示（按各自页面规定）。

### 2.6 ATC 重启与旁路

**ATC 重启（默认按住 `F9` 5 秒）**

- 触发：按住系统键 `atcrestart`（默认 `F9`）达到 `atcrestartdelay`（默认 5 秒）后开始重启；未满 5 秒松开则取消。DMI 菜单“重启 → 确认重启”也可触发，同样等待 5 秒后开始。**ATC 旁路打开时同样可用系统键 `F9` 执行 ATC 重启**（见下方“ATC 旁路打开时的重启”）。**5 秒按住/等待期间 DMI 仍为正常页面（旁路打开时为旁路 EUM 页面），不显示重启提示信息；“ATC重启，进行维护”只在满 5 秒真正进入重启流程（`Restarting`）后才开始显示**，消息时间戳也从重启开始时刻起算。
- 重启期间（`atcrestartduration`，默认 **40 秒**）：
  - 轨旁识别状态重置，MAP 侧 `AtsMode=Restarting`，轨旁强制按**非 CBTC 车**处理：不识别本车、不授予 CBTC 移动授权、不按 CBTC 方案点灯、不跳站、TDT 按非 CBTC 触发；
  - ATC 在重启过程中施加**紧急制动**（牵引 0、换向 N、制动手柄最大 EB 档位）；**若 ATC 旁路开关仍打开，则不施加 ATC 制动、手动手柄原样透传**；车辆侧设置 `VehicleInterface.AtsOutputSuppressed = true`（屏蔽 ATC 输出）时不写入 `AtsHandles`。DMI 离开屏保进入重启专用页面；
  - 下一站、终点站显示 `---`；车次号 `---`；目的地 `--`；不显示司机号按钮、文字及输入框；
  - 左下角日期时间固定显示占位符 `--/--/---- --:--:--`（日期和时间都不显示实际值）；
  - M 区（M1–M10）全部不显示；C1 保持显示惰行；C2-C3 不显示预选模式；C5 显示两端均未激活（帧 0）；C4 制动力减小图标仍按车辆反馈显示；
  - **信息栏不清空**：保留已有消息，同时“ATC重启，进行维护”始终作为高优先级消息居中显示并闪烁（黄色边框），直到重启完成；完成后该消息降为普通历史消息；
  - 重启期间忽略 ATS 键、DMI 点击及再次重启/旁路请求；ATB 激活时拒绝重启。
- 重启完成：ATC 直接回到正常流程（**默认 CM CBTC**、未定位，不存在 CM IXL），轨旁 `AtsMode` 恢复 `Normal`，“ATC重启，进行维护”降为普通历史日志并停止闪烁：
  - **驾驶室仍激活（钥匙仍开）**：不再强制等待钥匙循环，立即继续执行 ATC 初始化测试与定位初始化，DMI 显示正常未定位页面（CM / CBTC，C2-C3 为 AM-CBTC）；库内记忆定位起始站会重新出现闪烁 `L` 并重走 96804/96805，正线需重新经过 2 个定位 FB 并完成头部识别。
  - **驾驶室未激活（钥匙关闭）**：DMI 显示普通未激活屏保，点按屏幕显示页面 `caboffwakeseconds`（默认 10 秒，配置 `[display] caboffwakeseconds`）后自动回屏保；之后打开钥匙（重新激活驾驶室）即直接进入正常初始化，同样从默认 CM CBTC、未定位开始。
  - **ATC 旁路仍打开**：不进入正常流程，回到 ATC 旁路（EUM）页面，继续不干预/手动手柄透传；轨旁 `AtsMode` 从 `Restarting` 回到 `Bypass`。之后按 `F10` 关闭旁路，再按旁路恢复流程重置并重新定位/ATC 初始化。

**ATC 旁路打开时的重启**：旁路打开时仍可按住系统键 `F9`（满 `atcrestartdelay` 默认 5 秒）发起 ATC 重启；等待期间保持 ATC 旁路（EUM）页面，不显示重启提示；进入 `Restarting` 后显示与普通重启相同的重启专用页（M 区隐藏、C1 惰行、C5 帧 0、左下角 `--/--/---- --:--:--`、“ATC重启，进行维护”高优先级闪烁），但**因 ATC 旁路仍打开，ATC 输出继续为手动手柄透传、不施加紧急制动**；轨旁 `AtsMode` 为 `Restarting`。40 秒完成回到 ATC 旁路 EUM 页面，轨旁 `AtsMode=Bypass`；关闭旁路后才会重置并进入正常定位/ATC 初始化。旁路打开时提前松开或再次触发取消重启，会回到 ATC 旁路（不会回到普通模式）；重启期间 `F10` 仍被忽略，需等待重启完成后再关闭旁路。

**ATC 旁路（默认 `F10` 切换）**

- 按一次进入旁路（EUM），再按一次恢复；ATB 状态或重启期间拒绝。轨旁 `AtsMode=Bypass`，识别重置并按非 CBTC 车处理。旁路期间忽略全部 968xx 应答器与信号授权，恢复后必须重新定位初始化。
- 旁路显示：M1 显示红色 `EUM`；不显示 M2 级别；下一站/终点站 `---`，车次号 `---`，目的地 `--`；司机号正常显示；C1 按手动牵引/制动/惰行正常显示；C2-C3 预选模式正常显示；信息提示栏正常翻页/显示；C5 显示两端红（帧 7）；M 区仅保留 M1（EUM）、开门时的 M5“无授权开门”（帧 4）、M7 门模式、M9 无线电、M10 定位状态；M3/M4/M6/M8 等不显示；C4 按车辆反馈显示。门使能旁路/车门操作此时由车辆侧负责，ATC 不输出门使能或自动开关门。
- 旁路下 **ATC 不输出任何干预**：不施加 ATP/ATO/EB，不做牵引联锁/钥匙强制，不覆盖手柄；手动手柄原样透传（EUM 人工驾驶）。M8 红手不显示；EB 干预速度固定为 0（红色三角在 0）；列车移动（>0.1 km/h）时只显示红色指针和左上角红方块，**不发出 EB/警告等任何 ATC 提示音**。`C1` 门模式键仍可切换，用于 M7 显示与面板输出。
- 旁路恢复：ATC 状态复位，清除定位/轨旁识别/记忆定位会话/ATC 初始化标志，恢复上电默认 CM-CBTC（未定位）；驾驶室激活时回到普通未定位页面，需重新定位初始化（库内记忆站重走 96804/96805，正线重新经过定位 FB 与头部识别），ATC 初始化测试也需重新完成。

### 2.7 制动力减小图标（C4）

- C4 区位于 C2-C3 与 C5 之间（激活状态 C5 左侧），原始素材取自 DMI 手册（红色大叉 + 白色制动盘环；正常/无车辆信息时不显示）。
- 由车辆侧插件通过 `VehicleInterface.BrakeForceReduced` 反馈：`true` 显示，`false` 或无车辆侧反馈时不显示；该状态只影响 DMI 显示，不参与 ATC 制动计算。ATC 重启和旁路时仍按车辆反馈显示。
- 示例车辆插件用系统键 `G`（`[keys] brake_force_reduced`）切换模拟，初始状态由 `[brakes] initial_reduced` 决定；示例日志记录“制动力减小反馈: ON/OFF”。

## 3. 驾驶模式与运营等级

### 3.1 驾驶模式

- **AM**：ATO 自动驾驶；默认启用节能惰行与制动平滑，按车辆制动压力比例/牵引曲线选择档位，扩展档位见第 5 节。
- **CM**：受控人工驾驶。
- **RM**：限制人工驾驶；限速 `rmspeed`（默认 25 km/h）。BM/CBTC 下 RM 按钮仅在速度低于 `rmspeed` 且距授权终点小于 `rmbuttondistance` 时点亮；IXL 只能与 RM 组合，级别落入 IXL 时自动归一到 RM，不会出现 CM IXL。
- **RMR**：换向手柄置后退位时进入，DMI 显示 RM + IXL；后退超过 `reversestepdistance`（默认 5 m）触发并锁存 EB，只能通过驾驶室退激活（关钥匙）复位；速度超过 `rmrspeed`（默认 5 km/h）立即触发 EB 并显示“紧急制动: 超速”。
- **RMF**：向前限制人工驾驶；不显示 M4 停车图标。
- RM（含 RMR）下 M10 定位图标始终显示（已定位白 `L` / 未定位打叉 `L`）；OFF 已定位后隐藏，未定位仍显示打叉 `L`。
- **BM 下已定位后不再显示定位图标**，不要求完成 CBTC 头部识别（点式 BM/通信 BM 在 `TrainIdentified = false`、无有效 MA 时也不显示白 `L`）；未定位时仍显示打叉 `L`。
- CBTC 下完成头部识别后不显示定位图标，即使 MA 短暂失效也不恢复；尚未完成识别且未形成 CM/AM 基础条件时按实际定位状态显示（已定位白 `L`、未定位打叉 `L`）。

### 3.2 运营等级

- **IXL**：联锁级，不具备完整 CBTC 授权，按 RM 方式监控；**IXL 只能与 RM 组合（不存在 CM IXL）**。上电默认是 CM CBTC；进入 IXL/RM 由司机按 RM 按钮触发（设备能力为无设备时也会归一到 RM/IXL）。
- **BM**：点式后备模式，含通信 BM（使用主应答器授权）与点式 BM。
- **CBTC**：连续式移动闭塞模式。

### 3.3 定位、识别与 CBTC 升级

- 上电默认 **CM CBTC**（写死在车辆插件中的默认，轨旁 JSON 无需写 `initialLevel`）；未定位/未识别时仍保持 CM CBTC（不会自动降为 IXL；按 RM 后为 RM/IXL），EB 干预 3 km/h、推荐速度 0。连续通过两个应答器完成定位。
- 定位且完成识别后，若设备具备完整通信能力且无线可用，可从 IXL 原地升级为通信 BM，无需等到下一组主/填充应答器。
- 头部识别完成：已定位、无线可用、下一闭塞空闲，且车头距下一闭塞起始点小于 JSON 的 `minTrainLength`；小于该长度且在 CBTC 区域外的计轴区段不能用于头部识别。
- 升级 CBTC：CBTC 移动授权有效、终点在当前位置前方、未被近处信号机升级保护阻止，已定位、头部识别完成、无线可用且处于 CBTC 区域；强制 BM 会阻止自动升级。
- 非强制 BM 保留当前识别结果，满足条件可自动升级回 CBTC；在 RM/IXL 下选择的强制/非强制 BM 会保留。若 CBTC 移动授权恰好停在近处信号机前，会先保持 IXL，直到授权越过该信号机再升级。
- 不连续 CBTC 区域：车尾完全出清上一区域后失去定位，进入下一区域需重新累计两个应答器并重新完成头部识别，配置见 [Wayside JSON 要点](#64-wayside-json-要点)。

### 3.4 BM 与 CBTC 要点

- 通信 BM 使用前方下一架信号机主应答器的 `SendData` 延伸到下架信号机的授权，不必到信号机前刷应答器；若前方信号机实际显示禁止（含扣车站强制红灯），BM 不会越过。通信 BM 丢失无线时保留最近一次 BM 授权并转入点式 BM，不立即触发 EB。
- BM 的推荐速度按停车点计算，目标速度和 EB 干预速度按防护点计算；目标速度不会因越过停车点而消失。
- CBTC 移动授权按前车车尾防护和移动闭塞计算，不会被固定闭塞信号机原始红灯截断；BM 的主/填充应答器授权不参与 CBTC 移动授权。
- 越过信号机后按 RM 只确认越界并清除 EB；需通过前方信号机并重新完成头部识别才可升级 CBTC。
- CBTC 追车进入前车占用的闭塞时降级通信 BM：占用期间不授予向前移动授权，按无授权显示（EB 干预 3 km/h、推荐 0），不按超速或“越过信号机”处理。
- 进入 BM 时若尚未取得有效 MA，EB 干预 3 km/h、推荐 0，但不显示“无 ATC 授权开门”。
- BM/IXL 不显示轨旁站台计划信息：扣车、允许发车、请求关门、DEP 倒计时、发车时间、下一站和终点站均不显示（下一站 `---`，终点站/目的地 `--`）；车次号和目的地仅在已定位、已识别且通信有效时显示。

### 3.5 紧急制动

- 实际速度超过 EB 干预速度指针（按 DMI 显示值）即触发紧急制动。
- 越过移动授权终点后，只要列车仍在终点之外且 EB 为 ATC 自动触发，即使速度降到 0 也不会自动解除。
- 最终 ATP EB 干预速度为 0，或扣车站内列车开始真实移动（>0.5 km/h）时，由 ATC 施加并保持紧急制动。扣车停稳显示时 EB 干预速度归 0 仅用于显示/防护限速，**不作为自动 EB 的触发源**；接近停车点或停稳时的 0~0.5 km/h 速度抖动不会误触发扣车 EB。自动 EB、超速 EB 触发与缓解均写入车辆插件日志（见 7.2）。
- 司机手动施加 EB 后，在停稳前将制动手柄退回非紧急制动位即可缓解手动 EB；其他自动 EB 原因仍按各自条件保持。
- 推荐速度指针始终不大于 EB 干预速度指针；警告与 EB 干预速度裕量的计算（openETCS 公式）见 [CONFIG_REFERENCE.md](CONFIG_REFERENCE.md) 的“警告与 EB 干预速度怎么算（openETCS 公式）”一节。

### 3.6 ATB（自动折返）

- ATB 仅在 **CBTC** 等级有效。列车位于 `autoTurnback` 车站站台区域、车头未越过出站信号机、进路已开放、未扣车、速度不超过 `atbvalidspeed`（默认 25 km/h）时，M3 图标绿色闪烁，表示 ATB 有效；车门/站台门开关不改变该闪烁。
- 车门和站台门全部关闭、驾驶室退激活且 ATB 有效时，ATB 按钮灯点亮；此时按 `C2` 进入 ATB：DMI 点亮，进入 AM，M3 黄色常亮，ATB 按钮保持点亮。车门未关闭前不能建立 ATB。
- ATB 激活期间屏蔽司机手柄输入（手柄在 N+EB 也可按 ATO 启动按钮行车），不显示 M7 车门模式图标，并旁路外部/手动来源的紧急制动（这些 EB 不显示 M8 红手）。
- 换端瞬态：激活后等待约 0.5 秒开始换端初始化，约 2 秒内短暂显示红框、红针、红手并回撤 MA 到前方信号机（站内为出站信号机）；随后信号灯点亮约 2 秒、MA 恢复。瞬态约 4 秒，完成前即使到点也不显示 M6“允许发车”。
- 按 ATO 启动按钮后，列车驶向下一座 `virtual=true` 的虚拟车站；停稳后 DMI 恢复屏保并施加 EB，激活车辆并离开紧急制动位后解除。虚拟车站只作 ATB 停车点，不提供车门使能和 PSD 状态；没有下一站时 ATO 不可用。
- 停稳后激活车辆即可退出 ATB；换向手柄在零位进入 OFF（DMI 不熄屏），离开零位进入 CM。ATB 激活/退出不会重跑 ATC 初始化。

### 3.7 记忆定位、快速初始化与库内进路闭塞

- **记忆定位**：库内列位在 JSON 中设为虚拟站台并启用 `memoryLocalization`。列车上电默认
  **CM CBTC**（写死在车辆插件中的默认，轨旁 JSON 无需写 `vehicle.initialLevel`）；从该站开始时
  DMI 显示**闪烁的 `L`**，表示尚未确认。此时尚未建立定位、MAP 无有效授权（EB 干预 3 km/h、
  推荐 0），但 RM 按钮点亮：按 RM 进入 **RM/IXL** 人工驾驶至 96804/96805。
- 通过 96804 后：`Optional = 1` 显示**固定 `L`**并建立记忆定位（仍为 RM/IXL，等待 96805）；
  `Optional = 0` 显示**打叉 `L`**并清除记忆定位。`L` 图标直接复用 DMI 既有 `M10_RM.png`
  定位图标素材（帧 1 为白 `L`，帧 0 为打叉 `L`），显示在既有 M10 定位图标位置，不新增图片素材。
- 定位图标始终按实际定位状态显示：未确认且未定位时为闪烁 `L`；96804 成功或经由后续 2 个
  FB（96803）重新建立定位后，按既有 M10 逻辑显示（已定位的 RM/IXL 显示固定 `L`）；
  **进入 CBTC 且 CM/AM 可用后定位图标消失**（快速初始化成功或正常识别升级 CBTC 后均隐藏）。
  失败后若重新刷 2 个应答器建立定位，不再显示打叉 `L`，而按实际已定位状态正常显示。
- 确认成功后，若无线电正常，通过 96805 快速初始化信标会直接建立 **CBTC** 并自动回到 **CM**；
  无线电中断/未读到快速初始化信标时不升级，保持 **RM/IXL**，直到在转换轨/正线边界完成正常
  头部识别后再升级 CBTC。失败时也可用后续 2 个 FB（96803）重新定位后再正常识别。
- 快速初始化后的 CBTC 在正常识别完成前，轨旁按进路闭塞固定闭塞把授权限制到区段末端；车辆按
  CBTC 曲线监督并可人工 CM 驾驶，不套用普通“未识别 = EB 3 km/h”限制；车头接近转换轨/正线
  识别入口（约 `minTrainLength` 距离内）完成正常头部识别后授权延伸出区段。
- 快速初始化只建立 CBTC 模式；**库内进路闭塞**区域（JSON `routeBlockZones`，必须位于 CBTC
  区域内）仍然按固定闭塞防护：两个信号机之间只允许一辆车，前方闭塞被占用时授权停在该
  闭塞入口信号前；区域内信号机始终点亮。区段内不做正常识别，区段末端的转换轨/正线入口
  才作为正常识别入口。CBTC 防护始终要求无线电正常。
- **进路闭塞区不启用 ATO**：车头位于 `routeBlockZones` 内时 ATO 启动按钮熄灭，按 ATO 启动无效
  （日志提示“进路闭塞区域内不可启用 ATO”）；已接通的 AM 会自动退出为 CM。库内需人工 CM 驾驶，
  离开该区域并满足其它接通条件后可重新接通 ATO。
- **进路闭塞区不布置 BM 信标**：区域内不布置 96801 主应答器 / 96802 填充应答器。区域内的
  信号机始终点亮由轨旁固定闭塞逻辑控制，不依赖点式 BM 授权；96803 定位 FB、96804/96805
  记忆定位信标仍按需保留/布置。
- 记忆定位一直未确认且未建立定位时，离开进路闭塞区后不再保持待确认闪烁，恢复既有未定位
  显示；正常成功/失败/重新定位后的定位图标按上述实际状态规则隐藏或显示。
- 测试线路/场景：`UrbalisTest_DepotMemorySuccess.txt`（96804 = 1）与
  `UrbalisTest_DepotMemoryFail.txt`（96804 = 0）。库内列位为 0m 虚拟站，转换轨为 975m
  虚拟站（进站信号 500m、出站信号 1000m，TDT 在 975m），正线第一站为 1500m；
  进路闭塞区 `0..1000m`（区内无 BM 信标、无 ATO）。

## 4. 车站、TDT 与发车

### 4.1 车站显示与扣车

- DMI 上方显示下一站、终点站、发车时间；进站停稳并开门后，按状态显示停车窗、开门方向与门使能、请求关门、扣车 X、`DEP` 及离站倒计时。
- 车站设置了 `routeOpenTime` 时，只要进路未开放就按扣车处理：出站信号机强制红灯，扣车结束时间即 `routeOpenTime`；扣车时 EB 干预速度保留到车辆停稳（≤0.1 km/h）后才归零。
- CBTC `Lit` 方案下站台门开启时出站信号机也强制红灯，站台门关闭后恢复按 CBTC 移动授权显示；所有 CBTC 点灯方案下，车门/站台门开启或扣车时 MA 回撤到当前站出站信号机前。若出站信号机距停车点不足 `SafetyDistance`（如转换轨 975m/出站信号 1000m），MA 至少保留到停车点后 `stationMotionEndpoint`（默认 5m，且不超过出站信号机），不会卡在停车点或停车点前导致无法停准。
- M6 优先级（高到低）：请求关门 > 允许发车 > 扣车/等待 > 不显示。
- 门使能旁路打开时可开门，M5 显示“无 ATC 授权开门”；此时自动模式不执行，由司机手动开关门。PSD 由 MAP 插件统一模拟。
- 站台门只在车辆**停准**（停在站台停车点且速度约为 0）后随车门开/关联动；通过站台或未停准时
  不会因车门状态变化而联动。

### 4.2 TDT（站台倒计时器）

- TDT 由线路 `Structures.csv` 加载 TDT 结构模型（如 `TDT,Structures\TDT.x`）；配套 `TDT.x` / `TDT.png` 见 [Samples/Signals/README.md](Samples/Signals/README.md)。所有站台共用同一结构模型和动态贴图。
- 点亮：非 CBTC 和虚拟站台在车头、车尾完全压入站台所在闭塞后点亮；CBTC 实体站台在车门打开后点亮，保持到列车越过出站信号机。
- 虚拟站台 DMI：TDT 点亮后仍保持当前站显示与空发车时间；**在停车点停稳后**才更新下一站与发车时间，并显示 DEP 离站倒计时（扣车期间先显示等待，进路开放后开始倒计时）；起步离开停车点后顶部发车时间与 DEP 隐藏。虚拟站停稳后同样显示 M6：扣车期间显示等待（Waiting）；扣车结束且到计划发车时间（或 `departureallowleadseconds` 提前量内）显示“允许发车”（不需要开关门），起步后消失。
- 扣车期间显示红色 `H`，解除后按当前时间重算。
- 发车前绿色 3 位倒计时（空位补 0，如 `060`）；到点首秒绿色 `000`，满一秒起红色正计时（最大 `999`）；越过出站信号机后熄灭。测试线路出站信号机位于 TDT 后 25m。
- DMI 的 DEP 倒计时在超过发车时间后保持 `0`，不会正计时（与 TDT 不同）。

### 4.3 发车与起步

- 在 CBTC 下，实体站需停稳、已到站且**在该站要求开门并实际开过至少一次门**（停准在车门允许范围内）、车门和站台门关闭、未扣车且 ATB 换端瞬态结束后，到计划发车时间显示 M6“允许发车”并播放发车音；只停站不开门不会显示。**虚拟站**没有车门/站台门，在停车点停稳（`VirtualStoppedAtStation`）且扣车结束、到计划发车时间后同样显示“允许发车”。跳停站和非虚拟且 `doorSide = 0` 的车站不显示允许发车。
- 要求开门站停准后若尚未开门，ATO 不可接通（日志提示“要求开门站尚未开门”）；需先开门、关门后再按 ATO 启动。
- `[operation] departureallowleadseconds`（默认 `5`，范围 `0..300`）：发车倒计时剩余不超过 N 秒时即提前显示 M6“允许发车”并播放发车音；设为 `0` 时仅在到点后显示。它只影响 M6 提前量和发车音，**DEP 倒计时仍走到 0，TDT 行为不变**。

```ini
[operation]
departureallowleadseconds = 5
```

- 车辆起步时门使能、发车指示、DEP 和顶部发车时间同时消失；起步后停车窗立即变为红车，车尾完全离开站台后停车窗消失。

### 4.4 跳站

- 跳站仅在 **CBTC** 等级生效。BM（无论有无通信）和 IXL 下仍按正常停车站处理，BM 会自动停车；这只是停车，不表示扣车，也不强制扣车信号红灯。
- 须同时配置：`UrbalisWayside.json` 中该站 `"pass": true`，以及 BVE `Stations.csv` 中该站到达时间填 `p`。
- 跳停车站不显示停车窗、不扣车、不强制红灯、不启动 TDT；跳站图标在距停车点 `passDisplayDistance` 内显示，车尾完全出清站台后消失。
- “下一站”显示下一停靠站，CBTC 下会跳过跳停车站。

### 4.5 车站时间

- `routeOpenTime`：进路开放时间（也是扣车结束时间）；`departureTime`：计划发车时间；`closeRequestTime`：请求关门时间（未配置时按 `departureTime` 兜底，两者都未配置时不显示请求关门）。
- 时间格式为 `HH:mm:ss`，允许跨 0 点（如 `routeOpenTime=23:58:00`、`departureTime=00:05:00`）。MAP 插件只校验和记录 JSON 中的时间，非法时按规则兜底，不读取 BVE `Stations.csv` 作为回退。
- DMI 日期来自 JSON 的 `date` 字段（不读本地系统时间），随 BVE 时刻跨 0 点递增；未配置或非法时显示 `--/--/----`。
- 未配置 `departureTime` 时不显示允许发车指示；`departureallowleadseconds` 只在已配置 `departureTime` 时生效。实体站仍需满足“要求开门站已开过门”等条件；虚拟站只需在停车点停稳且未扣车。
- 车站的 `nextStationId = -1` 表示没有下一站信息，DMI“下一站”显示 `---`；省略该字段时仍自动
  指向排序后的下一站，`0` 也按无下一站处理。
- “下一站”只向前更新：停稳/到站后切换到下一停靠站；出站瞬间即使轨旁仍短暂上报旧站或
  停稳状态已复位，也不会回撤到刚驶出的车站。

## 5. ATO 控制与扩展档位

### ATO 节能惰行与制动平滑

- **节能惰行（默认开启）**：巡航/平直运行时，ATO 到达目标速度附近、控制目标稳定后把档位回 0，让列车靠自然阻力滑行（DMI C1 显示惰行）；速度低于目标速度超过 `coastband`（默认 2 km/h）后才重新牵引，形成“牵引—惰行”循环，而不是持续小牵引把速度钉在目标值。实际巡航速度会在推荐速度下方约 `coastband` 内波动（默认目标 70 km/h 时约 68~70 km/h）。
- **不惰行的场合**：推荐速度正在下降（进站停车曲线、区间限速曲线，`recAccel < -coastmaxreferencerate`）、目标速度仍在上升（尚未到速）、需要制动或速度超过目标时，ATO 不进入/立即退出惰行并正常跟踪/制动；到速稳定后即使前馈仍为小幅正值也会及时回 0 档。因此进站末段仍按推荐速度曲线控制，不会因为节能而冲过停车点。`coasting = false` 可完全关闭惰行。
- **停车末段平滑**：进站推荐速度仍是 `v = √(2·a_recommend·s)`；ATO 对控制目标下降改为一阶低通（`controltargetfallseconds`），只对超过 `controltargetdropband` 的突降立即跟随；同时用 `accelslewrate` 限制目标加速度变化率。旧停车保护在名义曲线最后几厘米仍会要求接近满制动的问题已修正：默认 `stopmarginmeters = 0` 时，名义 2 km/h/s 曲线所需减速度远低于 `stopguardratio` 阈值，停车保护不会在最后几厘米误触发；一旦保护因真正过快/越过停车点介入，会绕过限斜率/惰行/逐级加档直接输出最大常用制动档，优先保证停车安全。
- **制动档位防抖**：制动档位带滞回（`brakenotchhysteresis`，默认 5% 最大常用制动压力）和最短保持（`brakenotchminholdms`，默认 250 ms，仅抑制向更轻制动档的减档，降到 0 档不限制）；扩展制动档位从最轻档开始按 `brakenotchstepup/down`（默认 3/2 档）逐级施加和缓解，不再一次跳到高制动档。常规 8 档制动仍每次最多移动 1 档。
- 所有时间常数与上述参数集中在 `UrbalisConfig.ini` 的 **`[ato]`** 段，默认值见 [CONFIG_REFERENCE.md 的 `[ato]` 段](CONFIG_REFERENCE.md#ato)。首次 ATO 控制会写日志 `ATO调参: ...`，惰行状态变化写 `ATO惰行: active=True/False, ...`，便于确认参数与行为。

### ATO 扩展制动档位

ATO 制动时按车辆 `PressureRates` 中各档位的压力比例选档。若车辆在非常制动档之后追加了仅供 ATS 使用的扩展档位，可在插件中启用：

1. 车辆 `Parameters.txt`（按制动方式在 `[Ecb]` 或 `[Smee]` 段）：
   - `BrakeNotchCount`：手动常用制动档位数（如 tm10000 为 `7`）；
   - `PressureRates`：至少 `BrakeNotchCount + 2` 个值，依次为 `0`（缓解）、`BrakeNotchCount` 个常用档、1 个非常制动档，之后追加 N 个扩展档位（应单调递增，第一项可小于前面的值）。
2. 插件 `UrbalisConfig.ini` 的 `[operation]`：
   - `extendedbrakenotches = N`：扩展档位数，须与追加值个数一致；`0` 为不使用（默认）；
   - `brakepressurerates`（可选）：与车辆 `PressureRates` 完全一致的逗号分隔回退值；优先读取车辆实际参数，留空即可；
   - `maxservicedeceleration`：最大常用制动减速度（km/h/s，负值），按车辆能力填写；tm10000 示例为 `-3.5` 或 `-3.3`，不要沿用默认 `-4`。

`extendedbrakenotches` 是唯一开关：`0` 时不使用扩展档；`N` 时只用非常制动档后的前 N 个条目，非常制动档本身不由 ATO 使用；N 超过实际数量时截断，没有扩展条目时回退常规常用制动档。配置只在插件启动时读取，修改后须重启 BVE/场景。开启日志后，首次 ATO 制动会记录常规档位数、`PressureRates` 项数、配置扩展数和实际扩展数。

tm10000 车辆已包含 31 个扩展值，无需改动车辆：`[operation]` 中设 `extendedbrakenotches = 31`、`brakepressurerates =`（留空）、`maxservicedeceleration = -3.5`。

### ATO 扩展牵引档位

BVE 没有类似 `PressureRates` 的牵引压力比例接口。ATO 要使用比手动 `PowerNotchCount` 更多的牵引档位，须由车辆性能表提供更多牵引特性曲线：

1. 车辆 `Notch\Notch.txt` 指向的功率性能表：
   - 参数表（`P-Prmtr`）定义 N 条牵引曲线列，`RequiredNotch_Up` 通常为 `2..N+1`，`RequiredNotch_Down` 为 `0..N-1`；
   - `Force` / `MaxForce` / `Current` / `MaxCurrent` / `NoLoadCurrent` 表也要有对应 N 列。
2. 插件 `[operation]`：
   - `extendedpowernotches = N`：扩展后的 ATO 牵引档位**总数**（含手动档位对应的曲线），例如 E217 / tm10000 为 `31`；`0` 为只使用手动 `PowerNotchCount` 个档位；
   - `powernotchtranslation = a, b, c, ...`：可选，手动 P1..PM 分别映射到的 ATS 输出档位序号；须严格递增，长度覆盖手动档位数，是否填写取决于曲线布局。

#### 兼容布局（推荐）

- 第 `1..M` 条（`M = PowerNotchCount`）牵引曲线保持原手动 P1..PM 不变；第 `M+1..N` 条放 ATO 专用细档位曲线，与手动曲线完全隔离。
- `RequiredNotch_Up = 2..N+1`、`RequiredNotch_Down = 0..N-1`；`powernotchtranslation` **留空**，手动 P1..PM 直接输出 1..M；ATO 只在 `M+1..N` 中选档，不会使用手动曲线。
- 双系统/多插件共用车辆必须采用此布局。LCF100-DT 等车辆侧插件会按司机手柄和自身 ATP 改写 `AtsHandles`，不调用 Urbalis 的档位映射；扩展档位（如牵引 P6..P31、制动 B10..B40）只有 Urbalis 自己使用。同时运行多个系统时，仍需系统选择层保证同一时刻只有一个系统拥有最终 `AtsHandles` 输出权；Urbalis 预留了 `Urbalis888.VehicleInterface.AtsOutputSuppressed`：置 `true` 只屏蔽 Urbalis 对 `AtsHandles` 的写入（不重置面板和内部状态），置回 `false` 恢复，详见 [车辆侧插件接口说明](Urbalis888VehicleExample/README.md)。
- E217 扩展测试车采用此布局：1..5 为手动曲线，6..31 为 26 条独立 ATO 曲线；使用独立车辆和 `UrbalisTest_Extended*.txt` 场景。

```ini
[operation]
extendedpowernotches = 31
powernotchtranslation =
```

#### 重排布局

手动档位不是前 M 条曲线时（如 tm10000 手动 4 档，31 条曲线连续细分，P1..P4 只命中很弱的曲线），必须配置 `powernotchtranslation`，把手动档位映射到对应细档，例如 tm10000 为 `1, 10, 22, 31`。

这种映射依赖 Urbalis 的 ATS 输出：如果 Urbalis 输出会被切除而由 LCF100 或纯手动接管，不要采用重排布局，除非另有始终运行的共享映射层。对应配置为 `extendedpowernotches = 31`、`powernotchtranslation = 1, 10, 22, 31`。

#### 选档与保底

- 插件读取 BVE 车辆的功率档位数和当前速度下各档的 `Force` 曲线，按目标牵引比例选择牵引力最接近的档位；只有车辆实际提供的曲线多于手动档位时才启用扩展牵引。
- 读取不到性能曲线或曲线不足时，保持原手动档位线性映射，不会输出车辆不存在的扩展档位；曲线数足够但取力失败时，回退到按手动档位数线性取整并记录日志。
- `powernotchtranslation` 留空时，ATO 只评估 `M+1..N` 的 ATO 曲线；配置映射的重排布局评估全部 `1..N` 曲线。ATO 输出可能大于 `PowerNotches`，BVE 会使用对应扩展曲线；映射只作用于手动输入，ATO 输出不会二次映射。
- 配置只在启动时读取，修改后重启场景。首次 ATO 牵引会记录 `ATO牵引档位: 手动=..., 车辆牵引曲线=..., 配置扩展=..., 实际使用=..., 模式=..., 手动映射=[...]`，曲线不可用时记录回退提示。

## 6. 线路配置入口

### 6.1 配置文件与模板

- `UrbalisConfig.ini`：车辆插件配置（DMI、车长、字体、速度、按键等），放在车辆插件 DLL 同目录。
- `UrbalisMapConfig.ini`：MAP 插件配置（通信周期、前车识别、防护距离等），放在 MAP 插件 DLL 同目录。
- `UrbalisWayside.json`：轨旁设定（车辆初值、限速、防护点、CBTC 区域、信号点灯方案、车站等），放在 MAP 插件目录。

所有 INI 键的默认值、单位和取值范围见 [CONFIG_REFERENCE.md](CONFIG_REFERENCE.md)。可直接复制的完整注释模板：

- [Samples/UrbalisConfig.sample.ini](Samples/UrbalisConfig.sample.ini)
- [Samples/UrbalisMapConfig.sample.ini](Samples/UrbalisMapConfig.sample.ini)
- [Samples/Urbalis888VehicleExample.sample.ini](Samples/Urbalis888VehicleExample.sample.ini)

`UrbalisWayside.json` 的完整字段、示例和校验规则见 [UrbalisWayside.README.md](Urbalis888Map/UrbalisWayside.README.md)；应答器布置见 [BEACON_STANDARD.md](BEACON_STANDARD.md)；TDT 等模型见 [Samples/Signals/README.md](Samples/Signals/README.md)；车辆侧示例插件与接口见 [Urbalis888VehicleExample/README.md](Urbalis888VehicleExample/README.md)。配置只在插件启动时读取一次，修改后须重启 BVE/场景。

### 6.2 常用配置项

- `[operation] departureallowleadseconds = 5`（范围 `0..300`）：在要求开门的实体站已开过至少一次门、车门关闭，或虚拟站已在停车点停稳且未扣车后，发车倒计时剩余不超过 N 秒时提前显示 M6“允许发车”并发出发车音；`0` 仅到点显示。DEP 倒计时和 TDT 不变，详见[发车与起步](#43-发车与起步)。
- `[safety] trainlength`：列车长度 [m]，只由该键决定（不读取 BVE 车辆长度）；按实际编组填写，`<= 0` 时按 160m 兜底。
- `[operation] acceleration`、`maxservicedeceleration`、`recommenddeceleration` 等：按车辆实际牵引/制动能力调整；扩展档位键见第 5 节。
- `[ato]`：ATO 控制时间常数、节能惰行和制动档位平滑调参（默认即可用）；键表与调法见 [CONFIG_REFERENCE.md 的 `[ato]` 段](CONFIG_REFERENCE.md#ato)。常用如 `coasting`、`coastband`、`accelslewrate`、`brakenotchhysteresis`、`brakenotchminholdms`、`brakenotchstepup/down`。
- `[display] dialspeedmax`：速度表量程可选 `100`、`120`、`140`、`160`、`180`，其他值归一到最近值；`[safety] targetspeedshowdistance` 控制目标速度/距离条最大显示距离（默认 1000m，仅 CM 显示）。
- 主插件配置不含 `passDisplayDistance`（在 JSON 中）和 `panel.key`/`panel.bypass`（在车辆侧示例插件配置中）；DMI、面板和按键见 1.4、2.1、2.2 节。

### 6.3 应答器布置要点

- 无源 FB：校准每轮 2 个、图例间距约 21m；定位约每 500m 一个，保证丢失一个后 1000m 内仍能遇到两个；信号接近前/后天线各 1 个（67m 车长示例约 30m）、折返区按信号接近规则、车站精确停车点前约 30m 和约 3m 布置（双向通过站需覆盖两个方向）。
- 有源应答器：进路闭塞区域外的信号机设主应答器（96801，信号机前 1m）；填充应答器（96802）可选，按列车制动性能布置；填充应答器可放在前前个信号机，中间闭塞未开放时不得用其 MA 覆盖已有 MA。
- **进路闭塞区域内不布置 BM 信标（96801/96802）**：该区域为 CBTC 固定闭塞区且不启用 ATO，信号机始终点亮由轨旁逻辑保证。区域内的 96803 定位 FB（供记忆定位失败后重新定位）与 96804/96805 仍按需布置。
- 完整图文与测试线路实现见 [BEACON_STANDARD.md](BEACON_STANDARD.md)。

### 6.4 Wayside JSON 要点

字段、示例和校验规则以 [UrbalisWayside.README.md](Urbalis888Map/UrbalisWayside.README.md) 为准。与驾驶直接相关的要点：

- 不连续 CBTC 区域用 `territories` 配置（如 `[{ "start": 0, "end": 3000 }, { "start": 5000, "end": 9000 }]`），会覆盖 `territory`，相邻或重叠区段合并；车尾完全出清一个区域后失去定位，进入下一区域需重新定位并完成头部识别。
- `vehicle.deviceCapability`：`0` 无设备、`1` 仅点式 BM、`2` 完整 CBTC；上电默认硬编码为 **CM CBTC**，JSON 无需写 `vehicle.initialLevel`（仅调试时可显式覆盖 `0` IXL / `1` BM / `2` CBTC，省略即 `2`，只在场景开始应用一次；默认 CM CBTC 不代表已完成定位、识别或通信）；`vehicle.destination` / `trainNumber` 为目的地和车次号，`stations[].name` 为 DMI 站名来源。
- `minTrainLength`：头部识别和 CBTC 升级使用的轨旁最小车长 [m]（未配置/非法兜底 160m）；`stationMotionEndpoint` 默认 5m；`signalLightingScheme` 可选 `Dark`/`LitApproachDark`/`Lit`/`LitSpecial`。
- 车站字段：`pass`、`nextStationId`、`doorSide`、`routeOpenTime`、`departureTime`、`closeRequestTime`、`platformLength`、`autoTurnback`、`atbValidDistance`（默认 40m，0 沿用平台占用范围）、`passDisplayDistance`（默认 300m，可在顶层或站级设置）、`hasPlatformDoors`、PSD 延迟/时长参数、`virtual`。
- 进路闭塞与记忆定位：顶层 `routeBlockZones`（`{start,end}` 数组，必须完全位于 CBTC 区域内，
  区内固定闭塞、信号机始终点亮、不做正常识别、不启用 ATO、不布置 BM 信标 96801/96802）；
  虚拟站可加 `memoryLocalization: true` 启用记忆定位。`nextStationId: -1` 表示无下一站信息
  （DMI 显示 `---`）。详见
  [UrbalisWayside.README.md](Urbalis888Map/UrbalisWayside.README.md)。
- 使用 ATB 时，把出发站的 `nextStationId` 指向下一座 `virtual=true` 的虚拟车站；虚拟车站通常设 `nextStationId: 0`。
- 所有时间使用 `HH:mm:ss`，留空字符串表示未配置；JSON 只做自身校验，不回退读取 BVE `Stations.csv`。

## 7. 日志与排查

### 7.1 MAP 日志

路径：`Urbalis888Map 插件目录/urbalis888-map.log`；每次启动 BVE 重新创建，每个场景有标题。常用行：

```text
Station: 车辆位置 ... -> 车站 ...
Identification: head=..., done=..., routeOpen=..., location=..., MA=...
OBCU: level=..., localised=..., radio=..., identified=..., MA=...
BmMain: signal=..., beacon=..., sendData=..., stop=..., protect=...
BmSignal: nextSignal=..., displayedStop=true, ...
BmBlock: currentBlock=... occupied by preceding train, ...
```

其中 `BmMain` 表示通信 BM 使用前方信号机主应答器 `SendData` 延伸授权；`BmSignal` 表示前方信号机显示禁止，BM 不会越过；`BmBlock` 表示固定闭塞仍被前车占用，通信 BM 不授予向前授权，按无授权/超速处理；`OBCU` 行只在等级、定位、识别、移动授权或信号保护状态变化时输出。

### 7.2 车辆插件日志

在 `UrbalisConfig.ini` 中设 `[general] logfile = true`，日志位于 `Urbalis888 插件目录/urbalis888-plugin.log`，每个场景有分隔标题。与 ATO 扩展档位相关的关键行：

```text
ATO调参: feedforward=2.00s, speedResponse=1.60s, notchInterval=120ms, accelDeadband=0.12, dirSwitch=0.40, targetRise=1.20s, targetFall=0.20s, targetDropBand=2.00, coast=True (enter=0.50, band=2.00, maxRefRate=0.20), stopLookahead=0.10s, stopMargin=0.00m, stopGuardRatio=0.90, accelSlew=2.00, brakeHyst=0.05, brakeHold=250ms, brakeStep=3/2
ATO惰行: active=True, speed=69.9, rec=70.0, target=70.0, coastEnter=0.50, coastBand=2.00
ATO制动档位: 常规=8, 压力率=41项(BVE车辆), 配置扩展=31, 实际扩展=31
ATO牵引档位: 手动=5, 车辆牵引曲线=31, 配置扩展=31, 实际使用=31, 模式=扩展, ATO牵引档位范围=6..31, 手动映射=[]
ATO档位变化: speed=68.1, rec=70.0, target=70.0, accel=0.52, rawAccel=1.19, desired=2, output=1, coast=False
ATO控制状态: controlling=true, driveMode=AM, atoEngaged=true, ebState=None, speed=...
ATO保持制动: active=true, doorOpen=False, stoppedWaiting=True, driveMode=AM, notch=4
自动紧急制动: speed=..., ebSpeed=..., ebZeroTrigger=..., holdDisplayZero=..., holdAtStopMoving=..., overrun=..., hold=..., stopped=..., arrived=..., location=..., stop=..., MA=..., level=..., driveMode=...
超速紧急制动: speed=..., ebSpeed=..., level=..., driveMode=..., location=..., MA=...
紧急制动缓解: speed=..., level=..., driveMode=..., location=...
发车指示: state=Allowed, remaining=4.2s, doorOpenedAtStation=True, arrived=True, virtualStopped=False, requiresDoorOpen=True, hold=False, atbTransient=False
ATC重启: 请求 source=系统键（按下保持）, delay=5.0s, duration=40.0s, bypass=False
ATC重启: 开始 duration=40.0s, 轨旁识别重置为Non-CBTC, bypass=False, 施加紧急制动(输出屏蔽=False)
ATC重启: 完成（驾驶室仍激活，直接进入正常流程并重新做 ATC 初始化/定位初始化）
ATC重启: 完成（ATC旁路仍打开，保持旁路EUM，关闭旁路后重新初始化）
ATC重启: 请求 source=系统键（按下保持），ATC旁路保持打开, delay=5.0s, duration=40.0s, bypass=True
ATC重启: 开始 duration=40.0s, 轨旁识别重置为Non-CBTC, bypass=True, ATC旁路保持打开（手动手柄透传，不施加ATC制动）
ATC旁路: ON driveMode=EUM, ATC输出已停止, 轨旁识别重置为Non-CBTC
ATC旁路: OFF，定位/识别/ATC初始化已重置
SoundManager: 场景重载后重新初始化
SoundFactory loaded: 8 sounds
```

- `ATO制动档位` / `ATO牵引档位` 在首次进入相应控制时输出一次，用于确认车辆压力表/功率曲线数量与扩展配置匹配；
- `ATO调参` 在首次 ATO 档位计算时输出一次，打印 `[ato]` 段实际加载的所有参数，用于确认修改是否生效；
- `ATO惰行` 在节能惰行进入/退出时输出，记录速度、推荐速度、控制目标、`coastenterband` 和 `coastband`；
- `ATO档位变化` 在输出档位变化时记录速度、推荐速度、平滑后的控制目标 `target`、经 `accelslewrate` 限斜率后的 `accel`、原始目标加速度 `rawAccel`、期望档位 `desired`、实际输出 `output` 以及是否处于惰行 `coast`；
- `ATO控制状态` 在 ATO 是否真正控制的状态变化时记录；若输出突然归零，先看 `ebState` 或 `atoEngaged`。
- `ATO保持制动` 在开门施加制动/ATO 停稳保持制动状态变化时记录；AM 停稳等待下一次启动或接管时 `active=True, stoppedWaiting=True`，RM/CM 不输出该制动。示例车辆日志中 ATO 停稳等待时 `ATO 输出` 会显示 `P0 B4`，转入 CM/RM 后显示 `ATO 输出: 无效`。
- `自动紧急制动` / `超速紧急制动` / `紧急制动缓解` 记录 EB 触发/缓解原因、实测速度、EB 干预速度、扣车与停稳状态、位置、停车点和移动授权；`holdDisplayZero=True` 表示扣车停稳显示归零（不会单独触发 EB），`holdAtStopMoving=True` 表示扣车站内真实移动，`overrun=True` 表示越过移动授权终点。
- `发车指示` 在 M6 状态变化时记录剩余秒数、本次是否已开门、是否到站/要求开门/扣车/ATB 瞬态，用于确认提前显示和开门条件。
- `ATC重启` / `ATC旁路` 记录系统键请求、开始/完成、取消、进入/恢复旁路以及轨旁识别重置；MAP 日志同时输出 `AtsMode: Bypass` / `Restarting` / `Normal`，`OBCU` 行带 `ats=` 字段，`Identification: head=False, done=False` 表示轨旁识别已重置。重启期间“ATC重启，进行维护”为高优先级闪烁消息，其他消息保留。

### 7.3 常见问题

**DMI 不显示**：检查 `hmiquad` 是否填写、车辆面板坐标是否正确；`touch = false` 时仍显示但不能点击。

**无法升级 CBTC**：检查是否已通过两个应答器定位、无线是否可用、头部识别是否完成、是否在 CBTC 区域、是否被近处信号机升级保护阻止、是否选择了强制 BM。

**无法进入通信 BM**：检查设备能力是否为 `2`、无线可用、已定位并识别、处于 CBTC 区域、是否按 RM 且未预选 BM、是否被信号机升级保护阻止。

**没有显示“允许发车”**：检查 CBTC 等级、停稳在停车点、未扣车、ATB 瞬态结束、已配置 `departureTime`，并确认 `departureallowleadseconds` 的值。实体站还需本站要求开门（`doorSide` 非 0、非跳停/虚拟站）、已到站并实际开过至少一次门、车门/站台门关闭；虚拟站需已在停车点停稳（`virtualStopped=True`），无需开门。

**TDT 不显示**：确认线路已加载 `TDT` 结构模型且 MAP 插件已正常加载；TDT 不是文字标签，需要在地图中实际放置 `TDT` 结构。

**记忆定位 `L` 状态不对**：确认 96804 的 `Optional`（1 成功/0 失败）、列车是否从
`memoryLocalization: true` 的虚拟站出发；确认前闪烁、成功后固定、失败后打叉。失败后需在
转换轨前重新经过 2 个 FB（96803）定位并完成正常识别。

**快速初始化不升级 CBTC**：检查 96804 是否成功、96805 是否读到、无线电是否覆盖当前位置、
是否已定位；此时按 RM 以 RM/IXL 人工驾驶、保持 IXL 到正常识别属正常。确认失败或未升级时在
转换轨完成正常识别后升级 CBTC（自动由 RM 转 CM）。

**上电显示 CM IXL 或无法按 RM**：`CM IXL` 是不存在的组合。上电默认应为 CM CBTC（写死默认，
JSON 不需要写 `vehicle.initialLevel`）；若 JSON 显式写了 `initialLevel: 0` 会以 RM/IXL 开始。
记忆定位确认前应显示 CM CBTC + `L` 闪烁，因无 MA 而 EB 干预 3 km/h，此时按 RM 进入 RM/IXL
（若仍无法按 RM，检查驾驶室已激活、换向手柄在前进位、速度低于 `rmspeed`）。

**库内不牵引/信号全红**：检查 `routeBlockZones` 是否完整落在 CBTC 区域内、前方固定闭塞是否
被他列车占用、无线电是否正常；进路闭塞区信号始终点亮但会按闭塞占用显示红灯。

**进路闭塞区无法启用 ATO**：属正常设计——该区域默认不启用 ATO，启动按钮熄灭、已接通的
AM 会自动退出为 CM；请人工 CM 驾驶至车头离开 `routeBlockZones` 后再按 ATO 启动按钮。
若在区外仍无法接通，再按“无法进入 AM”的日志原因逐项检查（定位、控制级别、下一站、MA 距离等）。

**ATO 不牵引、牵引/制动频繁切换**：
- 确认使用扩展测试场景 `UrbalisTest_Extended*.txt`，日志中 `车辆牵引曲线=31`、`实际使用=31`；
- 兼容布局下 `powernotchtranslation` 必须留空，手动/LCF100 使用 P1..P5，ATO 只使用 P6..P31；
- 查看 `ATO档位变化` / `ATO控制状态`，区分目标加速度在 0 附近变化还是 `ebState`/`atoEngaged` 中断控制；`rec` 为原始推荐速度，`target` 为平滑后的控制目标，`coast` 表示是否处于节能惰行；
- 到速后档位在 0 和牵引之间按约 `coastband` 的速度回落循环，属节能惰行正常现象；`ATO惰行` 会记录进入/退出，`ATO档位变化` 不再出现高频牵引/制动交替；
- 控制目标对约 600ms 周期的推荐速度台阶采用一阶低通（`controltargetriseseconds` / `controltargetfallseconds`），仅单次下降超过 `controltargetdropband` 时立即跟随；另有 `accelslewrate`、`brakenotchhysteresis`、`brakenotchminholdms` 和扩展档位 `brakenotchstepup/down` 抑制档位抖动；
- 若仍频繁切换：先适当增大 `[ato] coastband`（如 2.5~3.0）或 `directionswitchthreshold`，并检查 `ATO调参` 中参数是否生效；不要把 `speedresponseseconds` 调得过小；
- 检查 `maxservicedeceleration`、`acceleration` 是否与车辆实际加减速能力匹配。

**ATO 到速后速度掉到推荐速度以下（不是故障）**：默认开启节能惰行，巡航时 ATO 会回 0 档滑行，速度在推荐速度下方约 `coastband`（默认 2 km/h）内波动，直到低于该带宽才重新牵引；进站/限速曲线中不会惰行。想更贴近推荐速度可把 `[ato] coastband` 降到 1.0~1.5，想更省电可增大到 2.5~3.0；完全关闭设 `coasting = false`。查看日志 `ATO惰行: active=True/False` 确认。

**ATO 停车末段制动偏猛 / 制动档位抖动**：
- 确认 `[ato]` 段已被读取（日志 `ATO调参:`）；旧版症状主要来自目标速度“保持后突跳”和旧停车保护在最后几厘米误判满制动，现已改为连续下降低通、加速度限斜率及物理包络兜底；
- 默认 `stopmarginmeters = 0` 时名义进站曲线不会触发停车保护；仍觉得制动施加偏猛：先把 `accelslewrate` 从默认 2.0 降到 1.0~1.5（更柔和）；
- 若进站末段仍冲过停车点，可把 `stopguardratio` 降到 0.85~0.80 或把 `stopmarginmeters` 增到 0.02~0.05 让保护更早介入（注意保护介入会立即输出最大常用制动档，优先保证不越过停车点）；
- 制动过程中档位仍抖动：把 `brakenotchhysteresis` 提高到 0.08~0.10、`brakenotchminholdms` 提高到 300~400 ms；扩展制动档位可把 `brakenotchstepup` 降到 2、`brakenotchstepdown` 降到 1；
- `accelslewrate` 不宜过低（否则停车距离变长），`brakenotchminholdms` 仅抑制向更轻制动档的减档、不影响增档，降到 0 档不受保持时间限制；调整后查看 `ATO档位变化` 的 `accel`/`rawAccel`/`desired`/`output` 序列。

**快停车前/停稳时异常触发紧急制动**：先查看 `urbalis888-plugin.log` 中的 `自动紧急制动` / `超速紧急制动` / `紧急制动缓解`。扣车停稳显示归零不再单独触发 EB，扣车站内真实移动阈值为 0.5 km/h；若仍触发，按日志中的 `holdAtStopMoving`、`overrun`、`ebZeroTrigger`、`location/stop/MA` 判断是真实移动、越过移动授权终点还是超速。`ATO控制状态` 行记录在自动 EB 判定之前，是否触发 EB 以 `自动紧急制动` 行为准。

**开门/ATO 停稳时没有保持制动，或 RM/CM 下被强制制动**：检查 `ATO保持制动` 与示例车辆日志的 `ATO 输出`。仅 ATO 有效（AM 且无 EB 干预）时输出 B4 保持制动：ATO 停稳等待下一次启动或接管期间持续输出，再次接通 ATO 或转 CM/RM 后解除；RM/CM 下不输出该制动。

**ATC 重启键按了没反应**：确认使用的是系统键 `F9`（或 `[keys] atcrestart` 配置），并且**持续按住**达到 `atcrestartdelay`（默认 5 秒）；提前松开取消。ATB 激活/到达待激活时拒绝重启；重启期间不响应再次触发。DMI 菜单“重启 → 确认重启”也可触发（等待 5 秒开始）。查看日志中的 `ATC重启:` 行。

**ATC 重启完成后 DMI 屏保/不能动车**：重启完成后直接回到默认 CM CBTC、未定位状态。驾驶室仍激活（钥匙开）时会立即自动重新做 ATC 初始化测试与定位初始化，正常页面显示 CM / CBTC，无需循环钥匙；若钥匙已关闭则显示普通未激活屏保，点屏可显示页面 `caboffwakeseconds`（默认 10 秒）后自动回屏保，打开钥匙激活后同样直接初始化。动车前需完成 ATC 初始化测试与定位初始化（库内记忆站重走 96804/96805，正线经 2 个定位 FB + 头部识别）。若重启过程中左下角未显示 `--/--/---- --:--:--`、提示信息在按住未满 5 秒时提前出现或重启期间未施加紧急制动，请反馈日志与截图。

**ATC 旁路时列车移动出现红针/红方块**：这是旁路下的规定显示——EB 干预速度固定为 0，列车移动时只显示红针与红方块，不发声、不施加 ATC 制动，也不显示 M8 红手；由司机手动驾驶。旁路期间不响应 ATO/RM/BM/ATB 键，仅门模式键可用；再按一次旁路键恢复，恢复后需重新定位初始化。若要在旁路下也能通过车辆硬件按钮触发，可由车辆侧插件驱动（当前默认系统键 `F9` / `F10`）。

**C4 制动力减小图标不显示**：确认车辆侧反馈 `VehicleInterface.BrakeForceReduced = true`；示例车辆插件按系统键 `G` 切换模拟（`[keys] brake_force_reduced`，初始值 `[brakes] initial_reduced`）。该状态只影响 DMI C4 区显示，不参与制动计算；正常/无反馈时不显示。

**不关闭 BVE 直接重新加载场景后没有提示音**：已在 `SoundManager` 修复——BVE 重载场景会销毁并重建插件实例（静态字段保留），此前 `Dispose()` 把静态 `disposed` 永久置真，导致重载后 DMI 提示音被短路。现在重载时 `Initialize()` 会清除 `disposed`、重置场景状态并重新加载 8 个提示音；正常重载后车辆插件日志应出现 `SoundManager: 场景重载后重新初始化` 与 `SoundFactory loaded: 8 sounds`。若仍无声，请检查这两行日志以及 `SoundFactory unavailable` / `Sound load failed` 记录。

**PSD 未关闭（未锁闭）图标提前消失**：M8 帧 2 现完全由轨旁 `PsdOpen` 驱动（要求已定位、已识别且通信/设备能力有效）；MAP 日志在动作开始/进行/完成时输出 `PSD: 计划关闭 ...`、`PSD: 动作中（未完全关闭）`、`PSD: 动作完成 完全关闭`。若图标在 `PSD: 动作完成 完全关闭` 之前消失，请把 MAP 日志的 `PSD:` 行与车辆插件日志一并反馈；注意 EB（红手）与打滑图标按优先级会优先于帧 2，ATC 重启/旁路页按各自规定不显示 M8。

## 8. 运行要求

- Windows 10 1803 或更高版本；
- .NET Framework 4.8；
- 支持 Direct3D 11 的显卡；
- BVE Trainsim 5.8 / 6；
- BveEX 插件框架。
