# Urbalis 888 车辆侧示例插件

本插件演示车辆侧插件与 `CASCO_Urbalis888_Ats.dll` 的接口。它本身不是 Urbalis 的组成部分，
需要和 Urbalis 车辆插件一起加载；两者必须使用同一个 `CASCO_Urbalis888_Ats.dll`。

## 加载

车辆文件名 `.VehiclePluginUsing.xml` 中先列 Urbalis，再列本示例插件。示例：

```xml
<?xml version="1.0" encoding="utf-8" ?>
<BveExPluginUsing>
  <Assembly Path="..\..\Plugins\Urbalis888\CASCO_Urbalis888_Ats.dll" />
  <Assembly Path="..\..\Plugins\Urbalis888VehicleExample\CASCO_Urbalis888_VehicleExample.dll" />
</BveExPluginUsing>
```

本插件输出不需要复制 `CASCO_Urbalis888_Ats.dll`；它直接引用已经加载的 Urbalis 程序集。

## 与 Urbalis 的接口

接口类型为 `Urbalis888.VehicleInterface`，位于 Urbalis 车辆插件程序集。
轨旁站台门状态可通过 `Urbalis888.Map.PsdInterface` 读取（位于
`CASCO_Urbalis888_Map.dll`），包含当前车站的站台门开关、目标状态和未知状态。

### 车辆侧写入 Urbalis

| 属性 | 含义 |
| --- | --- |
| `KeySwitchOn` | 车辆钥匙开关是否打开；默认 `true`（没有车辆侧插件时保持原行为） |
| `DoorEnableBypass` | 门使能旁路开关是否打开；打开后车辆侧可以无视门使能直接开门 |
| `EmergencyBrakeRequest` | 车辆侧紧急制动请求；Urbalis 仅据此显示 EB 图标并播放原有提示音，实际制动由车辆侧最终 ATS 输出实施 |
| `BrakeForceReduced` | 车辆制动力减小反馈（`true` 时 DMI C4 区显示“制动力减小”图标；`false` 或无反馈时不显示）。只影响 DMI 显示，不参与 ATC 制动计算；ATC 重启/旁路时仍按该反馈显示 |
| `AtsOutputSuppressed` | 新旧信号系统转换预留：置 `true` 时 Urbalis 不再写入 BVE `AtsHandles`，用于让出最终手柄输出权；默认 `false` |

Urbalis 会读取钥匙开关：钥匙关闭时不接通 ATO、不输出门使能，也不触发自动开门。
门使能旁路会显示在 Urbalis 调试窗口中。旁路打开时自动模式不执行：Urbalis 不输出
`AutomaticDoorOpenMode` / `AutomaticDoorCloseMode`，也不发送自动开关门请求；车辆侧示例插件
忽略残留的自动请求，手动开关门按钮不再被自动模式屏蔽，由司机手动操作。

`AtsOutputSuppressed` 只屏蔽 Urbalis 对 `AtsHandles` 的最终写入（牵引、制动、换向、定速），
**不重置面板、DMI、内部状态或车辆接口输出**；Urbalis 仍会继续计算自身状态，面板和
上表“Urbalis 输出给车辆侧”的信号仍会照常更新。进入屏蔽时不会清空 `AtsHandles` 的当前值，
关闭后下一次 Tick 恢复写入。系统选择插件在把最终输出权交给另一套信号系统前应置 `true`，
交还 Urbalis 输出权时置回 `false`：

```csharp
Urbalis888.VehicleInterface.AtsOutputSuppressed = true;  // 屏蔽 Urbalis 写 AtsHandles
Urbalis888.VehicleInterface.AtsOutputSuppressed = false; // 恢复写入
```

### Urbalis 输出给车辆侧

| 属性 | 含义 |
| --- | --- |
| `DoorEnableLeft` / `DoorEnableRight` | 左 / 右车门使能 |
| `AutomaticDoorOpenLeft` / `AutomaticDoorOpenRight` | 自动开门触发电平；车辆侧在 false→true 上升沿开门一次 |
| `AutomaticDoorCloseLeft` / `AutomaticDoorCloseRight` | AA 自动开关门模式的关门触发电平；车辆侧在 false→true 上升沿关门一次 |
| `ATOValid` | ATO 有效：驾驶模式为 AM 且无 ATP 紧急制动/ATB 到达 EB 干预；ATO 停稳后控制脱开、等待下一次 ATO 启动或司机接管期间仍为有效；RM/CM 或 ATP 干预时为无效 |
| `ATOPowerNotch` | ATO 当前输出的牵引级位，直接为 BVE 牵引档位序号，不是百分比；`0` 为无牵引；启用扩展牵引时可能大于手动 `PowerNotchCount`（例如 E217 可输出到 P31） |
| `ATOBrakeNotch` | ATO 当前输出的制动档位序号，直接为 BVE 档位序号，不是百分比；`0` 为缓解，`1..BrakeNotchCount` 为常规常用制动，`BrakeNotchCount+1` 为非常制动（ATO 不会输出）；启用扩展制动档位时从 `BrakeNotchCount+2` 起为扩展档位，可能大于手动档位数。ATO 停稳等待下一次启动/接管或开门保持时输出保持制动档位（默认 B4；车辆制动档位不足时取最大常用档），RM/CM 不输出 |
| `AutomaticDoorOpenMode` | 当前 CBTC 门控有效、门使能旁路未打开且车门模式为自动开门（AM/AA） |
| `AutomaticDoorCloseMode` | 当前 CBTC 门控有效、门使能旁路未打开且车门模式为自动关门（AA） |

