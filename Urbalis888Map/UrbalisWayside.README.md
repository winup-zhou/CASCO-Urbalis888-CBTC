# Urbalis 888 轨旁设定列表（JSON）

文件位置：map 插件目录下的 `UrbalisWayside.json`，可通过
`UrbalisMapConfig.ini` 的 `[wayside] file=` 修改文件名。

## 结构

```json
{
  "date": "2026-12-16",
  "vehicle": {
    "deviceCapability": 2,
    "destination": 1,
    "trainNumber": 1001
  },
  "territory": { "start": -100000000, "end": 100000000 },
  "territories": [
    { "start": 0, "end": 3000 },
    { "start": 5000, "end": 9000 }
  ],
  "routeBlockZones": [
    { "start": 0, "end": 1000 }
  ],
  "signalCancelIndex": 255,
  "signalLightingScheme": "Dark",
  "signalSpecialIndex": 3,
  "signalApproachDistance": 1000,
  "atbValidDistance": 40,
  "minTrainLength": 160,
  "stationMotionEndpoint": 5,
  "radioZones": [
    { "start": 0, "end": 3000 },
    { "start": 3200, "end": 8000 }
  ],
  "alwaysLitZones": [
    { "start": 0, "end": 100 },
    { "start": 1400, "end": 1600 }
  ],
  "permanentSpeedLimits": [
    { "location": 0, "limit": 80 }
  ],
  "temporarySpeedLimits": [
    { "location": 3000, "limit": 40, "startTime": "10:15:00", "endTime": "10:30:00" }
  ],
  "protectionPoints": [
    { "location": 7400, "openTime": "09:55:00" }
  ],
  "stations": [
    {
      "id": 1,
      "name": "一橋",
      "location": 0,
      "stopPosition": 0,
      "pass": false,
      "memoryLocalization": false,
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
    }
  ]
}
```

## 字段说明

- `date`：场景日期（`yyyy-MM-dd`，也支持 `yyyy/MM/dd`）；用于 DMI 页眉日期。
  未配置或格式非法时不读取本地系统时间，DMI 日期显示 `--/--/----`；
  BVE 时刻跨 0 点时日期自动递增。
- `vehicle`
  - `deviceCapability`：0 无设备 / 1 仅点式 BM / 2 完整 CBTC（原 96811）
- 车门模式已不再由 JSON 设置，改由车辆插件的 ATS 键切换：
  `UrbalisConfig.ini` 的 `[keys] doormode`，循环 `MM` → `AM` → `AA`。
- 车站 `stations[].name` 同时作为 DMI 下一站/终点站/目的地的站名显示来源。
- `initialLevel`：**上电默认 CM CBTC 是车辆插件写死的默认，JSON 无需写该字段**；仅在调试时可显式覆盖 0 IXL / 1 BM / 2 CBTC（原 96813，只在场景开始应用一次）。注意显式 0 会以 RM/IXL 运行（不存在 CM IXL）；默认 CM CBTC 不代表已完成定位、头部识别或通信识别。
  - `destination`：目的地编号（原 96825）
  - `trainNumber`：车次号（原 96826）
- `signalCancelIndex`：CBTC 信号机灭灯后的信号索引（原 INI `[signal] cancelindex`）
- `signalLightingScheme`：CBTC 区域正线信号机点灯方案（可在 MAP 插件侧选择）：
  - `Dark`：3.1.1 常态灭灯，非 CBTC 车接近点灯
  - `LitApproachDark`：3.1.2 常态点灯，CBTC 车接近灭灯
  - `Lit`：3.2.1 没有特殊灯位的点灯方式
  - `LitSpecial`：3.2.2 有特殊灯位的点灯方式
- `signalSpecialIndex`：`LitSpecial` 方案下 CBTC 列车运行时使用的特殊灯位索引
- `signalApproachDistance`：`Dark` 方案中非 CBTC 车接近时的点灯距离 [m]
- `atbValidDistance`：ATB 有效状态在出站信号机前多少米开始显示 [m]；全局默认 40，
  0 表示沿用平台占用范围；车站对象中可单独覆盖
