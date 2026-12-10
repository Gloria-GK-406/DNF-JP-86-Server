# NOTI `0x027F` `EVENT_NPC_DYNAMIC_DISPLAY`

<!-- rks:machine:begin -->

> **本区由静态分析自动生成，重新运行会整体覆盖；请勿手工编辑。**
> 需要修正字段含义时改 `patterns/data/meanings/*.tsv`，需要修正布局请改提取器。
> 本区之外的一切内容属于人工区，重新生成不会触碰。

## 身份

| 项 | 值 | 来源 |
|---|---|---|
| Endpoint | Game | 帧协议基线 |
| Direction | Server → Client | 接收注册表普查 |
| Command 族 | `0x00`（NOTI） | 客户端两张注册表的分表证据 |
| Type | `0x027F` | 同上 |
| 名称 | `EVENT_NPC_DYNAMIC_DISPLAY` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x1891]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x004A2900` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

2026-12-04 隔离服实机验证了莫妮 `20180` 的显示、撤下和重新显示。A21 客户端在暗黑城赛丽亚房间 `2:0` 显示莫妮。用户确认停用后莫妮消失，重开后只出现一个。服务端使用 S4A21 v3.3 参照格式，首字节 `1` 为显示，`2` 为撤下，随后为带 i32 小端长度的 ASCII 放置定义。这次仅覆盖本服生成的莫妮放置与撤下。真实 PVF/TCP 回归核对了发送内容，历史官服原包仍待采集。[#501 隔离验证](../../../Document/tasks/a21-activity-501/README.md#莫妮入口与活动-npc-显隐方案)

**ClientVerified（#512，限定）。** 补全 NPC 索引后，dev PVF 中已有的梅林 `20158` 地图放置生效。叠加 `0x027F` 放置时，A21 用户在 `2:0` 看到两只梅林。单用静态点位时，用户在活动关闭状态仍见梅林并能点传送，服务端拒绝进入研究所。移除静态点位后，A21 用户确认初始停用时无梅林，在线开启后梅林出现，并用该入口完成引导与传送。在线撤下与重开覆盖于 TCP 回归。[圆桌入口梅林](../../../Document/tasks/a21-activity-512/README.md#入口梅林显隐)

## 财宝之城兑换（#532）

**ContentStatic / CurrentImplementation**。dev PVF 的 `20061` 壕罐有原生货单 `1231`，暗黑城活动广场 `2:2` 没有该 NPC 的静态点位。候选使用本服 GM 活动 `10532` 启停兑换，并沿用本协议的撤下、显示顺序。

**ClientVerified（在线撤下）**。2026-12-11，1123 在线时停用隔离服的 GM 活动 `10532`，用户确认广场上的壕罐消失。[财宝之城验收](../../../Document/tasks/a21-activity-532/user-test.md)

## 巨型南瓜活动广场（#520）

**ContentStatic / CurrentImplementation**。dev PVF 有 NPC `20108`、`20109` 资源，暗黑城活动广场 `2:2` 没有这两个静态点位。候选走既有在线撤下及摆放投影，活动 ID 为 `2289`，并在 `0x006C` 保留 PVF 对应的原生窗链接。真实 PVF 的 TCP 回归覆盖进广场和启停组帧，A21 客户端显示和点击待实机。[活动广场测试步骤](../../../Document/tasks/a21-activity-520/README.md#活动广场-npc)

## 三国英豪入口的动态 NPC 参照

**ClientStatic / Confirmed**。RVA `0x004A2967` 先读一字节模式，`0x004A296C–0x004A2987` 比较模式 2 并读取一段脚本文本，随后将文本交给解析路径（`0x004A2A22`）。这是动态 NPC 投影的客户端入口。

**UpstreamReference**。第三方 v3.3 的 `KronosNpcBodyBuilder.BuildAll` 在 2311 或 2312 开放时为指定房间投影 NPC `20137`。其编码为 `u8` 模式（1 显示、2 移除）加 `u32` 长度前缀的 ASCII 脚本文本。开关变化时 `NativeActivityScheduleNotifier` 更新活动表并重新投影。

**CurrentImplementation**。首版沿托管活动日历和城镇投影下发 NPC 20137。任一功能开放则发显示模式，两者均关闭且已配置时发移除模式。GM 开关及下发正文有自动验证，原生出现、菜单切换和移除仍待实机。见 [#528 实机步骤](../../../Document/tasks/a21-activity-528/user-test.md)。

## 黄金蛋罐子（#500）

**CurrentImplementation**。托管活动 `10500` 控制赛丽亚房间 `3018` 的放置和撤下。开启时按 `2 → 1` 重置位置，关闭时发送 `2`。GM 启停和正文已通过 Host 自动验证。**ClientVerified（限定）**。活动开放时，A21 实机在赛丽亚房间显示黄金蛋罐子，用户确认能打开兑换列表。 [实机记录](../../../Document/tasks/a21-activity-500/user-test.md#2026-12-06-实机记录)

## 幸运气球女孩

**CurrentImplementation（#514）。** 服务端按活动 2356 的状态在 PVF 标记为 `[gate]` 的赛丽亚房间显示或撤下气球女孩 `20175` 和糖霜蛋糕 `20176`。开放序列为模式 2、1，关闭序列为模式 2。目标房间两种区域图任一已有同一个静态点位时，不重复投影该 NPC。真实 `dev` PVF 的 TCP 回归核对暗黑城 `2:0` 和斯曼工业基地 `14:3` 选角和在线启停时的操作序列。游戏内显示与点击仍待 A21 验收。[#514 实机步骤](../../../Document/tasks/a21-activity-514/README.md#实机演练)

**ClientVerified（#514，寂静城 `22:0`）。** `0x027F` 在线下发后，用户仍看不到幸运气球女孩。
保持坐标与原生显示条件，在 PVF 地图直接放置气球女孩和糖霜蛋糕后，开启活动时两名均出现，停用时在同一房间立即消失，重开时两名均在原地恢复。
显隐由 `0x006C` 同步，服务端识别静态点位后不叠加 `0x027F`。
[对照与配套 PVF](../../../Document/tasks/a21-activity-514/README.md#寂静城显隐复测)

## 勇士酷跑川师兄（#504）

**ContentStatic / CurrentImplementation**。现有 PVF 提供 NPC 20203 与商店 101214。托管活动 2504 将川师兄投影到 PVF 标记为 `[gate]` 的赛丽亚房间，本服候选点位为 (570, 270)。同一区域的基础地图或任一变体已有静态点位时跳过动态摆放。隔离 TCP 核对暗黑城赛丽亚房间 `2:0` 原地启用发 `2 → 1`、停用只发 `2`、切回房间重显。实体渲染和原生入场点击待 A21 实机。[实机步骤](../../../Document/tasks/a21-activity-504/README.md#实机步骤)

## 萌萌鲨（#510）

**ClientVerified（#510，旧动态方案的负例）。** 1123 在寂静城赛丽亚房间 `22:0`。已开启活动的在线刷新中，Host 为同一连接编码了两条萌萌鲨 `20184` 的动态通知，客户端画面仍无该 NPC。当前方案保留 PVF 点位，通过 `0x006C` 同步活动身份 `2361`。[#510 显隐记录](../../../Document/tasks/a21-activity-510/implementation.md#萌萌鲨显隐)

## 待实机补全

**ContentStatic / CurrentImplementation（#531）。** 托管活动 `2531` 控制暗黑城活动广场 `2:2` 的 NPC `20076`，开放时发撤下、显示，关闭时只发撤下。开发 PVF 的目标地图没有该静态点位。**ClientVerified（限定）。** 2026-12-07 用户用仅显隐候选 PVF 确认活动开启时广场显示胶囊爸爸，在线停用后在当前区域消失，重新开启后原地出现一个。使用原生菜单的客户端待另测商店及许愿。[成长支援实机记录](../../../Document/tasks/a21-activity-531/README.md#暗黑城活动广场-npc)

**CurrentImplementation（#517）。** 众神之墓入口赫尔墨斯 `20091` 复用此投影，目标为暗黑城广场 `2:4`。候选 PVF 不在广场静态放置，厅内返程 NPC 保留。自动验证覆盖关闭只撤下与开放先撤后显，赫尔墨斯的实机渲染与点击待验证。[众神之墓实机步骤](../../../Document/tasks/a21-activity-517/README.md#赫尔墨斯显隐)

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->

## 哥特萝莉派对黑猫（#524）

CurrentImplementation。黑猫 `20079` 在暗黑城 NPC 广场 `2/4` 莱诺右侧由托管事件 `2256` 控制显示和撤下，交易使用同一活动及区域判定。候选 PVF 将大厅 `2/65` 的静态点位换成赛丽亚 `20078`，作为黑猫「区域移动」的目的地，并在 `region/minimap/arad.mm` 登记该 NPC 的传送区域和坐标。**ClientVerified（限定）**。A21 已显示广场黑猫和「区域移动」菜单。补齐小地图登记后实机确认成功进厅及返程。显隐的完整启停循环仍需实机，见[实机记录](../../../Document/tasks/a21-activity-524/README.md#实机入口复测和修订)。

## 幻影强化铁砧（#453）

**CurrentImplementation（#453，候选）。** 活动 `2453` 在暗黑城活动广场 `2:2` 控制铁砧 `367`，开放时先撤下再显示，关闭时只撤下。隔离 TCP 核对了进场、在线启停及重启用帧序。**ClientVerified（显隐）**。2026-12-08 用户在广场原地确认停用后铁砧消失、重新开启后只出现一个。现行点位按 [原生窗口站位要求](../client-to-server/0x02B0.md#待实机补全) 调整，菜单与窗口继续复测。[候选实机步骤](../../../Document/tasks/a21-activity-453/candidate.md#隔离演练)

**RuntimeObserved / CurrentImplementation。** A21 使用幻影瞬移药后，服务器记录已扣药并到达 `2:2 (2440,290)`，用户报告落地无铁砧。药剂传送投影原先漏掉步行切区已有的 `TownAreaEntered`。现在幻影瞬移和重发后的城镇重绘都在 `0x0017` 后经该触发刷新，TCP 核对了先撤后显且重发不重复扣药。

## 解密灵犬（#96）

**ContentStatic / CurrentImplementation。** A21 旧 PVF 缺少灵犬 3022 的房间静态位置。用户报告动态方案只在暗黑城显示。配套 PVF 为两套共用赛丽亚房间地图和两张有独立 NPC 列表的房间变体增加原生点位，保留 NPC 的 `[open visible event] 106`。服务端识别静态点位后跳过 `0x027F`，改由 `0x006C` 同步活动身份。[部署和验收](../../../Document/tasks/a21-activity-96/native.md#解密灵犬跨城镇显示)

## 猜数小游戏金刚 GO（#541）

**ContentStatic / CurrentImplementation。** dev PVF 的 NPC `20157` 声明显隐活动 `2359`，暗黑城活动广场 `2:2` 未放置该 NPC。启用 `GuessNumber:EnableTownNpc` 后，服务端在 `(650,208)` 开放时下发撤下、显示，关闭时只下发撤下。目标地图已有静态点位时不重复投影。客户端画面和原生菜单待 A21 验收。[规则与验收](../../../Document/tasks/a21-activity-541/evidence-and-acceptance.md#金刚-go-显隐)

## 宝石争夺战卡西（#515）

**ContentStatic / CurrentImplementation。** 卡西 `20208` 的候选配置随活动 `2380` 在暗黑城赛丽亚房间 `2:0` 刷新，关闭只发模式 2，开放发模式 2、1。配套 PVF 移除原有静态点位，`0x006C` 仍同步原生菜单需要的活动键。实际显示与交互等待 A21 实机。[#515 显隐与测试步骤](../../../Document/tasks/a21-activity-515/verification.md#卡西显隐)

## 泰拉遗迹竞速 NPC 207（#546）

**CurrentImplementation。** 现行 PVF 保留 NPC 207「异次元空间」及 DGN3524 的原生入场菜单。隔离服开启 `TerraRace:EnableTownNpc` 后，托管活动 139 控制赛丽亚房间点位。开启时先撤后摆，停用时仅撤下。选角入城、回城、切入房间和在线活动变更复用此协议的既有投影。**ClientVerified（入口）**。用户已从赛丽亚房间的原生菜单进入 DGN3524。[入口证据](../../../Document/tasks/a21-activity-546/evidence.md#入口-npc)

## 老虎机（#522）

**ContentStatic / CurrentImplementation。** dev PVF 的 NPC `20188` 声明显隐活动 `184`、动作 `[slot machine event chn] 1048` 和商店 `1232`。启用 `SlotMachine:EnableTownNpc` 后，服务器将候选点位 `(100,245)` 投影到 PVF 标记为 `[gate]` 的赛丽亚房间。任一地图变体已有静态点位时跳过动态投影。隔离 TCP 在暗黑城 `2:0` 核对在线启用先撤下再显示、停用只撤下。位置、客户端渲染及原生菜单待 A21 验收。 [实机步骤](../../../Document/tasks/a21-activity-522/README.md#1123-隔离服复测)

## A21 活动 NPC 与养成入口（#502）

**CurrentImplementation（本地候选）**。GM 活动 `60502` 配置后，赛丽亚房间的 3093 走公共活动 NPC 投影。关闭时发移除，开启时先移除再显示。活动期间用区域聊天 `!raise` 进入养成。隔离 TCP 已验登录、启用和停用帧，A21 客户端画面待测。 [测试入口](../../../Document/tasks/a21-activity-502/README.md#1123-测试环境)

**ClientStatic / Confirmed**。两份 A21 镜像的 handler 均在 RVA `0x004A2967` 消费一个 `u8`，将其与 2 比较，随后在 `0x004A2987` 调用 DSTR helper `0x0234FCB0`，再处理动态 NPC 定义。

**第三方参照**。S4A21 商业端 v3.3 的 `AdventurerMakerEntrance` 对 NPC `3093` 写入地图/NPC 脚本，使用 `1/2` 作显示／隐藏，通过 `KronosNpcBodyBuilder` 投影到本号。两份 PVF 均有该 NPC 与活动镇 `29`。NPC 投影在日服 A21 的启停与进出房间线序、状态字节、坐标及和通用 [NOTI 0x006C](NOTI-0x006C.md) 活动表的关系仍待原生样本。[入口和验证](../../../Document/tasks/a21-activity-502/README.md)

## 钓鱼池塘（#95）

**ContentStatic / CurrentImplementation。** dev PVF 的池塘 NPC 20205 声明显隐事件 2155。隔离服开启 `Fishing:EnableTownNpc` 后，GM 活动 60095 控制暗黑城活动广场 `2:2` 的候选点位 `(2050,240)`。隔离 TCP 核对关闭只撤下、开放先撤后摆、离开不重发与重进再次投影，并校验 [NOTI 0x006C](NOTI-0x006C.md) 的 2155 开关。原生模式同时摆放钓鱼精灵 20204（候选坐标 1940,240），为制饵窗口和商店提供入口。真实客户端渲染与点击结果仍待验收。见 [#95 原生实机步骤](../../../Document/tasks/a21-activity-95/native-ui.md#1123-原生隔离服)。