示例车辆插件在 `AutomaticDoorOpenMode` 为真时忽略手动开门按钮，在
`AutomaticDoorCloseMode` 为真时忽略手动关门按钮；BM/IXL 下自动门控不执行，手动按钮
仍按原逻辑工作。门使能旁路打开时自动模式不执行，示例插件忽略自动开关门请求，
手动按钮保持响应。

**开门施加制动 / ATO 停稳保持制动**：仅 `ATOValid` 为真（AM 模式且无 ATP 紧急制动/ATB 到达 EB 干预）时输出。ATO 停稳后 ATO 控制脱开、等待下一次 ATO 启动或司机接管期间持续输出保持制动档位（默认 B4），直到再次接通 ATO 或转 CM/RM；RM/CM 下即使车门打开，ATC 也不会输出该制动。示例日志中停稳等待期间会看到 `ATO 输出: P0 B4`，转入 CM/RM 后显示 `ATO 输出: 无效`。

**制动力减小图标（C4）**：车辆侧插件将 `VehicleInterface.BrakeForceReduced` 置为 `true` 时，DMI 在 C2-C3 与 C5 之间的 C4 区显示原始“制动力减小”图标（红叉制动盘）；置回 `false` 或无车辆侧反馈时该区域空白。示例插件默认用系统键 `G` 切换模拟（`[keys] brake_force_reduced`，初始值 `[brakes] initial_reduced`），并记录“制动力减小反馈: ON/OFF”日志；`[panel] brake_force_reduced` 可输出车辆指示灯（默认 `-1` 不输出）。

### ATO 输出档位与扩展档位

启用扩展牵引档位后，`ATOPowerNotch` 可能大于 `NotchInfo.PowerNotchCount`
（例如 E217 手动 5 个牵引档、扩展为 31 条功率曲线时，ATO 可输出 P6..P31）。
该值直接对应 BVE 的牵引档位序号；车辆侧插件如需显示或转发，应保留原始数值，
不要截断到 `PowerNotchCount`。判断是否为扩展档位可用
`powerNotch > notchInfo.PowerNotchCount`。

启用扩展制动档位后，`ATOBrakeNotch` 可能大于 `NotchInfo.EmergencyBrakeNotch`
（例如 E217 `BrakeNotchCount=8`、`EmergencyBrakeNotch=9` 时，扩展档位从 10 开始）。
该值直接对应 BVE 的制动档位序号（即车辆 `PressureRates` 数组下标）；车辆侧插件如需
显示或转发，应保留原始数值，不要截断到 `EmergencyBrakeNotch` 或 `BrakeNotchCount`。
判断是否为扩展档位可用 `brakeNotch > notchInfo.EmergencyBrakeNotch`。

示例插件当前行为：

- 调试文字把扩展档位显示为 `P16(扩展)`、`B10(扩展)`；
- 每次 ATO 有效状态或牵引/制动档位变化时写入 `urbalis888-vehicle-example.log`，
  例如 `ATO 输出: P16(扩展) B0` 或 `ATO 输出: P0 B10(扩展)`，便于验证扩展档位是否实际生效；
- `off_brake` / `reverser_brake` 联锁仍只使用手动可用的 `N` 或 `EB`
  （`EmergencyBrakeNotch`），不会把 ATO 扩展档位当作手动档位。

Urbalis 的车门模式由车载 ATS 键 `UrbalisConfig.ini` 的 `[keys] doormode` 循环切换
（MM/AM/AA），不再从 `UrbalisWayside.json` 读取 `doorMode`。

## 示例插件配置

`Urbalis888VehicleExample.ini` 与插件 DLL 放在同一目录。完整带中文注释的模板见
[Samples/Urbalis888VehicleExample.sample.ini](../Samples/Urbalis888VehicleExample.sample.ini)，
每个键的默认值、单位和取值范围见
[CONFIG_REFERENCE.md](../CONFIG_REFERENCE.md) 的“3. Urbalis888VehicleExample.ini”。
- `[panel] key` / `bypass` / `brake_force_reduced`：钥匙、门使能旁路、制动力减小反馈的原版面板输出索引；默认 `-1` 不输出。
  门模式开关的原版输出由 ATC 插件配置。