- `passDisplayDistance`：跳停图标显示范围（距跳停车站停车点多少米）[m]；全局默认 300，
  车站对象中可单独覆盖
- `minTrainLength`：轨旁最小列车长度 [m]，仅从 JSON 设置；头部识别完成条件和
  CBTC 升级点使用该值，要求下一闭塞空闲且车头距下一闭塞起始点小于该值；
  小于该长度且位于 CBTC 区域外的计轴区段不能用于列车识别；
  未配置或非法时记录日志并兜底为 160m
- `stationMotionEndpoint`：扣车/进路未开放时，CBTC 移动授权终点在停车点后的附加距离 [m]；
  默认 5，非法或负数时记录日志并兜底为 5。车门/站台门开启或扣车回撤 MA 时也作为停车点后的
  最小余量：当出站信号机前 `safetyDistance` 落在停车点或其后方时，MA 取
  `max(出站信号机 − safetyDistance, 停车点 + max(1, stationMotionEndpoint))`（不超过出站信号机），
  避免列车按正常停车点进站时越过 MA 触发 EB、无法停准
- `territory`：CBTC 区域范围 `{ start, end }`（原 INI `[territory]`）；范围外的信号不灭灯、
  不允许 CBTC 升级，BM/CBTC 的授权终点超出该范围时视为无效并限制到边界
- `territories`：可选的 CBTC 区域数组，用于不连续的 CBTC 区域；配置后覆盖 `territory`。
  相邻/重叠区段会合并。列车车尾完全出清一个 CBTC 区域后失去定位并清零应答器计数，
  下一次进入 CBTC 区域必须重新计数两个应答器，再完成头部识别后才可升级。
- `routeBlockZones`：可选的**库内进路闭塞**区段数组，每项 `{ "start": ..., "end": ... }`。
  每个区段必须完整位于某个 CBTC 区域内，否则记录日志并忽略该区段。区段内即使列车处于
  CBTC，也按固定闭塞防护：两个信号机之间只允许一辆车，前方闭塞被其他列车占用时授权终点
  停在该闭塞入口信号机前；区段内信号机始终点亮（按闭塞占用显示红/开放），不因
  `signalLightingScheme` 灭灯或使用特殊灯位。区段内（`[start, end)`）的计轴区段不参与
  正常头部识别，`end` 处的区段可作为转换轨/正线的正常识别入口。CBTC 防护始终要求
  无线电可用；无正常识别时只有在进路闭塞内、已定位且无线电正常才授予 CBTC 授权，
  且授权不越过该区段末端。**进路闭塞区内默认不启用 ATO**（车头进入该区即自动退出 AM
  转 CM，区内无法重新接通；离开区域后恢复），且**区内不布置 BM 信标（96801/96802）**：
  信号机常亮由本轨旁逻辑控制，不依赖点式 BM 授权；96803 定位 FB 与 96804/96805 仍可布置。
- `radioZones`：无线覆盖区段数组，支持多个区段；为空表示全线覆盖（原 INI `[radiozone]`）
- `alwaysLitZones`：常点灯区段数组，支持多个区段；为空表示没有常点灯区（原 INI `[alwayslit]`）
- `permanentSpeedLimits`：永久限速，始终有效（原 96810/旧格式限速）
- `temporarySpeedLimits`：临时限速，在 `startTime`（含）至 `endTime`（不含）之间有效；
  未填时间视为始终生效；支持跨零点时间窗
- `protectionPoints`：顶层数组，不属于某个车站
  - `location`：防护点位置
  - `openTime`：开放时间；列车到达该时间后此防护点不再限制移动授权
