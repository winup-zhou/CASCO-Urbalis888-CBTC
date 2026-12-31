# Urbalis 888 CBTC 玩家说明

适用版本：**BVE Trainsim 5.8 / 6**（需要安装 [BveEX](https://github.com/automatic9045/BveEX)）。
**不兼容 OpenBVE。**

---

## 目录

- [1. 插件组成](#1-插件组成)
- [2. 安装](#2-安装)
- [3. 基本按键](#3-基本按键)
- [4. 驾驶模式与运营等级](#4-驾驶模式与运营等级)
- [5. 车站与 TDT](#5-车站与-tdt)
- [6. 线路作者配置](#6-线路作者配置)
  - [配置模板与 ATO 扩展档位](#6-线路作者配置)
- [7. 日志与排查](#7-日志与排查)
- [8. 运行要求](#8-运行要求)
- 配置速查：[CONFIG_REFERENCE.md](CONFIG_REFERENCE.md)

---
## 1. 插件组成

本插件包含两个部分：

| 部分 | 文件 | 作用 |
| --- | --- | --- |
| 车辆插件 | `CASCO_Urbalis888_Ats.dll` | DMI、驾驶模式、CBTC/BM 逻辑、声音等 |
| MAP 插件 | `CASCO_Urbalis888_Map.dll` | 轨旁信号、车站、移动授权、识别、TDT、站台门模拟等 |

两个插件需要同时安装。只装车辆插件时，也可以运行基础 ATS 逻辑，但无法使用完整 CBTC 和 MAP 功能。

推荐目录结构：

```text
任意插件目录/
├── Urbalis888/
│   ├── CASCO_Urbalis888_Ats.dll
│   ├── UrbalisConfig.ini
│   ├── Sounds/
│   └── 其余依赖 DLL
└── Urbalis888Map/
    ├── CASCO_Urbalis888_Map.dll
    ├── UrbalisMapConfig.ini
    └── UrbalisWayside.json
```

`Sounds` 文件夹和同目录依赖 DLL 必须与车辆插件 DLL 放在一起。

---

## 2. 安装

### 2.1 车辆插件

把 `CASCO_Urbalis888_Ats.dll`、`UrbalisConfig.ini`、`Sounds` 和依赖 DLL 放到插件目录。

在车辆文件同目录放置一个 `车辆文件名.VehiclePluginUsing.xml`，例如：

```text
YourVehicle.txt
YourVehicle.VehiclePluginUsing.xml
```

内容示例：

```xml
<?xml version="1.0" encoding="utf-8"?>
<BveExPluginUsing>
  <Assembly Path="..\..\Plugins\Urbalis888\CASCO_Urbalis888_Ats.dll" />
</BveExPluginUsing>
```

`Path` 可以按你的实际目录调整。仓库的 `Samples/VehiclePluginUsing.sample.xml` 可以直接改名使用。

### 2.2 MAP 插件

把 `CASCO_Urbalis888_Map.dll`、`UrbalisMapConfig.ini` 和 `UrbalisWayside.json` 放到同一个 MAP 插件目录。

在地图目录放一个 `UrbalisMapPluginUsing.xml`：

```xml
<?xml version="1.0" encoding="utf-8"?>
<BveExPluginUsing>
  <Assembly Identifier="UrbalisMap" Path="..\..\Plugins\Urbalis888Map\CASCO_Urbalis888_Map.dll" />
</BveExPluginUsing>
```

然后在线路 `Map.txt` 中加入：

```text
BveEx.MapPlugin.Load('UrbalisMapPluginUsing.xml');
```

仓库的 `Samples/Urbalis888Map.MapPluginUsing.xml` 可以作为模板。

### 2.3 DMI 位置

DMI 不会自动寻找驾驶台纹理，需要在 `UrbalisConfig.ini` 的 `[display]` 中设置 `hmiquad`：

```ini
hmiquad = 320,180;1120,180;1120,780;320,780
```

格式是驾驶台面板坐标中的：

```text
左上角;右上角;右下角;左下角
```

不设置或坐标不对时，DMI 不会显示在驾驶台上。车辆不同，坐标也不同，需要按车辆面板调整。

驾驶台面板按钮 / 指示灯索引可在 `UrbalisConfig.ini` 的 `[panel]` 中设置：

```ini
[panel]
; Panel 文件 panel[] 数组中的索引；-1 表示不输出
rm = 29
ato = 40
cbtc = 28
atb = 30
doormode = -1
```

分别对应 RM 按钮灯、ATO 启动按钮灯、CBTC 指示灯和 ATB 按钮灯。
`doormode` 为 ATC 车载的车门模式开关原版输出。钥匙、门使能旁路开关的原版面板输出由车辆侧
示例插件实现，不在 ATC 插件中配置。

---

## 3. 基本按键

| 按键 | 作用 |
| --- | --- |
| 默认 `A1` + `B1`（`ato_mode=single` 时仅 `A1`） | 满足条件时接通 ATO / AM |
| 默认 `A2` | RM 模式按钮；RM 指示灯亮起（速度低于 RM 限速且接近移动授权终点）时才可进入 RM |
| 默认 `B2` | BM 选择；列车停稳后按，再在 DMI 上选择强制 BM / 非强制 BM |
| 默认 `C1` | 循环切换车门模式：MM → AM → AA → MM |
| 默认 `C2` | ATB 按钮；驾驶室退激活后，ATB 有效时点亮，按下进入 ATB |
| 鼠标左键点击 DMI | 操作 DMI 按钮：司机号、菜单、亮度/音量、确认等 |
| BVE 自带功能 | 快速快进、手动跳站等 BVE 原有操作仍可使用 |

上述 A1/A2/B1/B2 是 BVE 的 ATS 键位名称，不是键盘上的普通字母键。
可在 `UrbalisConfig.ini` 的 `[keys]` 中改绑为任意 BVE ATS 键：

```ini
[keys]
ato_mode = single
ato1 = A1
ato2 = B1
rm = A2
bm = B2
doormode = C1
atb = C2
```

`UrbalisConfig.ini` 的 `[sounds]` 段可配置 BVE ATS 原版声音数组索引（对应车辆 `Sound.cfg` 的 `[Ats]`）：

```ini
[sounds]
buttonpress = 16
buttonrelease = 17
doormodetoggle = 20
```

- `buttonpress` / `buttonrelease`：ATO、RM、BM 按钮的按下/抬起音效；
- `doormodetoggle`：车门模式切换开关音效；
- 示例车辆另用 18/19 作为钥匙插入/拔出音效、20/21 作为开关开/关音效；
- 设为 `-1` 表示不输出。
示例 E217r 的 `Sound.cfg` 在 `[Ats]` 中把 16/17 映射到从其他车辆提取的
`UrbalisButtonPress.wav` / `UrbalisButtonRelease.wav`，18/19 映射到
`UrbalisKeyOn.wav` / `UrbalisKeyOff.wav`，20/21 映射到
`UrbalisSwitchOn.wav` / `UrbalisSwitchOff.wav`（均取自 tm10000 车辆），
按钮、钥匙和开关不再使用原车 ATS 叮声音。

可用键名：`S`、`A1`、`A2`、`B1`、`B2`、`C1`、`C2`、`D`、`E`、`F`、`G`、`H`、`I`、`J`、`K`、`L`。
`ato_mode = dual` 时需同时按下 `ato1` + `ato2`；设为 `single` 时只按 `ato1` 即可触发 ATO，
不使用 `ato2`（适合单按键车辆）。
`doormode` 用于循环切换车门模式：`MM`（手动开门）→`AM`（自动开门）→`AA`（自动开/关门）→`MM`。
AM/AA 自动门控只在当前真实处于 **CBTC** 时执行；BM/IXL、OFF、RMR 下即使车门模式显示为
AM/AA，也不会自动开门或自动关门。
示例车辆插件在自动开门模式（AM/AA）下忽略手动开门按钮，在自动关门模式（AA）下忽略
手动关门按钮；AM 模式仍允许手动关门。BM/IXL 下自动门控不执行，手动按钮不会被屏蔽。
修改后需重新载入场景；各绑定不要互相冲突。

车辆侧插件接口示例和 `Urbalis888.VehicleInterface` 说明见
[Urbalis888VehicleExample/README.md](Urbalis888VehicleExample/README.md)。

驾驶室与显示：

- 车辆侧插件报告驾驶室未激活（钥匙关闭）时，DMI 只显示橙色 `软件版本 XXX`；钥匙激活后即使换向手柄
在零位进入 OFF 模式，DMI 也不再熄屏；
  字体大小与日志区一致，位置每 5 秒在屏幕内随机移动，底色与 DMI 原始底色相同并受亮度控制。
点按 DMI 后显示既有正常页面（OFF 模式下即原有 OFF 页面）`caboffwakeseconds` 秒，随后恢复屏保。
- OFF 模式下已定位后不显示定位图标；尚未定位时仍显示未定位提示。
- 钥匙激活后的 OFF 模式，在已定位且有有效移动授权时正常显示停车窗、ATB、门使能等状态图标。
- 停车窗和门使能显示暂不要求完成识别，非通信 BM 已定位时也正常显示；无线状态图标始终显示。
- 司机号按钮和司机号内容只在驾驶室激活（钥匙打开）时显示；也只有驾驶室激活时才能打开
  司机号输入框并输入。驾驶室退激活时关闭输入框，未确认的输入恢复为打开前的已保存值。
- OFF 模式下不显示下一站/终点站站名（均显示 `---`）、发车时间、DEP/发车倒计时以及
  M6 请求关门/允许发车/扣车指示；右侧目的地显示 `--`。
- 示例车辆插件限制钥匙只能在指定手柄位置插入或拔出（开关条件一致）：`off_brake = EB` 时为
牵引 N + 换向 N + 制动 EB，`off_brake = N` 时为牵引 N + 换向 N + 制动 0；
其他手柄位置按钥匙键不会切换钥匙状态。
- 列车运行中不能操作钥匙，必须停稳后才能打开或关闭钥匙。
- 换向器只能在制动手柄处于 `reverser_brake` 指定位置时切换（默认 `EB`，留空沿用 `off_brake`）；
BVE 跳站后，示例车辆插件按 `Started` 传入的 `DefaultBrakePosition` 判断初始位置：
紧急制动位（N+EB）时把钥匙恢复为未激活状态，非紧急制动位时视为驾驶室已激活。
- 驾驶室未激活时，Urbalis 屏蔽来自司机换向器、牵引和制动手柄的输入，并保持换向 N +
  紧急制动；车辆侧插件在钥匙关闭时同时锁定司机换向/牵引/制动手柄（ATB 激活期间也锁定，
  车辆运动由 ATO 输出控制）。
- ATB 激活期间由 Urbalis 控制手柄并屏蔽司机手柄输入；即使输入手柄在 N + 紧急制动也可启动
ATO 运行。停稳后按钥匙键可直接退出 ATB。
- C5 司机室激活图标上三角表示当前司机室、下三角表示尾端；白色为未激活、绿色为激活、
  红色为 ATC 旁路。当前只使用“均未激活”（白/白）和“本端激活”（绿/白）两种状态。
- ATC 初始化测试的初始手柄条件由 BVE `Started` 事件传入的初始制动位置决定（紧急制动位视为
  初始 N+EB），不再通过读取实际手柄位置判断。未跳站时，仅在初始 N+EB 车站、驾驶室第一次
  激活后触发完整测试（不要求离开 OFF 模式）。退激活后再次激活不会重新执行完整初始化测试，
  只会提示一次“CM/AM 模式可用”。
  初始手柄不是 N + EB 时不会执行完整初始化测试，但仍会依次显示“ATC 初始化测试进行中”和
  “ATC 初始化测试成功”，随后标记初始化测试为已完成。
未跳站时开始初始化不会清除已有 DMI 消息记录；只有 BVE 跳站会清空消息记录。
初始化测试成功信息显示后，CM/AM 即可用；“CM/AM 模式可用”信息紧接在成功信息之后显示，
不再等待低/高优先级消息提示超时完成。
提示“CM/AM 模式可用”时要求驾驶室已激活、已定位且存在有效移动授权。
正常游玩（非跳站）过程中一旦初始化测试成功，之后在任意后续车站退激活并再次激活时，处于
OFF 模式期间不会提示；离开 OFF 模式且 CM/AM 确实可用时，提示一次高优先级“CM/AM 模式可用”。
正常游玩（非跳站）中 ATC 初始化测试成功后，后续正常车站不会重新执行完整初始化流程。
BVE 跳站会重置 ATC 初始化状态，并按 `Started` 传入的初始制动位置处理：紧急制动位（N+EB）
执行正常初始化测试；非紧急制动位按直接完成处理，仍依次显示“进行中”和“成功”信息，但不等待
正常测试时长。
  激活车辆即退出 ATB。
- CBTC 下车门模式为 AA 时，到请求关门时间后不再显示 M6 请求关门图标，而是直接请求车辆侧关门；
  门使能旁路打开时开门，M5 显示“无 ATC 授权开门”。
- 车门打开后至少等待 `doorcloserequestdelay`（默认且最小 5 秒）才会发出自动关门请求或显示
  M6 请求关门图标；即使计划关门时间早于开门后 5 秒，也会延后到满 5 秒。
- 停车窗、车门使能和 AM/AA 自动开门均要求车辆严格零速；每个停站自动开门只触发一次，
原地切换 BM/CBTC 或切换门模式不会再次触发自动开门。
- 自动开门在车辆零速停准后等待 `autodooropendelay`（毫秒，默认 1000ms）再请求开门。
- 驾驶室未激活（钥匙关闭）时，车辆侧手动开关门按钮和自动开关门均无效。
- PSD 由轨旁插件统一模拟并对外提供状态；关门延迟从检测到车门开始关闭时起算，
  不会等到车门完全关好后才开始关闭 PSD。
- 推荐速度指针始终不会大于紧急制动干预速度指针。
- 实际速度超过紧急制动干预速度指针（按 DMI 显示值）即触发紧急制动；
  加速时的速度增量按 openETCS `A_est1` 使用实测正加速度计算，不再仅在当前有牵引输出时计入。
- 如果最终 ATP 紧急制动干预速度为 0，或扣车站内列车开始移动，由 ATC 自己施加并保持紧急制动；
  司机、车辆侧或其他插件已经施加的 EB 会单独识别，不会被误算成 ATC 自动 EB。
- 越过移动授权（MA）终点后，只要列车仍在 MA 终点之外且 EB 原因为 ATC 自动触发，
  即使速度降到 0、EB 干预速度显示为 0，也不会自动解除紧急制动。
- DMI 的 EB 图标也覆盖其他插件通过最终 `AtsHandles` 施加的紧急制动，但其他来源的 EB
  不会写入 ATC 干预状态（红针/红方块）。EB 音效规则保持不变：ATB 到达/激活瞬态等原有
  不播放音效的场景不播放，其他插件 `AtsHandles` 的 EB 也不额外触发 EB 音效。
- 司机手动施加紧急制动后，在列车停稳前将制动手柄退回非紧急制动位即可缓解手动 EB；
  其他自动 EB 原因仍按各自条件保持。
- 警告与 EB 干预之间的速度裕量采用 openETCS/ETCS 固定速度裕量：低速度取最小值、
  高速度线性增大到最大值；警告始终位于 EB 干预指针之前。DMI 原有的指针和警告表示方式不变。

驾驶台上的 ATO 启动按钮灯：

- ATO 已接通常亮；
- ATO 未退出（仍处于 AM 模式）、尚未接通且当前不具备接通条件时保持常亮；
- 具备接通条件但尚未接通时闪烁；
- 其他模式下不具备接通条件时熄灭。

进入 RM 后，不会因为通信可用而被自动重新升级为 BM；需要正常选择 BM 或等待 CBTC 升级。
按 RM 时保留当前 BM 预选显示，但会结束此前 BM 的自动升级触发；如需再次自动升级为 BM，
需在 RM 下重新选择 BM。

---

## 4. 驾驶模式与运营等级

### 驾驶模式

- **AM**：ATO 自动驾驶。
- ATO 制动力分配读取 BVE 车辆 `PressureRates` 中各制动档位的压力比例选择实际档位；
  在 `[operation]` 中设置 `extendedbrakenotches` 后，会只使用非常制动档之后追加的
  扩展制动档位进行精细控制；未设置或车辆未定义时使用常规常用制动档位。
  详见 [ATO 扩展制动档位](#ato-扩展制动档位)。
- ATO 牵引档位读取车辆功率性能表各档牵引力曲线选择档位；设置 `extendedpowernotches`
  和 `powernotchtranslation` 后，可使用比手动 `PowerNotchCount` 更多的扩展牵引档位。
  详见 [ATO 扩展牵引档位](#ato-扩展牵引档位)。
- **CM**：受控人工驾驶。
- **RM**：限制人工驾驶。
- **RMR**：限制人工后退，换向手柄置于后退位时进入。
- **RMF**：向前限制人工驾驶；RMF 下不显示 M4 停车图标。
- RMR 在 DMI 上按 RM + IXL 显示，不会出现 RM + CBTC 的不存在组合。
- RMR 后退超过 `reversestepdistance` 后触发并锁存紧急制动；手柄回到非后退位也不能清除，
  目前暂时只有驾驶室退激活（钥匙关闭）时才复位该锁存。
- RMR 后退速度超过 `[operation] rmrspeed` 时立即触发紧急制动，并显示“紧急制动: 超速”消息。
- RM（含 RMR）模式下 M10 定位图标始终显示已定位/未定位帧，不受 CM/AM 是否可用影响。
- BM/CBTC 下，已定位且完成识别后不再显示定位图标；即使移动授权暂时失效（例如通信 BM
通过信号机主应答器后的边界）也不重新显示定位图标。该规则不适用于 RM/IXL。
- CBTC 移动授权要求列车仍位于 CBTC 区域且已完成识别；在 RM 模式下退出 CBTC 区域时
  不使用 CBTC 移动授权，定位/识别状态重置不会额外施加紧急制动。

### 运营等级

- **IXL**：联锁级，不具备完整 CBTC 授权，按 RM 方式监控。
- **BM**：点式后备模式。
- **CBTC**：连续式移动闭塞模式。

### ATB（自动折返）

- ATB 仅在 **CBTC** 等级有效。
- 列车位于支持 ATB 的车站（`autoTurnback`）站台区域、车头未越过该站出站信号机，
  当前站进路已开放、未处于扣车，且速度不超过车载
  `UrbalisConfig.ini` 的 `[safety] atbvalidspeed`（默认 25 km/h）时，
  DMI M3 图标绿色闪烁；此时 ATB 视为有效。
- 车门或站台门开关不会改变 M3 图标的 ATB 有效闪烁状态。
- 驾驶室退激活且车门/站台门全部关闭后，如果 ATB 有效，ATB 按钮灯点亮（车辆激活或车门未关闭时该灯不亮）。
- ATB 不能在车门/站台门关闭前建立；关门并退激活后按压 ATB 按钮才会进入 ATB。
- 按下 ATB 按钮进入 ATB：DMI 点亮，驾驶模式进入 AM，M3 图标黄色常亮，ATB 按钮保持点亮。
- ATB 激活期间不显示 M7 车门模式图标。
- ATB 激活期间会旁路掉外部/手动来源的紧急制动；这些被旁路的 EB（包括最终
  `AtsHandles` 中其他插件的 EB）不显示 M8 EB 小红手。ATB 自身的换端初始化 EB 与
  到达虚拟站台后的 EB 仍按上述 ATB 既有规则显示。
- ATB 激活后等待约 0.5 秒才开始换端初始化，不会瞬间显示初始化动作。
- ATB 换端初始化开始后的 2 秒内短暂显示红框、红针、红手，同时 EB 干预速度为 0。
- 换端初始化的 2 秒内，DMI 暂时隐藏停车窗、发车表示、离站倒计时、发车时间和司机号输入
  按钮/内容，并短暂显示“无 ATC 授权开门”；初始化结束后恢复。
- 换端初始化开始时即回撤移动授权到前方信号机（站内为出站信号机）；初始化 EB 结束（约 2 秒）后，
  该信号机点亮约 2 秒（信号机动作保持不变），点亮结束后信号恢复、移动授权恢复。信号与移动授权
  按 CBTC 车地通信周期刷新，因此实际点亮时间约为 2 秒。
- ATB 激活瞬态（从换端初始化开始到信号点亮/移动授权回撤窗口结束，约 4 秒）完成前，
  即使计划发车时间已到也不显示 M6“允许发车”，瞬态完成后才允许显示。
- ATB 到达虚拟站台后的 EB 只显示红手，不显示红针和红方块；初始化 EB 与到达 EB 均不触发 EB 音效，
  ATB 建立不受影响。
- ATB 激活期间司机手柄输入被屏蔽，手柄在 N + 紧急制动位置也可按下 ATO 启动按钮行车。
- 按下 ATO 启动按钮后，列车向下一个 `virtual=true` 的虚拟车站运行；到达虚拟车站停稳后，
DMI 恢复到橙色版本文字随机移动的屏保状态，同时施加紧急制动；驾驶员激活车辆并离开
紧急制动位后才解除该紧急制动原因。
- ATB 激活期间，如果已满足 ATO 发车条件，ATO 启动按钮闪烁；按下 ATO 按钮接管后
  按钮常亮，ATB 尚未允许接通时保持未退出 AM 的常亮状态。
- 停稳后激活车辆即可退出 ATB；退出后换向手柄仍在零位时进入 OFF 模式（DMI 不熄屏），离开零位后进入 CM。
- ATB 激活/退出本身不产生 ATC 初始化信息，也不会重新执行 ATC 初始化测试；只有此前已完成
  ATC 初始化时，退出 ATB 后才会提示一次“CM/AM 模式可用”。
- 没有下一站时 ATO 不可用，不会进入 ATO 控制。
- 虚拟车站只作为 ATB 停车点，不提供任何车门使能，也不输出任何 PSD 状态。

### ATB 换端瞬态

- 只有 ATB 激活会触发上述回撤与信号机点亮；普通车辆激活不再回撤移动授权或点亮信号机。
- 该瞬态不影响 ATB 建立，ATB 到达虚拟站台完成后施加紧急制动，不再额外回撤移动授权。

### BM 与 CBTC

- 定位且完成识别后，如果设备具备完整通信能力且无线可用，可从 IXL 原地升级为 **通信 BM**，不需要等待下一组主/填充应答器。
- 列车完成头部识别、无线可用、且移动授权许可时，可从 BM / IXL 升级到 **CBTC**。
- 升级到 CBTC 要求 CBTC 移动授权有效、移动授权终点在当前位置前方，且未被近处信号机升级保护阻止；
  升级条件不再额外要求当前进路开放或非通过站扣车状态，进路/扣车由 CBTC 移动授权本身约束。
- 头部识别完成条件：列车已定位、无线可用、**下一闭塞空闲**，且车头距下一闭塞起始点小于
  `UrbalisWayside.json` 的 `minTrainLength`；小于最小车长且位于 CBTC 区域外的计轴区段
  不能用于头部识别；CBTC 升级点约为下一闭塞起始点前该最小车长。
- 通信 BM 使用前方下一架信号机主应答器的 `SendData` 延伸到下一架信号机的授权，不需要人工去信号机前刷应答器。
- BM 的推荐速度按停车点计算，目标速度和紧急制动干预速度按防护点计算；
  停车点与防护点分开时，目标速度不会随越过停车点而消失。
- 如果前方信号机实际显示禁止（包括扣车站强制红灯），BM 不会把移动授权越过该信号机。
- CBTC 追车进入已被前车占用的闭塞后降级通信 BM：当前闭塞仍被占用时不授予向前的
  移动授权，按无授权显示处理（EB 干预速度 3 km/h、推荐速度 0，不显示无授权开门图标），
  不按超速处理，也不提示“越过信号机”；只有 BM 读到关闭信号机的主应答器才按越过信号机处理。
- 越过信号机后按 RM 只确认越界并清除紧急制动；仍需通过前方信号机并重新完成头部识别
  才允许升级 CBTC，不会因为按 RM 降级而立即自动升级回 CBTC。
- 进入 BM 时若尚未取得有效移动授权，不按超速或越过信号机处理：EB 干预速度显示
  3 km/h、推荐速度 0，但不显示“无 ATC 授权开门”图标。
- CBTC 与 BM 在尚未取得有效移动授权时的初始显示形态一致（EB 干预速度 3 km/h、
  推荐速度 0）；既有开门显示逻辑保持不变。
- 未定位或未识别时，即使处于扣车状态，也不把上述初始无授权 EB 干预速度归零；
  扣车显示与 EB 3 km/h、推荐 0 的初始无授权显示并存。
- CBTC 移动授权按前车车尾防护和移动闭塞计算，不会被固定闭塞信号机原始红灯截断；
  通信 BM 的主/填充应答器授权只在 BM 下使用，不参与 CBTC 移动授权。
- 选择非强制 BM 时进入通信 BM 并保留当前识别结果；满足头部识别、无线可用和 CBTC
  移动授权等正常条件即可升级回 CBTC，不再额外要求先通过前方信号机。
- 通信 BM 丢失无线时保留最近一次 BM 授权并转入点式 BM，不因通信丢失立即触发紧急制动。
- 如果 CBTC 移动授权恰好停在前方近处信号机前，会先保持 IXL，直到授权越过该信号机后再升级。
- 强制 BM 会阻止自动升级到 CBTC；在 RM-IXL 下选择的强制/非强制 BM 会保留，满足定位、识别和通信条件后再自动升级。
- BM（含通信 BM）和 IXL 下不显示轨旁站台计划信息：扣车、允许发车、请求关门、DEP 倒计时、发车时间、下一站和终点站；下一站保持 `---`，终点站/目的地保持 `--`，发车时间空白。车次号和目的地仅在已定位、已识别且通信有效时显示。轨旁信息按通信周期刷新。

### 计轴区段与信号机

- BVE 的 `Section` 按计轴区段使用，区段起始端不一定有信号机。插件不读取信号机结构模型判断有无信号机，
  而是以该区段 `Section.Begin` 中是否包含红灯索引 `0` 判断信号机：信号机之间跨越多个区段时，
  可在信号机所在区段设置多个 `0`，表示两信号机之间尚未完全出清。
- 没有信号机的计轴区段不参与固定闭塞红灯、进路开放和 BM 信号机限制判断，但仍参与列车识别和闭塞占用判断。
- 信号机红灯范围覆盖前行列车整个车长（车尾到车头）经过的所有闭塞。
- `LitSpecial` 方案下，CBTC 信号机特殊灯位控制范围不超过前方最近列车的车尾。

### 定位与 CBTC 区域

- 未定位时显示 IXL/RM。
- 需要连续通过两个应答器完成定位。
- 如果线路配置了不连续的 CBTC 区域，列车车尾完全出清上一个区域后会失去定位；进入下一个区域必须重新累计应答器定位。
- 重新定位后仍需要重新完成头部识别，才会升级到 CBTC。

---

## 5. 车站与 TDT

### 车站显示

DMI 上方显示：

- 下一站
- 终点站
- 发车时间

进入车站停车点范围、停稳并完成开门后，根据状态显示：

- 停准后的停车窗；
- 开门方向和车门使能；
- 请求关门提示；
- 扣车 X 图标；
- `DEP` 和离站倒计时。

### 扣车

车站可以设置 `routeOpenTime`。只要当前车站的进路尚未开放，就会按扣车站处理；扣车站的信号机会在点亮状态下强制显示红灯。
扣车时紧急制动干预速度保留，直到车辆严格零速后才归零。

CBTC 常点灯（`Lit`）模式下，站台门开启时对应出站信号机也强制显示红灯，
效果与 BM 模式下站台门占用闭塞相同；站台门关闭后恢复按 CBTC 移动授权显示。
车门或站台门开启、以及扣车时，CBTC 移动授权回撤到当前站出站信号机前；
该回撤适用于所有 CBTC 信号点灯方案，不限于 `Lit`；
初始未定位/未识别状态本身不触发出站信号机前回撤。

### 跳站

- 跳站只在 **CBTC** 等级生效。
- BM（无论是否有通信）和 IXL 下都会按正常停车站处理，BM 仍会自动停车。
- 跳站时必须同时配置：
  - `UrbalisWayside.json` 中该站的 `"pass": true`；
  - BVE 的 `Stations.csv` 中该站到达时间填 `p`。
- 跳停车站不显示停车窗、不扣车、不强制扣车信号红灯、不启动 TDT。
- 在 BM/IXL 下 ATO 不知道本站要跳停，仍会按正常停车站停车；
  这只是停车，不表示本站进入扣车状态，也不强制扣车信号红灯。
- 跳站图标在距跳停车站停车点多少米内开始显示，由 JSON 的 `passDisplayDistance` 设置；
  列车车尾完全出清站台后消失。
- “下一站”显示下一停靠站；CBTC 下会跳过跳停车站，避免显示已通过或跳停的站名。

### TDT（站台倒计时器）

- TDT 以 MAP 中的结构模型 `TDT` 放置在站台上；线路只需要一种 TDT 结构模型。
- 非 CBTC 模式以及虚拟站台：列车车头、车尾完整压入站台所在闭塞分区后点亮。
- CBTC 模式实体站台：等待车门打开后点亮；点亮后保持到列车越过出站信号机。
- CBTC 下虚拟站台的 DMI 下一站和发车时间与 TDT 同步：TDT 点亮前保持占位符，
  TDT 点亮时切换为正常显示；停车点位于闭塞边界时按站台所在的上一闭塞判断完整压入。
- 扣车期间显示红色 `H`。解除后按当前时间重新计算。
- 发车前显示绿色倒计时，固定 3 位、空位补 0，例如 `060`。
- 到点后首秒显示绿色 `000`，满一秒起显示红色正计时，最大为 `999`。
- 列车越过出站信号机后熄灭；测试线路中各站出站信号机统一布置在 TDT 后 25m。
- TDT 的正计时行为与 DMI 离站倒计时不同：DMI 在超过发车时间后保持为 `0`，不会正计时。

### 发车与起步

- 到站、开门、关门后车辆开始移动时，门使能、发车指示、DEP 和顶部发车时间会同时消失。
- 起步后停车窗会立即变为红车。
- 车辆尾部完全离开站台后，停车窗消失。

---

## 6. 线路作者配置

主要配置文件：

- `UrbalisConfig.ini`：车辆插件配置，如 DMI 位置、车长、字体、速度和车门模式按键等。
- `UrbalisMapConfig.ini`：MAP 插件基础配置，如通信周期、前车识别长度、防护距离等。
- `UrbalisWayside.json`：线路轨旁设定，包含车辆初值、限速、防护点、CBTC 区域、信号点灯方案和车站设定。

所有 INI 键的默认值、单位、取值范围和说明见 [CONFIG_REFERENCE.md](CONFIG_REFERENCE.md)。
可直接复制的完整注释模板：

- [Samples/UrbalisConfig.sample.ini](Samples/UrbalisConfig.sample.ini)
- [Samples/UrbalisMapConfig.sample.ini](Samples/UrbalisMapConfig.sample.ini)
- [Samples/Urbalis888VehicleExample.sample.ini](Samples/Urbalis888VehicleExample.sample.ini)

`UrbalisWayside.json` 完整字段说明见 [UrbalisWayside.README.md](Urbalis888Map/UrbalisWayside.README.md)。
应答器布置标准见 [BEACON_STANDARD.md](BEACON_STANDARD.md)。

### 应答器布置要点

- 无源 FB：
  - 校准每轮 2 个，图例间距约 21m；
  - 定位约每 500m 一个，保证丢失一个后 1000m 内仍能遇到两个；
  - 信号接近前/后天线各 1 个，间距按车长/天线位置调整（67m 车长示例约 30m）；
  - 折返区按信号接近规则布置；
  - 车站精确停车点前约 30m 和约 3m 布置，双向通过站需覆盖两个方向；
- 有源应答器：
  - 每个信号机必须设置主应答器（96801），并布置在信号机前 1m；
  - 填充应答器（96802）可选，按列车制动性能布置；
  - 填充应答器可以放在前前个信号机；中间闭塞未开放时，不得用其 MA 覆盖已有 MA。

完整图文见 [BEACON_STANDARD.md](BEACON_STANDARD.md)。

### 车长

车辆长度由车辆插件配置决定，不再读取 BVE 车辆参数：

```ini
[safety]
trainlength = 120
```

请按实际车辆编组长度修改。`trainlength <= 0` 时按 160m 兜底。

### 速度表与目标速度提示

- `dialspeedmax` 可选五种表盘量程：`100`、`120`、`140`、`160`、`180`；
  填其他数值时会归一到最接近的可选量程。
- `targetspeedshowdistance` 是目标速度/距离条的最大显示距离（默认 1000m）。
目标速度/距离条仅在 CM 模式显示（AM 不显示）；目标距离超过该值时不显示，当前车速低于目标速度时也不显示。
目标速度数字为白色、非加粗字体。
开门、站台门打开、扣车，以及未定位/未识别、无线故障、越过失控信号机等强制设置 EB 干预速度
的场景下，不显示目标速度和目标距离条。
- 目标提示音只在目标速度有效显示且速度发生变化时播放；目标速度消失/目标不显示时
  不播放提示音；目标消失后重新出现时会再次播放（即使目标速度相同）。

### 车站时间

每个车站可以配置：

- `routeOpenTime`：进路开放时间，也是扣车结束时间；
- `departureTime`：计划发车时间；
- `closeRequestTime`：请求关门时间；未配置时按 `departureTime` 兜底，两者都未配置时不显示请求关门。

时间格式支持 `HH:mm:ss`。MAP 插件会对 JSON 中的时间进行合法性检查并记录日志，非法时会自动兜底，不会读取 BVE 原始 `Stations.csv` 作为回退。

### ATO 扩展制动档位

ATO 在制动时按 BVE 车辆 `PressureRates` 中各档位的压力比例选择实际制动档位。
如果车辆在非常制动档之后追加了只能由 ATS 指令使用的扩展档位，可在插件中显式启用，
以获得比手动常用制动更细的制动力分辨率。

需要填写的参数：

1. 车辆 `Parameters.txt`（`[Ecb]` 或 `[Smee]` 段，按车辆制动方式）：
   - `BrakeNotchCount`：手动常用制动档位数，例如 tm10000 为 `7`；
   - `PressureRates`：至少包含 `BrakeNotchCount + 2` 个值，依次为
     `0`（缓解）、`BrakeNotchCount` 个常用制动档位、1 个非常制动档位；
     再在非常制动档**之后追加 N 个扩展档位**的压力比例（追加部分应单调递增，
     第一项可以小于前面的值）。
2. 插件 `UrbalisConfig.ini` 的 `[operation]`：
   - `extendedbrakenotches = N`：扩展档位数量，必须与车辆 `PressureRates` 中
     非常制动档之后追加的数值个数一致；`0` 表示不使用扩展档位（默认）；
   - `brakepressurerates = ...`（可选）：与车辆 `Parameters.txt` 中 `PressureRates`
     完全一致的逗号分隔值。优先使用 BVE 车辆实际读取的 `PressureRates`；仅在无法读取
     车辆参数时才使用此回退值，留空即可；
   - `maxservicedeceleration`：最大常用制动减速度，单位为 km/h/s（负值），
     应与车辆常用最大制动能力/调参基准一致。例如 tm10000 自带 bve-autopilot 配置使用
     `maxdeceleration = 3.5`（Wup / Line16 配置）或 `3.3`（AutoPilot 配置），
     对应填 `-3.5` 或 `-3.3`，不要沿用默认的 `-4`。

`extendedbrakenotches` 是唯一决定是否启用扩展档位的开关：设为 `0` 时，即使车辆
`PressureRates` 在非常制动档后还有多余条目也不会使用；设为 `N` 时只使用紧接在
非常制动档后的前 `N` 个扩展条目；非常制动档本身不会被 ATO 使用。
若配置的 `N` 大于车辆实际提供的扩展条目数，则按实际数量截断；一条都没有时回退到
常规常用制动档位。
配置只在插件启动时读取一次，修改后需重新启动 BVE/场景。开启 `[general] logfile = true`
后，首次 ATO 制动时会记录常规档位数、PressureRates 项数、配置扩展数和实际扩展数，
便于确认是否按预期启用。

tm10000 示例（车辆 `Parameters.txt` 已包含 31 个扩展值，无需改动车辆）：

```ini
[operation]
extendedbrakenotches = 31
brakepressurerates =
maxservicedeceleration = -3.5
```

与 bve-autopilot 配置的对应关系（仅供迁移参数；本插件不包含其代码或依赖）：

| bve-autopilot `[braking]` | 本项目 `[operation]` | 说明 |
| --- | --- | --- |
| `extendednotches` | `extendedbrakenotches` | 扩展档位数量，需与车辆追加数值个数一致 |
| `pressurerates` | `brakepressurerates` | 本插件优先读取车辆 `PressureRates`，此键仅作读取失败时的回退；填写时必须与车辆完全一致 |
| `maxdeceleration` | `maxservicedeceleration` | 本插件使用负值，单位 km/h/s |
| `effectlag`、`standbybrakerate`、`releasedelay` | 无 | bve-autopilot 内部算法参数，本插件无需填写 |

### ATO 扩展牵引档位

BVE 没有类似制动 `PressureRates` 的牵引压力比例接口。ATO 要使用比手动
`PowerNotchCount` 更多的牵引档位，必须由车辆性能表提供更多牵引特性曲线：

1. 车辆 `Notch\Notch.txt` 指向的功率性能表：
   - 参数表（`P-Prmtr`）定义 N 条牵引曲线的列，`RequiredNotch_Up` 通常为
     `2..N+1`、`RequiredNotch_Down` 为 `0..N-1`；
   - `Force` / `MaxForce` / `Current` / `MaxCurrent` / `NoLoadCurrent` 表也要有对应的 N 列。
2. 插件 `UrbalisConfig.ini` 的 `[operation]`：
   - `extendedpowernotches = N`：扩展后的 ATO 牵引档位**总数**（含手动档位对应的曲线），
     例如 E217 / tm10000 均为 `31`；`0` 表示保持原逻辑，只使用手动 `PowerNotchCount` 个档位；
   - `powernotchtranslation = a, b, c, ...`：可选，手动 P1..PM 分别映射到的 ATS 输出档位序号；
     严格递增，长度应覆盖手动档位数。是否填写取决于车辆曲线的排布，见下面的布局说明。

#### 兼容布局（推荐；双系统/多插件共用车辆应采用）

- 第 `1..M` 条（`M = PowerNotchCount`）牵引曲线保持原手动 P1..PM 不变；
- 第 `M+1..N` 条放置 ATO 专用细档位曲线，形成与手动曲线完全隔离的 ATO 曲线组；
- `RequiredNotch_Up = 2..N+1`、`RequiredNotch_Down = 0..N-1`；
- `powernotchtranslation` **留空**：手动 P1..PM 直接输出 1..M，与 BVE 原始行为一致；
- ATO 只在 `M+1..N` 的 ATO 曲线中选择档位，不会使用 `1..M` 的手动曲线。

E217 扩展测试车辆采用此布局：第 1..5 条曲线就是原手动 P1..P5，第 6..31 条是
26 条独立的 ATO 曲线（由原最大牵引曲线按 1/26..1 等比例缩放，覆盖 0..最大牵引力，
低速也能提供足够小的牵引力档位）。
手动手柄只能选 1..5，Urbalis ATO 只能选 6..31，**两者手柄与曲线完全不重叠**。
这样即使 Urbalis 输出被切除、改由 LCF100 或其他车辆侧插件接管，
手动 P1..P5 仍直接选中原牵引曲线，**不依赖 Urbalis 的档位映射**。
E217r 原车文件保持不变；扩展测试使用独立车辆
`Vehicle_UrbalisExtendedTest.txt` / `Vehicle_UrbalisExtendedExample.txt` 和场景
`UrbalisTest_Extended.txt` / `UrbalisTest_Extended_ExampleVehicle.txt`，不影响
`LCF100Test.txt` 等原场景。

注意：LCF100-DT 等车辆侧插件会直接根据司机手柄和自身 ATP 防护改写 `AtsHandles`，
不会调用 Urbalis 的手动档位映射。所以双系统共用车辆必须采用上述兼容布局；Urbalis
扩展 ATO 生效时输出的扩展手柄（牵引 P6..P31、制动 B10..B40）只有 Urbalis 自己使用。
另外，未来 LCF100 与 Urbalis 同时运行时，仍需系统选择层保证同一时刻只有一个系统
拥有最终 `AtsHandles` 输出权，避免两个插件互相覆盖；手动档位曲线兼容本身不能替代
系统切换授权逻辑。

扩展测试车辆同时把 `Stepdelay_Down` 设为 `0`、`RequiredNotch_Down` 设为 `0..N-1`，
以满足 ATO 直接选档且避免逐段降档延迟；手动降档会立即响应，过渡手感与原 E217
`0,0,0,3,4` / `0.5s` 的原始降档参数略有不同，但手动曲线数值与牵引力完全保持原样。

```ini
[operation]
extendedpowernotches = 31
powernotchtranslation =
```

#### 重排布局（手动档位不是前 M 条曲线）

tm10000 手动 4 档，但 31 条曲线是连续细分的，手动 P1..P4 默认只命中前 4 条很弱的曲线。
这类车辆必须配置 `powernotchtranslation`（tm10000 为 `1, 10, 22, 31`）把手动档位
映射到对应细档。注意：这种映射由 Urbalis ATS 输出实现；如果 Urbalis 输出会被切除而由
LCF100 或纯手动接管，不要采用这种布局，除非另有始终运行的共享映射层。

```ini
[operation]
extendedpowernotches = 31
powernotchtranslation = 1, 10, 22, 31
```

#### 选档与保底

插件读取 BVE 的 `Vehicle.Instruments.Electricity.Performance.Power` 档位数以及当前速度下
各档的 `Force` 曲线，按目标牵引比例选择牵引力最接近的档位。只有确认车辆实际提供了
比手动档位更多的牵引曲线时才启用扩展牵引；读取不到性能曲线或曲线不足时，保持原手动
档位线性映射逻辑，不会输出车辆不存在的扩展档位。曲线数足够但取力失败时，回退到按
手动档位数线性取整并记录日志（不会在非单调布局下按扩展序号线性取整）。
`powernotchtranslation` 留空时，ATO 仅评估 `M+1..N` 的独立 ATO 曲线；配置了映射的
重排布局则评估全部 `1..N` 曲线。ATO 输出可能大于 `vehicleSpec.PowerNotches` 的
`PowerNotch`，BVE 会使用对应扩展曲线；手动输入是否映射由 `powernotchtranslation` 决定，
ATO 输出不再二次映射。

与 bve-autopilot 配置的对应关系（仅供迁移参数；本插件不包含其代码或依赖）：

| bve-autopilot | 本项目 `[operation]` | 说明 |
| --- | --- | --- |
| `[power] translation` | `powernotchtranslation` | 手动档位 → 扩展档位映射；兼容布局留空 |
| `[acceleration]` 的档位数 | `extendedpowernotches` | 本插件不要求手填逐档加速度表，而是读取车辆牵引力曲线的相对大小选档 |
| `[power] offdelay` | 无 | 本插件不使用该参数 |

配置只在插件启动时读取一次，修改后需重启 BVE/场景。首次 ATO 牵引时会记录
`ATO牵引档位: 手动=..., 车辆牵引曲线=..., 配置扩展=..., 实际使用=..., 模式=..., 手动映射=[...]`；
若车辆曲线不可用会记录回退提示。

### 不连续 CBTC 区域

可以在 JSON 中使用：

```json
"territories": [
  { "start": 0, "end": 3000 },
  { "start": 5000, "end": 9000 }
]
```

相邻或重叠的区段会合并。车尾出清一个区域后会失去定位，进入下一个区域需要重新用两个应答器定位。

### TDT 结构

线路的 `Structures.csv` 中加入 TDT 结构模型，例如：

```text
TDT,Structures\TDT.x
```

[TDT 模型与安装说明](Samples/Signals/README.md)提供配套的 `TDT.x` 和 `TDT.png`。所有站台实例共享同一张动态贴图。MAP 插件负责更新 TDT 内容。

---

### `UrbalisConfig.ini` 配置模板

完整、逐项带注释的模板见 [Samples/UrbalisConfig.sample.ini](Samples/UrbalisConfig.sample.ini)；
每个键的默认值、单位、取值范围和用途见 [CONFIG_REFERENCE.md](CONFIG_REFERENCE.md) 的
“1. UrbalisConfig.ini”。当前 E217 扩展档位测试的现场配置位于测试场景的
`Plugins\Urbalis888\UrbalisConfig.ini`。

需要按车辆修改的常用项：

- `hmiquad`：DMI 在驾驶台面板上的四边形；不填且 `externalwindow = false` 时 DMI 不显示；
- `trainlength`：列车长度 [m]，不再读取 BVE 车辆参数；
- `[panel]`：RM / ATO / CBTC / ATB / 门模式面板输出索引；
- `[keys]`：ATO / RM / BM / 车门模式 / ATB 的 BVE ATS 按键；
- `acceleration` / `maxservicedeceleration` 等速度与加减速参数按车辆性能调整。

扩展档位说明：

- 制动：`extendedbrakenotches`、`brakepressurerates`，见 [ATO 扩展制动档位](#ato-扩展制动档位)；
- 牵引：`extendedpowernotches`、`powernotchtranslation`，见 [ATO 扩展牵引档位](#ato-扩展牵引档位)；
- 主插件配置不包含 `passDisplayDistance`（在 `UrbalisWayside.json` 中）和
  `panel.key` / `panel.bypass`（在车辆侧示例插件配置中）。

显示相关注意：

- `externalwindow = true` 时启用独立外置 DMI 窗口，可用鼠标点击/悬停操作 DMI 按钮；
  未配置 `hmiquad` 时仍会以离屏方式渲染外置窗口；`externalwindowtopmost` 控制是否置顶；
  右键点击外置窗口 DMI 区域可打开菜单，勾选“隐藏标题”可隐藏标题栏，再次右键取消；
- DMI 逻辑分辨率固定为 1024×768，不需要配置宽高；
- `caboffwakeseconds` 是屏保（驾驶室未激活）时点按 DMI 后显示正常页面的秒数；
- `softwareversion` 是屏保时“软件版本 XXX”中的三位数字版本号；
- `softwareversionmoveinterval` 是版本文字随机移动间隔（秒，0 表示不移动）；
- `atcinitseconds` 是 ATC 初始化测试最短等待秒数；
- `doorcloserequestdelay` 是车门打开后到允许请求关门/显示请求关门图标的最短等待秒数，
  小于 5 时按 5 秒执行；
- `autodooropendelay` 是零速停准后到请求自动开门的等待毫秒数；
- 站名直接来自 `UrbalisWayside.json` 的 `stations[].name`，不在车辆 INI 中覆盖；
  提示文本使用内置文本，暂不开放修改。
### `UrbalisMapConfig.ini` 配置说明

完整带注释模板见 [Samples/UrbalisMapConfig.sample.ini](Samples/UrbalisMapConfig.sample.ini)，
字段表见 [CONFIG_REFERENCE.md](CONFIG_REFERENCE.md) 的“2. UrbalisMapConfig.ini”。

- `[pretrain]`：前车名称、轨道键和防护长度；`name` 留空或找不到时考虑所有前方他列车；
- `[safety]`：防护点安全余量 `distance`、位置容差 `positiontolerance`、
  轨旁选定下一站距离 `stationenddistance`；
- `[communication] cycle`：CC/ZC 通信周期 [ms]，最小 16；
- `[wayside] file`：轨旁 JSON 文件名，必须和 MAP 插件 DLL 放在同一目录；
- `[protectionpoint]`（可选）：附加固定防护点绝对里程 [m]，与 JSON 中的
  `protectionPoints` 一起生效。
### `UrbalisWayside.json` 示例

下面是一份完整模板。实际线路可按需要只保留部分限速、防护点和车站，但字段名称必须一致。

```json
{
  "date": "2026-12-16",
  "vehicle": {
    "deviceCapability": 2,
    "destination": 1,
    "trainNumber": 1001
  },
  "territory": {
    "start": -100000000,
    "end": 100000000
  },
  "stationMotionEndpoint": 5,
  "signalCancelIndex": 255,
  "signalLightingScheme": "Dark",
"signalSpecialIndex": 3,
"signalApproachDistance": 1000,
"atbValidDistance": 40,
"minTrainLength": 160,
  "radioZones": [
    { "start": 0, "end": 3000 },
    { "start": 3200, "end": 8000 }
  ],
  "alwaysLitZones": [
    { "start": 0, "end": 100 }
  ],
  "permanentSpeedLimits": [
    { "location": 0, "limit": 80 }
  ],
  "temporarySpeedLimits": [
    {
      "location": 3000,
      "limit": 40,
      "startTime": "10:15:00",
      "endTime": "10:30:00"
    }
  ],
  "protectionPoints": [
    {
      "location": 7400,
      "openTime": "10:09:00"
    }
  ],
  "stations": [
    {
      "id": 1,
      "name": "一橋",
      "location": 0,
      "stopPosition": 0,
      "pass": false,
      "nextStationId": 2,
      "doorSide": 1,
      "routeOpenTime": "09:54:00",
      "departureTime": "09:55:00",
      "closeRequestTime": "09:54:50",
      "platformLength": 140,
      "autoTurnback": false,
      "hasPlatformDoors": true,
      "psdOpenDelay": 2000,
      "psdCloseDelay": 2000,
      "psdRandomRange": 500
    },
    {
      "id": 2,
      "name": "二川",
      "location": 1500,
      "stopPosition": 1500,
      "pass": true,
      "nextStationId": 3,
      "doorSide": 1,
      "routeOpenTime": "09:57:00",
      "departureTime": "09:57:30",
      "closeRequestTime": "09:57:20",
      "platformLength": 140,
      "autoTurnback": false,
      "hasPlatformDoors": true,
      "psdOpenDelay": 2000,
      "psdCloseDelay": 2000,
      "psdRandomRange": 500
    }
  ]
}
```

主要字段说明：

- `vehicle`：本线初始 OBCU 设定：
  - `deviceCapability`：0 无设备，1 仅点式 BM，2 完整 CBTC/通信能力；
- `initialLevel`：可选，0 IXL / 1 BM / 2 CBTC；省略时默认 2（CM-CBTC），只在场景开始时应用一次。默认 CM-CBTC 不代表已完成定位、头部识别或通信识别；
  - `destination` / `trainNumber`：目的地和车次号。
- `territory`：单个 CBTC 区域 `{ start, end }`；如果要配置不连续区域，可改用：

  ```json
  "territories": [
    { "start": 0, "end": 3000 },
    { "start": 5000, "end": 9000 }
  ]
  ```

  `territories` 配置后会覆盖 `territory`，相邻或重叠的区段会合并。
- `stationMotionEndpoint`：扣车时移动授权终点在停车点后的附加距离，单位米；
- `signalCancelIndex`：CBTC 灭灯使用的信号索引；
- `signalLightingScheme`：`Dark`、`LitApproachDark`、`Lit` 或 `LitSpecial`；
- `signalSpecialIndex`、`signalApproachDistance`：特殊灯位索引和信号接近点灯距离；
- `minTrainLength`：轨旁最小列车长度，单位为米，仅从 JSON 设置；头部识别完成和
  CBTC 升级点使用该值，头部识别还要求下一闭塞空闲；小于该长度且位于 CBTC 区域外的
  计轴区段不能用于头部识别；未配置或非法时记录日志并兜底为 160m；
- `radioZones` / `alwaysLitZones`：无线覆盖和常点灯区段，数组为空表示全线/无区段；可配置多个不连续的区间；
- `permanentSpeedLimits` / `temporarySpeedLimits`：永久和临时限速；
- `protectionPoints`：带开放时间的防护点；
- `stations`：每站一项，支持完整字段：
  - `id`、`name`、`location`、`stopPosition`；
  - `pass`：跳停标记，仅在 CBTC 等级生效；
  - `nextStationId`、`doorSide`；
  - `routeOpenTime`：进路开放时间，存在该值的车站按扣车站处理；
  - `departureTime`：计划发车时间；
  - `closeRequestTime`：请求关门时间；未配置时按 `departureTime` 兜底，都未配置时不显示。

- `platformLength`：站台长度；
- `autoTurnback`：是否支持 ATB/自动折返；
- `atbValidDistance`：出站信号机前多少米开始显示 ATB 有效状态；默认 40m，设为 0 时沿用平台占用范围；
- `passDisplayDistance`：跳停图标显示范围（距停车点多少米）；未配置时使用顶层值，默认 300m；
- `hasPlatformDoors`：是否设置站台门；
  - `psdOpenDelay` / `psdCloseDelay`：检测到车门打开/开始关闭后，站台门开始动作前的延迟 [ms]；
  - `psdOpenDuration` / `psdCloseDuration`：站台门从开始动作到完全打开/完全关闭的时长 [ms]，
    未配置时为 0；
  - `psdRandomRange`：`psdOpenDelay` / `psdCloseDelay` 开始动作延迟的随机波动范围 [±ms]。
  - `virtual`：站台类型；`false` 为实体站台，`true` 为虚拟站台。虚拟站台不提供车门使能和
    PSD 状态，仅作为 ATB 目标车站。
    使用 ATB 时，把出发站的 `nextStationId` 指向下一座虚拟车站；虚拟车站通常设 `nextStationId: 0`。

JSON 中所有时间使用 `HH:mm:ss`；留空字符串表示未配置。MAP 插件只校验 JSON 输入，
不会回退读取 BVE 原始 `Stations.csv`。跳站车站还需要在 BVE 的 `Stations.csv` 中把到达时间写为 `p`。
车站时刻支持跨 0 点配置（例如 `routeOpenTime=23:58:00`、`departureTime=00:05:00`），
车辆按周期性时刻比较；DMI 日期来自 JSON 的 `date` 字段（不读取本地系统时间），
并会随 BVE 时刻跨 0 点递增；未配置或非法时显示 `--/--/----`。
未配置 `closeRequestTime` 时按 `departureTime` 兜底；允许发车指示在计划发车时间到达后显示，
未配置 `departureTime` 时不显示。

更完整的字段说明见 [UrbalisWayside.README.md](Urbalis888Map/UrbalisWayside.README.md)。

---

## 7. 日志与排查

### MAP 日志

路径：

```text
Urbalis888Map 插件目录/urbalis888-map.log
```

MAP 日志每次启动 BVE 后重新创建，每个场景有清晰标题。常用的行包括：

```text
Station: 车辆位置 ... -> 车站 ...
Identification: head=..., done=..., routeOpen=..., location=..., MA=...
OBCU: level=..., localised=..., radio=..., identified=..., MA=...
BmMain: signal=..., beacon=..., sendData=..., stop=..., protect=...
BmSignal: nextSignal=..., displayedStop=true, ...
BmBlock: currentBlock=... occupied by preceding train, ...
```

其中：

- `BmMain` 表示通信 BM 使用前方信号机主应答器的 `SendData` 延伸授权；
- `BmSignal` 表示前方信号机实际显示禁止，BM 不会越过该信号机；
- `BmBlock` 表示当前固定闭塞仍被前车占用，通信 BM 不授予向前授权，按普通失去授权/超速处理；
- `OBCU` 行只在等级、定位、识别、移动授权或信号保护状态变化时输出。

### 车辆插件日志

在 `UrbalisConfig.ini` 中启用：

```ini
[general]
logfile = true
```

日志路径：

```text
Urbalis888 插件目录/urbalis888-plugin.log
```

车辆日志每个场景都有分隔标题。日常点击和音效开始不再输出，只有加载、DMI 初始化、场景错误等关键记录会保留。

与 ATO 扩展档位和牵引/制动控制相关的关键日志：

```text
ATO制动档位: 常规=8, 压力率=41项(BVE车辆), 配置扩展=31, 实际扩展=31
ATO牵引档位: 手动=5, 车辆牵引曲线=31, 配置扩展=31, 实际使用=31, 模式=扩展, ATO牵引档位范围=6..31, 手动映射=[]
ATO档位变化: speed=..., rec=..., accel=..., desired=..., output=...
ATO控制状态: controlling=true, driveMode=AM, atoEngaged=true, ebState=None, speed=...
```

- `ATO制动档位` / `ATO牵引档位` 在首次进入相应控制时输出一次，用来确认车辆压力表/功率曲线数量与扩展配置是否匹配；
- `ATO档位变化` 在 ATO 输出档位变化时记录速度、推荐速度、目标加速度（km/h/s）和期望/实际档位；
- `ATO控制状态` 在 ATO 是否真正控制的状态变化时记录；若输出突然归零，先看这里的 `ebState` 或 `atoEngaged`。

### 常见问题

**DMI 不显示**

检查 `hmiquad` 是否填写，以及车辆面板坐标是否正确。`touch = false` 时仍然显示，但不能点击。

**无法升级 CBTC**

检查：

- 是否已通过两个应答器完成定位；
- 无线是否可用；
- 头部识别是否完成；
- 是否处于 CBTC 区域；
- 是否被近处信号机前的升级保护暂时阻止；
- 是否选择了强制 BM。

**无法进入通信 BM**

检查：

- 设备能力是否为 2；
- 无线是否可用；
- 是否已定位并完成识别；
- 是否处于 CBTC 区域；
- 是否手动进入 RM 且没有预选 BM；
- 是否被信号机前升级保护阻止。

**TDT 不显示**

确认线路已加载 TDT 结构模型，并且 MAP 插件已正常加载。TDT 不是常规文字标签，需要地图中实际放置 `TDT` 结构。

**ATO 不牵引、牵引/制动频繁切换**

- 确认使用扩展测试场景 `UrbalisTest_Extended*.txt`，并且日志中的 `车辆牵引曲线=31`、`实际使用=31`；
- 隔离布局下 `powernotchtranslation` 必须留空；手动/LCF100 使用 P1..P5，ATO 只使用 P6..P31；
- 查看 `ATO档位变化` / `ATO控制状态`：区分是目标加速度在 0 附近变化，还是 `ebState`/`atoEngaged` 导致控制中断；
- 检查 `maxservicedeceleration`、`acceleration` 是否与车辆实际加减速能力匹配。

---

## 8. 运行要求

- Windows 10 1803 或更高版本；
- .NET Framework 4.8；
- 支持 Direct3D 11 的显卡；
- BVE Trainsim 5.8 / 6；
- BveEX 插件框架。