- 所有键位是 `System.Windows.Forms.Keys` 名称（普通键盘按键），不是 BVE ATS 键。
- 默认 `initial_on = false`，进入场景后先按 `K` 打开钥匙，否则手柄被联锁在中立/紧急制动侧。
- 换向器切换联锁：
  - 制动手柄必须处于 `reverser_brake` 指定的位置（默认 `EB`，留空则沿用 `off_brake`）才允许改变换向器；
    其他位置尝试切换时会被恢复为上一次允许的换向器位置，并写入日志；
  - BVE 跳站时，示例插件按 `Started` 事件传入的 `DefaultBrakePosition` 判断初始位置：
    紧急制动位（N+EB）时把钥匙恢复为未激活状态；非紧急制动位时直接视为驾驶室已激活；
    ATC 侧（Urbalis 插件）使用同一初始制动位置判定，非 N+EB 时直接视为 ATC 初始化测试已完成，
    仍依次显示“进行中”“成功”信息，但不等待正常测试时长。
  - ATB 激活期间由 Urbalis 以 ATO 输出控制车辆；车辆插件的钥匙退激活联锁不会让位，
    钥匙关闭时司机换向器/牵引/制动手柄仍锁定在中立/off 位置；此时按钥匙键可直接退出 ATB。
- 钥匙开关操作时：
  - 列车运行中按钥匙键无效，必须先停稳；
  - 只有在指定手柄位置才允许插入/拔出钥匙（打开/关闭钥匙条件一致）：牵引手柄 N、换向手柄 N、
    制动手柄与 `off_brake` 一致（`EB` 对应紧急制动位，`N` 对应制动零位）；
    其他手柄位置按钥匙键无效，不会切换钥匙状态；
  - 牵引手柄强制回零；
  - 换向手柄强制中立位；
  - 只允许两种手柄形态：
    - `N + EB`：换向 N、制动紧急制动（`off_brake = EB`）；
    - `N + N`：换向 N、制动中立/惰行（`off_brake = N`）；
  - 不在所选形态时自动强制到该形态。
- 车门操作：
- 驾驶室未激活（钥匙关闭）时，四个开关门按钮和自动开关门均无效；手动按钮不动作也不播放按钮音；
- 手动开门必须同时满足：列车已停稳、对应的 `DoorEnable` 为真；
  - 打开 `door_bypass` 后可以无视门使能直接开门；
  - 关门用对应关闭键，不要求门使能；
  - Urbalis 仅在 CBTC 等级下、车辆严格零速停准后、自动开门模式（AM/AA）给出一次开门触发时，示例插件自动开门；
    BM 等级下车门模式即使显示 AM/AA 也不会自动执行；
    原地切换 BM/CBTC 或门模式不会再次触发开门；
  - AA 模式下到达请求关门时间时，Urbalis 不再显示请求关门图标，而是给出关门触发，
    示例插件自动关门。
- 面板输出（写入 BVE 原版面板数组，索引对应车辆 `panel` 文件里的 `Subject = atsN`）：
  - 开门允许：Urbalis 有左右门使能，或门使能旁路激活时点亮；
  - 车门开：检测到车门开始打开后，等待 `door_open_complete_ms` 毫秒再点亮；
    BVE 本身没有“车门完全开启”状态；
  - 车门关：从 Conductor 的 `Doors.AreAllClosed` 判定，完全关闭才点亮；
  - 任一索引设为 `-1` 表示不输出该面板。
- `LeverText` 会在 BVE 原有的 N/EB 手柄文字后面追加“驾驶室已激活”或“驾驶室未激活”。
- 原版声音输出（写入 BVE ATS 声音数组，索引对应车辆 `Sound.cfg` 的 `[Ats]`）：
- `button_press` / `button_release`：四个开关门按钮的按下/抬起音效，可共用；
- `key_on` / `key_off`：钥匙插入/拔出音效（示例 E217r 使用 18/19）；
- `bypass_toggle`：门使能旁路开关的切换音效；
- 示例 E217r 的 `Sound.cfg [Ats]` 同时映射 16/17 按钮、18/19 钥匙、20/21 开关音效，均从 tm10000 车辆提取；
  - 任一索引设为 `-1` 表示不输出。

## 车掌与重开门

本插件使用 BveEx `ConductorPatch` 接管车掌的开关门（参考 BveEx ConductorPatch 示例和
[CityOneman](https://github.com/automatic9045/BveEx.Plugins.CityOneman)）。BVE 原车掌会在最后一扇门完全关闭后把车站索引推进到下一站；
如果列车仍停在原站，驾驶员再次按开门键，插件会判断当前位置仍属于上一站，
把车站索引退回后再开门，避免继续跳到下一站。

## 日志

日志文件：插件目录同级的 `urbalis888-vehicle-example.log`。记录钥匙、旁路、开关门、
门使能拒绝原因、ATO 有效状态与输出档位变化（含扩展牵引/制动档位）等。