- `stations`：每个车站一个对象
  - `id`：当前站 ID
  - `nextStationId`：下一站 ID（不是站名，DMI 下一站使用）；显式 `-1` 表示**没有下一站信息**
    （DMI 下一站显示 `---`，ATO 不可用）；省略该字段时仍按排序后的下一站自动补齐；
    `0` 也按无下一站处理（兼容旧配置）
  - `location` / `stopPosition`：车站位置 / 停车点
  - `pass`：是否跳停
  - `doorSide`：1 左 / 2 右 / 3 两侧（原 96821）
  - `routeOpenTime` / `departureTime`：进路开放时间 / 计划发车时间（原 96822/96823）
  - `closeRequestTime`：请求关门显示时间（绝对时间 `HH:mm:ss`）；未配置时按 `departureTime` 一致兜底，
    两者都未配置时不显示；门打开且到达该时间后显示请求关门，车门关闭后立即隐藏
  - 不再单独配置扣车：只要填写了 `routeOpenTime`（进路开放时间），该站即按扣车站处理；
    扣车持续到进路开放时间
- `pass`：JSON 跳站标记；仅在 CBTC 等级、已定位且无线可用时生效。
BM（无论是否有通信）和 IXL 下 ATO 不知道本站要跳停，仍按正常停车站停车；
但这只是停车，不表示本站进入扣车状态，也不会因此强制扣车信号机红灯。
生效的跳车站不显示停车窗、不扣车、不强制扣车信号红、不启动 TDT。
    不读取 BVE `Stations.csv` 的原始车站数据，缺失 JSON 车站数据时不使用原始 CSV 兜底。
  - `platformLength`：站台区域长度；0 时按列车长度兜底
  - `autoTurnback`：是否可自动折返（ATB）
  - `atbValidDistance`：本站 ATB 有效显示范围 [m]；未配置时使用顶层值
  - `passDisplayDistance`：本站跳停图标显示范围 [m]；未配置时使用顶层值
  - `hasPlatformDoors`：是否有站台门
  - `memoryLocalization`：可选，默认 `false`。仅对 `virtual = true` 的车站有效；为 `true` 时
    该虚拟站作为记忆定位站（库内列位）：列车上电默认 CM CBTC，从该站出发时显示闪烁的 `L`
    （未定位、无 MA，按 RM 进入 RM/IXL 人工驾驶至信标）；通过 96804 确认成功后显示固定 `L`
    并建立记忆定位，失败则显示打叉 `L` 并清除定位；确认成功且无线电正常时通过 96805 直接
    建立 CBTC 并回到 CM，否则保持 RM/IXL，直到转换轨完成正常识别。当前实现读取排序后的
    第一站（库内起始站）是否启用记忆定位。定位图标按实际状态显示：未确认且未定位时闪烁 `L`；
    96804 成功或重新刷 2 个应答器建立定位后按既有 M10 逻辑显示（RM/IXL 已定位为固定 `L`）；
    进入 CBTC 且 CM/AM 可用后隐藏；失败且未定位时显示打叉 `L`。
  - `virtual`：站台类型；`false` 为实体站台，`true` 为虚拟站台。虚拟站台不提供车门使能、
    不输出 PSD 状态；可作为 ATB 目标停车点，也可作为记忆定位站/转换轨虚拟站台
    ATB 场景下将当前车站的 `nextStationId` 指向下一座 `virtual=true` 的虚拟车站；虚拟车站的
    `nextStationId` 通常为 `0`，表示没有后续车站。
- `psdOpenDelay`：检测到车门打开后延迟多少毫秒打开 PSD（站台门）
- `psdCloseDelay`：检测到车门开始关闭后延迟多少毫秒关闭 PSD；从开始关闭计时，
  不等待车门完全关闭
- `psdOpenDuration` / `psdCloseDuration`：PSD 从开始打开到完全打开 / 从开始关闭到完全关闭
  所需时间 [ms]；未配置时为 0
- `psdRandomRange`：PSD 开始动作延迟的随机波动范围（±毫秒）

