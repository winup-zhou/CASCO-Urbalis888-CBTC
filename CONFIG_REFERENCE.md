# 配置参考

本文件集中说明 Urbalis 888 的三份 INI 配置，所有键都给出默认值、单位和用途。
扩展制动/牵引的车辆性能表布局见 [PLAYER_GUIDE.md](PLAYER_GUIDE.md) 的
[ATO 扩展制动档位](PLAYER_GUIDE.md#ato-扩展制动档位) 和
[ATO 扩展牵引档位](PLAYER_GUIDE.md#ato-扩展牵引档位)。

带完整中文注释、可直接复制的模板：

- [Samples/UrbalisConfig.sample.ini](Samples/UrbalisConfig.sample.ini)
- [Samples/UrbalisMapConfig.sample.ini](Samples/UrbalisMapConfig.sample.ini)
- [Samples/Urbalis888VehicleExample.sample.ini](Samples/Urbalis888VehicleExample.sample.ini)

配置文件说明：

- 三份 INI 分别放在对应 DLL 同目录：`UrbalisConfig.ini`（车辆插件）、
  `UrbalisMapConfig.ini`（MAP 插件）、`Urbalis888VehicleExample.ini`（车辆侧示例插件）。
- 键名不区分大小写；以 `;` 或 `#` 开头的行是注释。
- 布尔值为 `true`/`false` 或 `1`/`0`；小数使用 `.`。
- 配置只在插件启动时读取一次，修改后需重新启动 BVE/场景。
- 未出现的键使用默认值；格式非法的值通常回退默认值或在加载时钳制到合法范围。
- `UrbalisWayside.json`（车站、限速、防护点、信号点灯等）不在此文件，见
  [UrbalisWayside.README.md](Urbalis888Map/UrbalisWayside.README.md)。
- 主插件配置中**没有** `passDisplayDistance`（它属于 `UrbalisWayside.json`），
  `panel.key`/`panel.bypass` 属于车辆侧示例插件配置，不属于主插件 `[panel]`。

---

## 1. `UrbalisConfig.ini`（车辆插件）

### `[general]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `debug` | `false` | 是否打开独立调试窗口（WinForms），正常游玩建议关闭 |
| `logfile` | `false` | 是否写诊断日志 `urbalis888-plugin.log` 到插件目录 |

### `[keys]`

BVE ATS 按键绑定，可用名称：`S`、`A1`、`A2`、`B1`、`B2`、`C1`、`C2`、`D`、`E`、`F`、`G`、`H`、`I`、`J`、`K`、`L`。

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `ato_mode` | `dual` | ATO 触发模式：`dual` 同时按 `ato1`+`ato2`；`single` 只按 `ato1` |
| `ato1` | `A1` | ATO 启动键 1 |
| `ato2` | `B1` | ATO 启动键 2（`single` 时忽略） |
| `rm` | `A2` | RM 按钮 |
| `bm` | `B2` | BM 选择按钮 |
| `doormode` | `C1` | 车门模式循环切换（MM → AM → AA） |
| `atb` | `C2` | ATB 按钮 |
| `atcrestart` | `F9` | **系统键盘按键**（`System.Windows.Forms.Keys` 名称，不占用 BVE ATS 键）：ATC 重启；按住达到 `atcrestartdelay` 后开始重启，提前松开取消；`None` 禁用 |
| `atcbypass` | `F10` | **系统键盘按键**：ATC 旁路切换；按一次进入 EUM 旁路，再按一次恢复；`None` 禁用 |

### `[sounds]`

BVE ATS 原版声音数组索引（对应车辆 `Sound.cfg` 的 `[Ats]`）；`-1` 表示不播放。

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `buttonpress` | `16` | ATO/RM/BM/车门模式按钮按下音 |
| `buttonrelease` | `17` | 上述按钮抬起音 |
| `doormodetoggle` | `20` | 车门模式循环切换音 |

### `[operation]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `maxspeed` | `80` | EB 速度上限 [km/h]；BM/CBTC 的 EB 速度不会超过该值 |
| `acceleration` | 空（代码兜底 `1.0`） | 最大牵引加速度曲线，格式 `速度:加速度`，单位 `km/h:km/h/s`，逗号分隔，可写多段（如 `0:3.3, 60:2.0`）；供 ATO 最大牵引与 EB 提前量使用；建议按车辆实际能力填写 |
| `recommendspeedoffset` | `-5` | 推荐速度相对 EB 速度的偏移 [km/h]，负值表示推荐速度更低 |
| `recommenddeceleration` | `-2` | 推荐速度曲线减速度 [km/h/s]，负值 |
| `maxservicedeceleration` | `-4` | 最大常用制动减速度 [km/h/s]，负值；ATO 制动选档与停车距离保护基准 |
| `ebpatterndeceleration` | `-3` | EB 触发/目标曲线减速度 [km/h/s]，负值 |
| `tractioncutofftime` | `1200` | 牵引切除并施加 EB 所需时间 [ms]；用于 EB 曲线提前量 |
| `reactiontime` | `2000` | PM 模式司机反应时间 [ms]；由 EB 触发曲线推导警告曲线 |
| `csmwarningoffset` | `2.5` | RM/RMR 警告限值相对 EB 干预限值的下调量 [km/h] |
| `vwarningmin` | `110` | 警告侧速度裕量线性区间起始速度 [km/h] |
| `vwarningmax` | `210` | 警告侧速度裕量线性区间终止速度 [km/h] |
| `dvwarningmin` | `4` | 起点速度对应的警告侧裕量 [km/h] |
| `dvwarningmax` | `5` | 终点速度对应的警告侧裕量 [km/h] |
| `vebimin` | `110` | EB 侧速度裕量线性区间起始速度 [km/h]（仅参与警告计算） |
| `vebimax` | `210` | EB 侧速度裕量线性区间终止速度 [km/h]（仅参与警告计算） |
| `dvebimin` | `7.5` | 起点速度对应的 EB 侧裕量 [km/h]（仅参与警告计算） |
| `dvebimax` | `15` | 终点速度对应的 EB 侧裕量 [km/h]（仅参与警告计算） |
| `extendedbrakenotches` | `0` | ATO 扩展制动档位数（车辆 `PressureRates` 在非常制动档之后追加的条目数）；`0` 仅使用常规常用制动；详见 [ATO 扩展制动档位](PLAYER_GUIDE.md#ato-扩展制动档位) |
| `brakepressurerates` | 空 | 可选回退：完整逗号分隔 `PressureRates`（含缓解、常规、非常及扩展档）；留空时优先读取 BVE 车辆实际 `PressureRates`，仅在读取失败时使用；填写须与车辆完全一致 |
| `extendedpowernotches` | `0` | 扩展后的 ATO 牵引档位**总数**（含手动档位对应的曲线）；`0` 仅使用手动 `PowerNotchCount`；仅在车辆实际提供更多功率曲线且可读取时启用；详见 [ATO 扩展牵引档位](PLAYER_GUIDE.md#ato-扩展牵引档位) |
| `powernotchtranslation` | 空 | 手动牵引档位 → ATS 输出档位映射（按手动 P1..PM 顺序，严格递增）；兼容/隔离布局留空，重排布局才需要填写，例如 `1, 10, 22, 31`；详见 [ATO 扩展牵引档位](PLAYER_GUIDE.md#ato-扩展牵引档位) |
| `rmspeed` | `25` | RM 模式限速 [km/h] |
| `rmrspeed` | `5` | RMR 模式后退限速 [km/h] |
| `reversestepdistance` | `5` | RMR 后退超过该距离 [m] 后触发并锁存紧急制动 |
| `bmselecttimeout` | `10` | BM 选择框自动关闭超时 [s]；`0` 表示不超时 |
| `atcinitseconds` | `5` | ATC 初始化测试最短等待时间 [s]；`0` 可缩短测试 |
| `atcrestartdelay` | `5` | ATC 重启按钮需按住的秒数 [s]（范围 0..3600）；系统键长按达到该值后开始重启，提前松开取消；DMI 菜单“重启 → 确认重启”同样等待该时长 |
| `atcrestartduration` | `40` | ATC 重启离线持续时间 [s]（范围 0..3600）；期间 ATC 施加紧急制动（ATC 旁路打开/车辆侧 `AtsOutputSuppressed` 除外），DMI 显示重启专用页面（M 区不显示、C1 惰行、C2-C3 无预选、C5 两端未激活、下一站/终点站/车次号/目的地占位符、无司机号、左下角日期时间 `--/--/---- --:--:--`）、信息栏高优先级闪烁“ATC重启，进行维护”且不清空其他消息；该提示信息仅在满 `atcrestartdelay` 真正进入重启后才显示。ATC 旁路打开时同样可重启：等待期保持旁路 EUM 页，重启期显示重启页但不施加 ATC 制动（手动透传），完成后回到旁路并需关闭旁路后重新初始化。非旁路时结束后直接回到正常流程（默认 CM CBTC、未定位）：驾驶室仍激活则立即重新初始化/定位，钥匙关闭则普通未激活屏保，激活后同样直接初始化 |
| `doorcloserequestdelay` | `5` | 车门打开后至少等待多少秒才允许请求关门/显示请求关门图标；小于 5 时按 5 |
| `autodooropendelay` | `1000` | 列车停稳后自动开门等待时间 [ms]；负值按 0 |
| `departureallowleadseconds` | `5` | 发车倒计时剩余不超过该秒数时即显示 M6“允许发车”并播放发车音；`0` 表示仅在计划发车时刻到达后显示；范围 0..300。实体站需本站要求开门且本次停站已开过至少一次门（停准在车门允许范围内）；虚拟站需在停车点停稳（无需开门）；跳停站、非虚拟 `doorSide = 0` 站不会显示 |

#### 警告与 EB 干预速度怎么算（openETCS 公式）

`vwarningmin` / `vwarningmax` / `dvwarningmin` / `dvwarningmax`、
`vebimin` / `vebimax` / `dvebimin` / `dvebimax` 这组参数移植自
openETCS/ETCS 的固定速度裕量模型。在本插件里，这 8 个键**只用于计算
“警告限值比 EB 干预速度低多少”**；真正的 EB 干预速度（红针/EB 触发点）
由 `ebpatterndeceleration`、限速/移动授权、`maxspeed` 和
`tractioncutofftime` 决定，不会被这组裕量键改变。理解它们可以避免
“为什么离 EB 还很远就报警”或“为什么 EB 前几乎没有警告”。

> 扣车停稳显示把 EB 干预速度归零时（车门关闭），该归零只用于显示/防护限速，不会单独触发自动 EB；扣车 EB 仅在列车已停稳/到达后真实移动（>0.5 km/h）或越过移动授权终点时触发。自动 EB、超速 EB 与缓解会写入 `urbalis888-plugin.log`（`自动紧急制动` / `超速紧急制动` / `紧急制动缓解`）。

1. **EB 干预速度**：插件先按 `ebpatterndeceleration` 和轨旁限速、移动授权
   计算 EB 曲线，结果不超过 `maxspeed`。如果当前实测正加速度为 a，
   在 `tractioncutofftime` 毫秒内还会继续加速，因此会把 EB 干预速度再减去
   `a × tractioncutofftime / 1000`（a 不超过 `acceleration` 曲线给出的最大
   加速度）。这段就是 openETCS 里的 `A_est1` 牵引切除提前量。
2. **CSM 顶棚速度监控警告**（当前顶棚限速是主要限制时）。`DvEbi` 是
   ETCS 概念上的 EB 侧裕量，`DvWarning` 是警告侧裕量，两者之差决定警告
   限值比 EB 干预速度低多少：

   ```text
   警告限值 = EB干预速度 − (DvEbi(v) − DvWarning(v))
   ```

   其中 `v` 是当前 EB 干预速度，`DvWarning` 和 `DvEbi` 按各自的速度区间线性变化：

   ```text
   v ≤ vmin：                 dvmin
   vmin < v < vmax：          dvmin + (dvmax − dvmin) × (v − vmin) / (vmax − vmin)
   v ≥ vmax：                 dvmax
   ```

   也就是说，高速时 EB 和警告的裕量都会变大，而且 EB 裕量比警告裕量大。
   以默认值为例：速度不超过 110 km/h 时，警告裕量 4 km/h、EB 裕量
   7.5 km/h，警告限值 = EB 干预速度 − 3.5 km/h；速度达到 210 km/h 时，
   警告限值 = EB 干预速度 − 10 km/h。默认 `maxspeed = 80`，所以默认情况下
   整个运行范围都只用到低速度端的 4 / 7.5 km/h 两个值。
3. **TSM 临时限速/前方限速警告**（前方有比当前顶棚更低的限速、停车点，
   目标制动曲线已低于当前顶棚时）：不再用上面的固定差值，而是把 EB 曲线
   按司机反应时间向前平移后再取允许速度。提前距离为
   `当前警告速度 / 3.6 × reactiontime / 1000`（米），实现中会迭代 3 次并取
   更严格的结果。`reactiontime = 2000` 表示大约提前 2 秒开始警告；
   设为 0 时警告曲线基本与 EB 曲线重合。
4. **RM / RMR**：用 `csmwarningoffset` 直接把警告限值放在 EB/限速下方
   （`rmspeed − csmwarningoffset`、`rmrspeed − csmwarningoffset`）。
5. **AM 模式**：ATO 控制时不触发警告（黄色指针/告警音由 ATO 接管），
   但 EB 干预仍然生效；切回人工模式后警告恢复。

调参提示：

- 默认 CSM 警告限值只比 EB 干预速度低 3.5 km/h（`dvebimin 7.5 −
  dvwarningmin 4`）。希望**更早**警告：减小 `dvwarningmin` / `dvwarningmax`
  （例如 `dvwarningmin = 2`，低速时警告 = EB − 5.5 km/h），或增大
  `dvebimin` / `dvebimax`。希望**更晚**警告、减少误报：增大 `dvwarning*`，
  但不要让警告裕量超过 EB 裕量。
- 默认裕量速度区间起于 110 km/h，而本插件默认 `maxspeed = 80`；如果线路
  最高速度低于 110 km/h，可以降低 `vwarningmin` / `vebimin`，并把
  `vwarningmax` / `vebimax` 设到接近线路最高速度，再配置对应的
  `dvwarningmax` / `dvebimax`，让裕量随速度变化。
- `tractioncutofftime` 和 `reactiontime` 是时间提前量：数值越大，
  EB/警告越早；不要为了“更安全”盲目调大，否则正常追踪推荐速度时会频繁触发。
- 上述 8 个裕量键只影响警告限值，不改变 EB 触发点；`tractioncutofftime` 和
  `acceleration` 会影响 EB 干预速度的牵引切除提前量。所有警告/EB 计算都不改变
  `recommenddeceleration`、`maxservicedeceleration` 所决定的推荐速度曲线和
  ATO 选档基准。

### `[ato]`

ATO 控制调参（时间常数、节能惰行、停车保护和制动档位平滑）。所有键均可省略；
省略时使用下表默认值。修改后需要重启 BVE/场景。日志中的 `ATO调参:` 行会打印实际加载值，
便于确认配置是否生效。

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `feedforwardseconds` | `2.0` | 推荐速度变化率前馈的一阶低通时间常数 [s]（0.05..10）；越大越平滑，但进站/限速响应稍慢 |
| `speedresponseseconds` | `1.6` | 速度误差反馈时间常数 [s]（0.2..10）；越小跟踪越紧，过小可能振荡 |
| `notchupdateintervalms` | `120` | ATO 档位重算最小间隔 [ms]（16..1000） |
| `accelerationdeadband` | `0.12` | 牵引/制动方向判定死区 [km/h/s]（0..2） |
| `directionswitchthreshold` | `0.40` | 由牵引转制动、由制动转牵引的反向阈值 [km/h/s]（0..2，且不小于 `accelerationdeadband`） |
| `controltargetriseseconds` | `1.2` | 控制目标上升时的一阶低通时间常数 [s]（0.05..10） |
| `controltargetfallseconds` | `0.2` | 控制目标下降时的一阶低通时间常数 [s]（0.05..10）；连续平滑下降，消除“保持后突跳”造成的制动档位锯齿 |
| `controltargetdropband` | `2.0` | 单次更新内目标下降超过该值 [km/h] 时立即跟随（0.1..20）；用于进站/限速突降，避免滞后 |
| `coasting` | `true` | 是否启用节能惰行（到速/目标稳定后回 0 档滑行，掉速超过 `coastband` 后再牵引） |
| `coastenterband` | `0.5` | 进入惰行时允许低于目标速度的带宽 [km/h]（0..5） |
| `coastband` | `2.0` | 惰行中速度低于目标超过该带宽 [km/h] 时退出惰行并重新牵引（0.1..20；实际值会自动大于 `coastenterband`） |
| `coastmaxreferencerate` | `0.2` | 推荐速度下降速率超过该值 [km/h/s] 时禁止进入/立即退出惰行（0..5）；上升或平稳不限制；`0` 表示仅在不下降时允许惰行。进站停车/限速曲线中 `recAccel` 为较大负值，会保持正常制动跟踪而不惰行 |
| `stoplookaheadseconds` | `0.10` | 车站停车保护的前视反应时间 [s]（0..1）；仅当距停车点大于 2m 时计入 |
| `stopmarginmeters` | `0.0` | 车站停车保护保留的物理余量 [m]（0..1）；默认 0 时名义 2 km/h/s 进站曲线不会触发保护，增大后保护会更早介入 |
| `stopguardratio` | `0.90` | 所需减速度超过最大常用制动该比例 [0.3..1.0] 时停车保护才介入；越小介入越早。一旦介入，会绕过限斜率/惰行/逐级加档/档位保持直接输出最大常用制动档 |
| `accelslewrate` | `2.0` | ATO 目标加速度变化率限制 [km/h/s²]（0..50；0 表示关闭，建议 1~3）；越大制动施加越快，越小越柔和 |
| `brakenotchhysteresis` | `0.05` | 制动档位滞回，占最大常用制动压力比例 [0..0.5]；当前档位压力与目标压力之差在此范围内时保持当前档位 |
| `brakenotchminholdms` | `250` | 制动档位最短保持时间 [ms]（0..2000）；仅抑制制动档位向更轻制动档的减档（降到 0 档不限制），增制动不受限，避免停车保护被延迟 |
| `brakenotchstepup` | `3` | 扩展制动档位每次最多增档数（1..62）；从惰行/牵引进入扩展制动时先到最轻扩展档，再逐级加档 |
| `brakenotchstepdown` | `2` | 扩展制动档位每次最多减档数（1..62） |

#### 节能惰行（`coasting`）

- 平直/巡航运行时，ATO 在速度进入目标速度下方 `coastenterband`（默认 0.5 km/h）以内、
  控制目标已稳定（已追上原始推荐目标）且不需要制动时，把档位回 0（惰行），让列车靠自然阻力缓慢掉速；
- 速度低于目标超过 `coastband`（默认 2.0 km/h）后才重新牵引，形成“牵引—惰行”循环，
  不再用持续小牵引把速度钉在目标值上；
- 当推荐速度正在下降（`recAccel < -coastmaxreferencerate`，如进站停车曲线、区间限速）时
  不进入惰行，仍按正常制动曲线跟踪；需要制动（速度超过目标或停车保护/EB 介入）时立即退出惰行；
- 推荐速度仍在上升、控制目标尚未追上原始目标时（即加速尚未到速）不进入惰行；到速/目标稳定后
  即使前馈仍为小幅正值，ATO 也会及时回 0 档，避免“到速后仍维持牵引”；
- 因此巡航时速度允许在“推荐速度 − `coastband`”到推荐速度附近波动。想更省电可适当加大
  `coastband`（例如 2.5~3.0），想更贴近推荐速度可减小到 1.0~1.5，或设 `coasting = false` 关闭。
  DMI 推荐速度曲线本身不因惰行而改变。

#### 停车末段与制动档位平滑

- 进站推荐速度曲线仍是 `v = √(2·a_recommend·s)`（默认 `recommenddeceleration = -2 km/h/s`），
  该曲线的减速度本身不随距离增大；此前“末段很陡/停车冲动”的主要来源是旧停车保护：
  它在最后几厘米仍按“0.1s 反应距离 + 5cm 余量”要求接近满制动，并把目标直接打到最大常用制动。
  现在停车保护只在所需减速度超过 `stopguardratio`×最大常用制动（默认 0.9）时兜底介入，
  距停车点 2m 内不再计入反应距离；默认 `stopmarginmeters = 0` 时，名义 2 km/h/s 曲线所需
  减速度约为 2 km/h/s，远低于保护阈值，因此不会在最后几厘米误触发。正常进站末段由推荐曲线、
  控制目标下降低通和 `accelslewrate` 共同平滑。
- **兜底优先于舒适性**：一旦停车保护介入（所需减速度超阈值、越过停车点未停稳，或停站未开门
  的保持制动分支），ATO 会在该次档位计算中绕过惰行、`accelslewrate`、扩展制动逐级加档和
  档位最短保持，直接输出最大常用制动档/保持制动档，避免安全兜底被舒适性滤波拖慢。默认参数下
  这只在真正过快或越过停车点时发生；若主动增大 `stopmarginmeters` 或降低 `stopguardratio`，
  保护会更早介入，且介入时同样立即输出最大常用制动档。
- 制动档位平滑有三层：
  1. `controltargetfallseconds` / `controltargetdropband` 与控制目标一阶低通消除推荐速度台阶锯齿；
  2. `accelslewrate` 限制目标加速度变化率，避免一次跳到高制动档；
  3. `brakenotchhysteresis` 保持边界附近的当前档位，`brakenotchminholdms` 抑制制动档位向更轻制动档的过快减档（完全缓解到 0 档不在此限），
     扩展制动档位通过 `brakenotchstepup` / `brakenotchstepdown` 逐级施加/缓解。
- 推荐调法：若仍觉得停车制动偏猛，先把 `accelslewrate` 降到 1.0~1.5；若制动过程中档位仍抖动，
  把 `brakenotchhysteresis` 提到 0.08~0.10、`brakenotchminholdms` 提到 300~400，
  扩展制动档位可把 `brakenotchstepup` 降到 2。若进站末段仍冲过停车点，可适当**降低**
  `stopguardratio`（如 0.85）或增大 `stopmarginmeters`（如 0.02~0.05），让保护更早介入
  （注意介入时会立即输出最大常用制动，优先保证不越过停车点），同时保持 `accelslewrate` 不过低；
  `stoplookaheadseconds` 只影响距停车点 2m 以外的预判。
- 常规 8 档制动与扩展 31 档制动共用上述参数；扩展档位只改变可用的细分数，`brakenotchstepup/down`
  仅对扩展档位生效，常规档位仍按每次最多 1 档移动。

### `[safety]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `bmsafetydistance` | `20` | BM 防护点前的停车安全余量 [m] |
| `stationstartdistance` | `100` | 距下一站停车点小于该值视为站内 [m]；影响 ATO 站内接通条件 |
| `stationenddistance` | `5` | 越过停车点该距离后视为出站/允许切换下一站 [m] |
| `atbvalidspeed` | `25` | ATB 有效图标、按钮和激活允许的最大速度 [km/h]；负值按 0 |
| `targetspeedshowdistance` | `1000` | 目标速度/距离条的最大显示距离 [m] |
| `trainlength` | `160` | 玩家列车长度 [m]；不读取 BVE 车辆长度；`<=0` 时按 160m 兜底 |
| `doorenablewindow` | `1` | 停准判定窗口 [m]：门使能、PSD 与停准状态使用 |
| `rmbuttondistance` | `200` | BM/CBTC 下距授权终点小于该值且速度低于 `rmspeed` 时点亮 RM 按钮 [m]；IXL 自动为 RM，不需要按钮 |

### `[display]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `externalwindow` | `false` | 启用独立外置 DMI 窗口（鼠标点击同样可操作 DMI） |
| `externalwindowtopmost` | `false` | 外置 DMI 窗口是否置顶 |
| `dmifont` | `SimHei` | DMI 汉字字体 |
| `dminumericfont` | `Arial` | DMI 数字/ASCII 字体 |
| `dialspeedmax` | `100` | 速度表量程 [km/h]，可选 `100`/`120`/`140`/`160`/`180`；其他值归一到最近可选值 |
| `showkmh` | `false` | 速度表是否显示 km/h 单位 |
| `hmiquad` | 空 | DMI 在驾驶台面板上的四边形：`x,y;x,y;x,y;x,y`（左上、右上、右下、左下）；留空不显示；需按车辆逐车测量，示例见模板 |
| `touch` | `true` | 是否允许在游戏画面上点击/触控 DMI |
| `touchcursor` | `false` | 是否显示触控测试的鼠标准星/焦点标记（不影响点击） |
| `renderinterval` | `200` | DMI 最小刷新间隔 [ms]；小于 16 时按 16 |
| `caboffwakeseconds` | `10` | 驾驶室未激活（含 ATC 重启完成后钥匙关闭的普通未激活屏保）时，点按 DMI 后显示页面的秒数 [0..3600]；到期自动回屏保 |
| `softwareversion` | `"716"` | 待机画面“软件版本 XXX”的三位数字版本号 |
| `softwareversionmoveinterval` | `5` | 待机画面版本文字随机移动间隔 [s]；`0` 不移动 |
| `autobrightnessmin` | `10` | 自动亮度映射夜晚最低百分比 [10..100] |
| `autobrightnessmax` | `100` | 自动亮度映射白天最高百分比 [10..100] |
| `defaultbrightness` | `40` | 进入场景时默认亮度百分比 [10..100] |
| `defaultvolume` | `40` | 进入场景时默认音量百分比 [0..100] |

### `[panel]`

值为车辆 `Panel` 文件 `panel[]` 数组中的输出索引；`-1` 表示不输出。
钥匙、门使能旁路、车门面板输出由车辆侧示例插件自己的 `[panel]` 配置。

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `rm` | `29` | RM 按钮灯 |
| `ato` | `40` | ATO 启动按钮灯 |
| `cbtc` | `28` | CBTC 指示灯 |
| `atb` | `30` | ATB 按钮灯 |
| `doormode` | `-1` | 门模式开关原版输出 |
| `atcrestart` | `-1` | ATC 重启按钮/状态灯输出：等待重启时闪烁（500ms）、重启中常亮、其余熄灭 |
| `atcbypass` | `-1` | ATC 旁路开关/状态灯输出：旁路时点亮 |

---

## 2. `UrbalisMapConfig.ini`（MAP 插件）

### `[pretrain]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `name` | `ptrain` | 前车名称（对应场景 `Train['...'].Load` 名称）；留空或找不到时考虑所有前方他列车 |
| `trackkey` | 空 | 前车轨道键；留空不限定轨道 |
| `length` | `160` | 前车车头到车尾的防护长度 [m] |

### `[safety]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `distance` | `30` | 防护点与列车之间的安全余量 [m] |
| `positiontolerance` | `5` | 车载上报位置与轨旁真实位置允许的偏差 [m] |
| `stationenddistance` | `5` | 车头越过停车点多少米后，轨旁选定下一站 [m] |

### `[communication]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `cycle` | `600` | CC 与 ZC 通信周期 [ms]；小于 16 时按 16 |

### `[wayside]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `file` | `UrbalisWayside.json` | 轨旁设定 JSON 文件名，位于 MAP 插件目录 |

### `[protectionpoint]`（可选）

任意以 `protectionpoint` 开头的键，值中的里程 [m] 按 `;` 或 `,` 分隔，可写多行/多个键。
这些固定防护点与 `UrbalisWayside.json` 中的 `protectionPoints` 一起生效。示例：

```ini
[protectionpoint]
p1 = 1000; 2500
```

---

## 3. `Urbalis888VehicleExample.ini`（车辆侧示例插件）

键位为普通键盘按键（`System.Windows.Forms.Keys` 名称），不是 BVE ATS 键。

### `[general]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `showdebug` | `true` | 是否显示 Assistant 调试图（钥匙/门/ATO 档位等） |
| `logfile` | `true` | 是否写日志 `urbalis888-vehicle-example.log` 到插件目录 |

### `[keys]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `key_switch` | `K` | 钥匙开关 |
| `door_bypass` | `B` | 门使能旁路开关 |
| `left_open` | `E` | 左门开 |
| `left_close` | `R` | 左门关 |
| `right_open` | `O` | 右门开 |
| `right_close` | `I` | 右门关 |
| `brake_force_reduced` | `G` | 切换“制动力减小”模拟反馈（写入 `VehicleInterface.BrakeForceReduced`，控制 DMI C4 图标；不参与制动计算） |

### `[key_switch]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `initial_on` | `false` | 进入场景时钥匙是否默认打开 |
| `off_brake` | `EB` | 钥匙关闭/打开时制动手柄必须处在的位置：`EB` 紧急制动位，`N` 制动中立位 |
| `reverser_brake` | `EB` | 换向器切换时制动手柄必须处在的位置；留空沿用 `off_brake` |

### `[doors]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `initial_bypass` | `false` | 进入场景时门使能旁路是否默认打开 |
| `max_open_speed_kmh` | `0.5` | 允许操作车门的速度上限 [km/h] |
| `door_open_complete_ms` | `3000` | 车门开始打开后延迟多少毫秒点亮“车门开”面板 |

门使能旁路打开期间不执行自动开关门：车辆侧示例插件忽略自动请求，手动开关门按钮保持响应；
此时 Urbalis 也不输出自动模式标志、不发送自动开关门请求。

### `[brakes]`

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `initial_reduced` | `false` | 进入场景时是否默认反馈“制动力减小”（仅影响 DMI C4 图标） |

### `[panel]`

BVE 车辆 `Panel` 文件 `panel[]` 输出索引；`-1` 不输出。

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `door_open_allowed` | `0` | 开门允许（门使能有效或旁路打开） |
| `door_open` | `1` | 车门开（检测到开始打开并满足 `door_open_complete_ms`） |
| `door_close` | `2` | 车门关（BVE 报告全部车门完全关闭） |
| `key` | `-1` | 钥匙状态输出 |
| `bypass` | `-1` | 门使能旁路状态输出 |
| `brake_force_reduced` | `-1` | 制动力减小状态输出（可接车辆指示灯；DMI 图标不依赖此输出） |

### `[sounds]`

BVE ATS 原版声音数组索引（车辆 `Sound.cfg` 的 `[Ats]`）；`-1` 不播放。

| 键 | 默认值 | 说明 |
| --- | --- | --- |
| `button_press` | `16` | 开关门按钮按下 |
| `button_release` | `17` | 开关门按钮抬起 |
| `key_on` | `18` | 钥匙插入/打开 |
| `key_off` | `19` | 钥匙拔出/关闭 |
| `bypass_toggle` | `20` | 门使能旁路切换 |

---

## 4. 常见修改与排查

- **只改 ATO 运行参数**：调整 `[operation]` 的 `recommenddeceleration`、
  `maxservicedeceleration`、`ebpatterndeceleration`、`acceleration` 等，并确认车辆
  实际加减速能力；修改后重启场景。
- **ATO 节能惰行/制动平顺性调参**：`[operation]` 决定推荐速度曲线和最大加减速能力；
  `[ato]` 决定 ATO 控制时间常数、惰行带宽、停车兜底和制动档位平滑。常用入口：
  想更省电调大 `coastband`，觉得停车制动偏猛先降 `accelslewrate`，档位抖动调大
  `brakenotchhysteresis` / `brakenotchminholdms`，进站冲过停车点则降低 `stopguardratio`。
  完整键表与调法见本文件 `[ato]` 段；日志 `ATO调参:` 会打印实际加载值。
- **允许发车提前显示**：调整 `[operation] departureallowleadseconds`（默认 5 秒）。
  倒计时剩余不超过该值时即显示 M6“允许发车”并播放发车音；设为 0 则只在计划发车
  时刻到达后显示。实体站还必须满足“该站要求开门且本次停站已实际开过至少一次门
  （停准在车门允许范围内）”；虚拟站只需在停车点停稳且未扣车（无需开门）。
  未开门、跳停站或非虚拟且无开门方向的车站不显示。DEP 倒计时仍走到 0，TDT 行为不变。
- **E217 扩展档位测试**：使用 `UrbalisTest_Extended.txt` /
  `UrbalisTest_Extended_ExampleVehicle.txt`，对应
  测试场景目录中的 `BveEx.Samples\Vehicles\E217r\UrbalisExtended_README.md`
  所描述的独立扩展车辆。现场 `UrbalisConfig.ini` 当前填 `extendedbrakenotches = 31`、
  `extendedpowernotches = 31`、`powernotchtranslation =`（留空）。
- **双系统 / 多插件共用车辆**：牵引必须采用“前 M 条保持手动曲线、M+1..N 为独立 ATO 曲线”
  的隔离布局，`powernotchtranslation` 留空；制动扩展条目只能追加在非常制动之后。
  同时仍需系统选择层保证同一时刻只有一个系统拥有最终 `AtsHandles` 输出权。
- **日志**：`[general] logfile = true` 时写入 `urbalis888-plugin.log`；ATO 输出变化与
  控制状态会记录 `ATO档位变化` / `ATO控制状态`，M6 状态变化会记录
  `发车指示`（含 `remaining`、`doorOpenedAtStation` 等），详见
  [PLAYER_GUIDE.md](PLAYER_GUIDE.md) 的日志与排查章节。
- **跳停图标显示距离**：在 `UrbalisWayside.json` 中用顶层或车站级
  `passDisplayDistance` 配置，不在本 INI 中。