## 其他插件接口：站台门状态

轨旁插件通过 `Urbalis888.Map.PsdInterface`（位于 `CASCO_Urbalis888_Map.dll`）向其他插件
提供当前玩家列车所在车站的站台门状态。其他插件引用该 DLL 后可直接读取：

| 属性 | 含义 |
| --- | --- |
| `HasPlatformDoors` | 当前车站是否配置站台门；虚拟车站为 `false` |
| `IsOpen` | 站台门是否处于打开状态 |
| `IsMoving` | 站台门是否正在执行打开或关闭动作（等待延迟期间为 `false`） |
| `TargetOpen` | 轨旁模拟的站台门目标状态 |
| `IsClosed` | 配置了站台门且已确认完全关闭 |
| `StatusUnknown` | 站台门状态尚未取得反馈 |
| `StationId` | 当前状态对应的车站 ID；没有车站时为 0 |

接口每个轨旁 Tick 更新；未加载轨旁插件或未创建场景时为安全默认值（无站台门、未打开）。
虚拟车站不输出 PSD 状态。该接口只读，外部插件不能反写轨旁站台门模拟状态。
站台门开始动作后直到完全关闭前 `IsOpen` 保持为 `true`；动作期间 `IsMoving` 为 `true`。
PSD 模拟由轨旁插件根据 BVE 车门状态统一控制：关门延迟从车门开始关闭时起算，
不会等到车门完全关好后才启动；若 BVE 车门状态不可用，则回退到原有的
`DoorOpen` 实际反馈逻辑。
**只有车辆停准在站台停车点（`StopAtPos` 且速度约为 0）时才进行站台门联动**：
车辆未停准/通过站台时，即使车门状态变化也不会触发 PSD 开或关；停车过程会同步门状态
边沿，避免停准瞬间误触发。
车载 DMI 的 M8“PSD 未关闭/未锁闭”图标（帧 2）由 `PsdOpen` 驱动：在关门延迟与关闭动作
时长内 `PsdOpen` 一直为 `true`，图标保持显示；只有延迟 + 关闭动作时长结束、PSD 完全关闭后
才置 `false` 并消失。轨旁日志在动作计划/进行/完成时输出 `PSD: ...` 行，便于核对。

## 其他插件接口：ATC 状态（重启 / 旁路）

车辆插件通过 `Urbalis888.Map.ObcuAtsMode` 向轨旁告知车载 ATC 状态，由
`UrbalisMapPlugin.AtsMode` / `SetAtsMode(ObcuAtsMode)` 写入：

| 值 | 含义 |
| --- | --- |
| `Normal` | 正常：轨旁照常识别本车并按 CBTC/BM 逻辑处理 |
| `Restarting` | ATC 重启中：轨旁强制按非 CBTC 车处理并重置识别 |
| `Bypass` | ATC 旁路（EUM）：轨旁强制按非 CBTC 车处理并重置识别 |

`AtsInactive` 为 `true`（即非 `Normal`）时：`HeadIdentified` / `TrainIdentified` 强制为
`false` 并重置移动授权；`CbtcSignalMode` 为 `false`（信号机按非 CBTC 方案点灯）；
`CanUpgradeToCBTC` / `CanUpgradeToBm` 为 `false`；跳站失效；TDT 按非 CBTC（完整压入站台
闭塞即点亮）逻辑触发；CBTC 移动授权截断至当前位置。车辆插件在重启/旁路期间忽略全部
968xx 信标，恢复为 `Normal` 后仍需重新定位（库内记忆站 96804/96805，其余经 2 个定位 FB）
并完成头部识别。相关状态切换写入轨旁日志 `AtsMode: ...`，`OBCU` 日志附带 `ats=` 字段。

## 时间输入校验与兜底

MAP 插件只校验 JSON 输入的 `routeOpenTime` / `departureTime` / `closeRequestTime`，
不读取 BVE 原始车站 CSV：

- 时间格式非法、超出当天范围时记录日志并按可用字段兜底：
  - 非法 `routeOpenTime`：用当日 `departureTime` 兜底；没有发车时间则为 0；
  - 非法 `departureTime`：用 `routeOpenTime` 兜底；都没有则为 0；
  - `routeOpenTime` 晚于 `departureTime`（且不是跨 0 点的合法顺序）：将 `routeOpenTime` 限制为 `departureTime`；
  - `closeRequestTime` 未配置或非法：按 `departureTime` 一致兜底；没有发车时间时为 0，车辆不显示请求关门。

车站时刻按当天的 `HH:mm:ss` 解析，跨 0 点的顺序（例如 `routeOpenTime=23:58:00`、
`departureTime=00:05:00`）按周期性时刻处理；车辆比较也使用跨 0 点安全的周期时间。

## 车辆插件 INI

ATB 有效显示范围和跳停图标显示范围均由 `UrbalisWayside.json` 设置；
ATB 有效状态的速度上限由车载 `UrbalisConfig.ini` 的 `[safety] atbvalidspeed`
（默认 25 km/h）设置。

## 其他

- 96801（主应答器）/ 96802（填充应答器）的 `Optional` 编码：
  - `section` 参数为相对闭塞索引 `1`（下一闭塞 = 该信号机所在闭塞），
    保证信号机、主/填充应答器、闭塞一一对应
  - `Optional`（BVE 的 sendData）为十进制整数：
    `停车点相对距离[m] * 100000 + 防护点相对距离[m]`
  - 停车点用于推荐速度计算，防护点用于紧急制动干预速度计算；两点可以不同
  - 地图文件中可用可读的表达式书写：
    ```text
    $bmPointBase = 100000;   # 十进制分隔基数，与插件 BmPointBase 一致
    $bmStopPoint = 970;      # 停车点绝对位置 [m]
    $bmProtectPoint = 1000;  # 防护点绝对位置 [m]
    $bmBeaconLocation = distance;
    $bmStopDistance = $bmStopPoint - $bmBeaconLocation;
    $bmProtectDistance = $bmProtectPoint - $bmBeaconLocation;
    Beacon.Put(96801, 1, $bmStopDistance * $bmPointBase + $bmProtectDistance);
    ```
  - 旧的绝对终点格式（`Optional <= 0xFFFF`）仍兼容
- 通信 BM 下信号开放时使用该信号机主应答器信息（若不存在则尝试填充应答器）；
  信号关闭时按信号机前安全距离停车、信号机位置防护。
- 通信 BM（设备能力 2、无线可用且无无线故障）可直接使用 Map 插件读取
  前方下个信号机的主应答器（96801）`SendData`，解码出停车点/防护点下发给车辆；
  车辆直接使用该数据延伸目标/防护曲线，不再依赖到下一信号机前刷主/填充应答器。
  Map 日志会输出 `BmMain: signal=..., beacon=..., sendData=..., stop=..., protect=...`。
- CBTC 追车进入已被前车占用的闭塞后再降级通信 BM：不授予向前的移动授权，
  按无授权显示处理（EB 干预速度 3 km/h、推荐速度 0，不显示无授权开门图标），
  不按超速处理，也不提示“越过信号机”；只有 BM 读到关闭信号机主应答器才按越过信号机处理。Map 日志输出
  `BmBlock: currentBlock=... occupied by preceding train, ...`。
- 进入 BM 时若尚未取得有效移动授权，不按超速/越过信号机处理：EB 干预速度显示
  3 km/h、推荐速度 0，但不显示“无 ATC 授权开门”图标。
- CBTC 与 BM 在初始无有效移动授权时显示形态一致（EB 3 km/h、推荐 0）；
  既有开门显示逻辑保持不变。
- 未定位或未识别时，扣车状态不会把初始无授权 EB 干预速度归零。
- CBTC 移动授权按前车车尾防护、扣车/防护点和 CBTC 区域边界计算，不再被固定闭塞
  信号机的原始红灯截断；固定闭塞信号机限制值单独保存在
  `SignalLimitedMovementAuthority`，只用于通信 BM 缺少主/填充应答器时的兜底。
  CBTC 模式下通信 BM 的主/填充应答器数据不参与移动授权计算。
- 通信 BM 在定位且完成识别后可直接原地升级 BM，不等待下一主/填充应答器；升级仍受近处信号机
升级保护限制。前方信号机实际显示禁止（含扣车站强制红灯）时，通信 BM 不能越过该信号机，
Map 日志输出 `BmSignal: nextSignal=..., displayedStop=true, stop=..., protect=...`。
- BM 的推荐速度按停车点计算，目标速度和紧急制动干预速度按防护点计算。
- IXL/BM 升级 CBTC 要求 CBTC 移动授权有效、终点在当前位置前方，且未被近处信号机升级保护阻止；
  不再额外要求进路开放或非通过站扣车状态。CBTC 移动授权
  随前车车尾防护连续变化，不会因为前车占用闭塞导致固定闭塞信号机红灯而停在
  通信 BM 的主应答器停车点。
- 主应答器（96801）每个信号机必须配置；填充应答器（96802）可以按列车制动性能选择性配置。
  填充应答器可以布置在前前个信号机；如果到目标信号机之间的中间闭塞未开放，车辆插件会
  拒绝应用该填充应答器更远的 MA，避免覆盖前面已有的移动授权。
- 无源 FB 应答器布置（校准、定位、信号接近、折返区、车站）见
  [BEACON_STANDARD.md](../BEACON_STANDARD.md)。
- 96803 用于无源 FB 应答器（校准、定位、信号接近、车站精确停车）；这些 FB 均参与
  车辆定位计数。测试线路使用 `Eurobalise_Blank/Eurobalise.x`，模型放在对应
  `Beacon.Put` 逻辑位置前 5m。
- 96828 / 96829 已删除；前车防护由轨旁直接读取 BVE 前车（`Scenario.Trains`）计算。
- 96804 / 96805 为记忆定位确认/快速初始化信标，详见 [BEACON_STANDARD.md](../BEACON_STANDARD.md)。

## CBTC 区域信号机表示与扣车站

- CBTC 区域内信号机统一使用以下信号索引：
  - `0`：禁止越过（红灯）
  - `1`：开放侧股
  - `2`：开放直股
  - 灭灯：`signalCancelIndex`
- BVE 的 `Section` 按计轴区段使用，区段起点不一定有信号机。插件不读取 `Signal`/`Structure`
  模型判断信号机，而是以 `Section.Begin` 中是否包含红灯索引 `0` 判断；两个信号机之间跨越多个
  计轴区段时，可在信号机区段配置多个 `0`，表示两信号机之间尚未完全出清。
- 没有信号机的计轴区段不参与固定闭塞红灯、进路开放、BM 信号机限制和升级信号保护判断，
  但仍参与闭塞占用与列车识别。小于 `minTrainLength` 且位于 CBTC 区域外的计轴区段不用于列车识别。
- 信号机红灯范围覆盖前行列车完整车长（车尾到车头）经过的所有闭塞，不只看车尾所在闭塞。
- 标准输入/输出：`0` 禁止，`1` 开放侧股，`2` 开放直股；旧地图中其它未规范化开放索引仅作为兼容按直股处理。
- `1`（开放侧股）与 `2`（开放直股）是平行关系，没有“直股高于侧股”的优先级；
  方案逻辑不会把侧股自动升级成直股；显示侧股还是直股直接取决于地图作者写入的
  `Section.Begin` / 信号值，不保存历史显示。
- 地图的 `Signal.csv` 应按 0=红灯、1=侧股开放、2=直股开放 定义对应信号显示；
  测试线路的 `Signal.csv` 新增了 6 号信号类型作为规范显示。
- 扣车站（存在 `routeOpenTime` 的车站）的信号机在点亮状态下强制显示 `0`（红灯）；
  灭灯状态下保持灭灯。
- `Lit` 方案下，CBTC 移动授权终点跨过信号机时，即使下一闭塞有车占用、原始信号为红灯，
  也应把轨旁信号机升级为开放显示（直股 `2` / 侧股 `1`），保持与车载授权一致。
- `Lit` 方案下，站台门开启时对应车站出站信号机强制显示红灯（与 BM 模式下
  站台门占用闭塞的效果一致），站台门关闭后再按 CBTC 移动授权恢复显示。
- 车门/站台门开启或扣车时，CBTC 移动授权回撤到当前站出站信号机前；
  该 MA 回撤与 `signalLightingScheme` 无关，所有点灯方案均适用；
  初始未定位/未识别状态本身不触发该回撤。
  IXL 升级 BM/CBTC 时，若 CBTC 移动授权恰好在近处信号机前（安全距离或信号机位置），
  且列车距该信号机不超过 `signalApproachDistance`，则暂缓升级并保留 IXL，直到授权越过该信号机。
- `LitSpecial` 方案下，CBTC 信号机特殊灯位控制范围不超过前方最近列车的车尾；
  位于前行列车车长范围内并被占用的信号机按红灯处理。
- 特殊常点灯位置（如 CBTC 区域边界的首架信号机、终端阻挡信号机）可通过
  `alwaysLitZones` 指定。
- 配置了 `routeBlockZones` 时，区段内信号机强制始终点亮，并按固定闭塞占用显示：红/开放
  由前方闭塞是否被其他列车占用决定；该规则优先于点灯方案，扣车/站台门强制红灯仍适用。
  信号机归属按闭区间 `[start, end]` 判断（位于区域末端 `end` 的信号机如 1000m 也按进路
  闭塞始终点亮并保护其前方固定闭塞）；车头位置与识别区段排除使用半开区间 `[start, end)`，
  `end` 处的区段可作为正常识别入口。进路闭塞区内不布置 BM 信标（96801/96802）。

## TDT（车站倒计时器）

- TDT 状态和贴图更新均由 MAP 插件处理。
- TDT 在 `Structures.csv` 中只有一种结构模型：结构键 `TDT`，
  模型文件 `.x` 中的贴图文件名为 `TDT.png`；在车站站台用
  `Structure['TDT'].Put(...)` 放置。所有 TDT 结构实例共享这张动态贴图。
- [配套 TDT 模型](../Samples/Signals/README.md)使用 64 × 32 逻辑点阵。512 × 256 贴图的中央区域显示数字，透明边缘用于光晕。原有 64 × 32 贴图仍可使用。
- 非 CBTC 模式及虚拟站台：列车车头、车尾完整压入站台所在闭塞分区后点亮；
  CBTC 模式实体站台：等待车门打开后点亮；列车越过该站出站信号机后熄灭。测试线路中各站出站信号机统一布置在
  TDT（车站停车点）后 25m。
- CBTC 虚拟站台：TDT 点亮后仍需在停车点停稳（速度≈0）才更新 DMI 下一站和发车时间、
  显示 DEP 离站倒计时并允许 M6“允许发车”（扣车期间显示等待，扣车结束到计划发车时间后显示
  允许发车）；起步离开停车点后顶部发车时间与 DEP 隐藏。停车点恰在闭塞边界时，按站台所在的
  上一闭塞判断列车完整压入；出站瞬间下一站不会回撤到刚驶出的车站。
- 站台显示绿色倒计时，固定 3 位、空位补 0（例如 `060`），到点显示绿色 `000`，满一秒起红色正计时，扣车显示红色 `H`。
- `TdtText` 仍返回三位数字、`H` 或空串；屏幕固定显示 3 位，空位补 0。计时上限为 `999`。
