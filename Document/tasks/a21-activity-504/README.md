# A21 勇士酷跑首版（#504）

[#504](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/504) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 37 项。首版使用当前 A21 的 DGN6001 赛道，支持从城镇进场、提交进度、结算、回城和兑换碎片。取证以 main `6352d39b2` 为基线，提审基线为 `058263bfc`。用户已完成隔离实机测试并同意合入首版。

## 候选规则与配置

2016 年韩服官方实录与同期玩家实录记录了赛丽亚房间入口、自动前进和二段跳。韩服实录记载每日三次。国服同期玩家记录了三次入场、自动前进、拾取、碰撞与商店。首版选择 DGN6001 的单人玩法，末次上报的 `50` 来自 A21 静态。奖励与入口是本服候选配置，地区和期次验收仍以 A21 实机为准。[韩服官方实录](https://www.youtube.com/watch?v=u3Xg9VL9Obs) · [韩服同期玩家实录](https://goldloadreplay.tistory.com/204) · [国服同期玩家实录](https://jingyan.baidu.com/article/4d58d5410ee1ee9dd4e9c09f.html)

| 环节 | 本地候选 |
| --- | --- |
| NPC 与进场 | 托管活动 2504 开放时，在赛丽亚房间动态摆放川师兄 20203。本服候选坐标为 (570, 270)。普通频道单人点击川师兄的「入场」走现有定向选图。客户端先检查 `0x006C` 中的事件 270 和 `0x049A` 的账号余次。最低 Lv17，允许客户端原生请求难度字节 0，赛道选择用 PVF 难度值 1，从 80000–80004 抽取。每账号每日默认 3 次，进场成功记次。附近聊天 `!yundyrun` 也可用于同一场景。 |
| 赛道 | 加载完成时开始服务器计时。自动跑、跳跃、碰撞、三点生命及画面由客户端原有地图与 EVT 驱动。服务端接收原生 `0x04B4` 分段并累计，保留该局状态。 |
| 结算 | 末次 `0x04B4` 表示本局结果。拾取奖励取上报数量、已接收分段加最终余量和配置上限三者的最小值。末次字段 `50` 用作候选完赛标记，加载至少 5 秒后可得完赛奖励。默认 60 秒结果窗口，加 15 秒等待结尾动画和传输。超出窗口及主动退出均无奖励。服务端按局只结算一次，回城沿用 `0x002A`。 |
| 奖励与兑换 | 奖励开启时，策划书碎片 `490003423` 在结算时经统一物品投递服务入账，装不下的部分寄邮件保留 15 天。服务端在发出回城帧后用通用背包更新发送本次变动槽位。结算后断线，重登时照常读取已入账的库存。活动开放期间可在赛丽亚房间通过川师兄的商店 101214 兑换，或在该房间输入 `!yundyrun exchange N`。1–5 对应货号 490003401–490003405，扣除 150、20、30、10、5 枚碎片，并遵守现有账号购买日限。 |

`YundyRun:Enabled` 和 `YundyRun:GrantRewards` 默认关闭。部署启用后，由 GM 活动 2504 的有效期和开关控制 NPC、入场及兑换。2504 是本服管理编号。可配置 `DailyEntries`（默认 3，范围 1–20）、`LimitSeconds`（默认 60，范围 10–300）、`MaxPickups`（默认 240，范围 1–999）、`FinishBonus`（默认 50，范围 0–200）。已开跑的局使用入场时固定的发奖参数。同账号角色共用 `event_consumed_runs` 的入场额度，成功入场时提交，随全服日切刷新（默认北京时间 06:00）。物品、溢出邮件和结果状态在同一工作单元提交。[结果上报](../../../protocol/game/client-to-server/0x04B4.md#504-勇士酷跑结果上报) · [NPC 显隐](../../../protocol/game/server-to-client/NOTI-0x027F.md#勇士酷跑川师兄504)

## 实机步骤

1. 用本机 `isolated-labs/a21-504/Client-504/DfoLauncherLocal.exe` 登录隔离账号 `1123`，选 86 级角色 `1123`。隔离入口端口 50480，GM 端口 50481。账号口令在工作树的 `artifacts/a21-activity-504/live/test-login.md`。
2. 在暗黑城赛丽亚房间核对川师兄。保持角色在原地，从 GM 活动页停用、再启用 2504，核对消失及重新出现后的数量。点击川师兄检查普通商店，并记录原生酷跑菜单点击结果和 trace。
3. 单人从川师兄菜单点击「入场」。记录能否载入赛道以及 HUD、自动前进、二段跳、碰撞与疲劳。跑至终点后核对回城、背包碎片增量，以及客户端是否显示原生获得提示。满包时在邮件里领取溢出的碎片。
4. 回赛丽亚房间兑换最便宜一档，核对扣 5 枚、获得货号 490003405，重登后检查资产。原生商店交互若需要复测，可用 `!yundyrun exchange 5` 确认同一交易路径。剩余次数可测碰撞耗尽或主动回城。

2026-12-08 实机核对：1123 从川师兄菜单进入 DGN6001，服务端记录 09:10:16 创建单人局、起图 80000，09:10:19 完成加载，09:10:44 完成奖励写入并回城。角色材料槽 170 持有 67 枚策划书碎片，邮箱没有本次碎片附件。用户当局未见带物品名的获得提示。使用回城后通用背包更新的版本复测时，服务端记录第二局进入 80001、09:36:28 回城，09:37:07 从川师兄商店兑换一件 490003401。结合兑换成本 150 枚和结余 48 枚，复测局入账 131 枚，两局均无碎片附件。用户确认可以合并。复测未单独记录客户端是否弹出原生获得提示。

调整帧序后的隔离 TCP 回归在 dev 与 release PVF 上各通过 3 项。测试确认碎片在回城前已入账、回城后只更新一次背包，重复结算不增加数量，满包时碎片进入邮件。地下城选择、入场、队伍离场和回城协议回归 169 项通过。

## 自动验证

本轮在 dev 与 release PVF 上的隔离 TCP 核对赛丽亚房间原地启停、切区重显、关闭或离区时拒绝兑换。跑通进场、结算、背包刷新、重放防重、满包溢出邮件、回城及商店下单。日次数、跨日、低等级、主动退出和超时同样有回归。地下城入口协议回归 151 项通过，托管活动录制、类型清单和 Host 架构共 40 项通过。普通赛丽亚商店的 PVF 样本断言在未修改的主线同样失败。

实机隔离库由测试快照迁移，保留角色与账号资产。启动器登录网关和 1123 的选角响应经 TCP 验证，实机操作结果见上节。

## A21 内容与原生证据

| 环节 | 已确认 | 待确认 |
| --- | --- | --- |
| 活动入口 | **ContentStatic / Confirmed**。`event/runninggameevent.evt` 指向 DGN6001。`npc/npc.lst` 中 3081 和国服 20203 均声明 `[enter yundy run] 0`，分别挂商店 147 与 101214。**ClientStatic / Confirmed**。NPC 标签登记在 RVA `0x026366B3–0x026366E3`，DGN `yunDyRun Dungeon` 映射为类型 `0x27`（`0x026B4134–0x026B4171`）。 | 54 份 `worldmap/*.wdm` 无 DGN6001；211 份 `map/town/*.map` 无 NPC 3081 号。20203 仅在 `Underfoot_Event.map` 的 `[day attacked monster info]` 段命中，无证据表明该段提供可交互 NPC。现行日服菜单、激活消息、NPC 生成条件及首次上行待确认。 |
| 资格与地图 | **ContentStatic / Confirmed**。DGN6001 明示 Lv17、单人、不支持练习、零疲劳也可进入、不耗疲劳、经验倍率 0。五张地图 80000–80004 均在 DGN 声明为起点候选，也都有 `[running game map]` 标签。 | 起点如何选、是否有移图、账号次数何时检查和扣除、配额重置及拒绝回执。DGN6001 在账号次数配置中有记录，具体通知见 [余次候选](../../../protocol/game/server-to-client/NOTI-0x049A.md#504-勇士酷跑余次候选)。 |
| 局中进度 | **ContentStatic / Confirmed**。EVT 配置速度值 500、生命值 3，区分伤害对象 70712–70714、奖励对象 70711，以及限时状态或替换用的 70715、70716。**ClientStatic / High**。资源由客户端运行时加载，运行过程中存在分段上报。 | 开始计时的锚点、可见进度与各计数器的对应、碰撞或超时的终止条件、终点判定及服务器能独立核验的数据。未定位独立排行榜或多人匹配。 |
| 结束与结算 | **ClientStatic / Confirmed**。[`0x04B4`](../../../protocol/game/client-to-server/0x04B4.md#504-勇士酷跑结果上报) 有三个 13 字节分支，末次结果路径随后发送 `0x002A`。EVT 声明奖励物品 490003423。 | 到终点、最后一次碰撞、超时、主动退出各自的结果帧，哪一类有发放和发放数量，局内计数、客户端显示、服务端账本和邮件的对应。 |
| 兑换 | **ContentStatic / Confirmed**。490003423 是国服账号绑定活动材料，NPC 20203 的商店 101214 以该材料兑换 490003401–490003405。**CurrentImplementation**。现有商店内容解析可读取五项材料价格和两项日限；已有购买路径负责材料扣除和购买额度。 | 日服 A21 可达的商店、货单和购买回执。3081 的商店 147 使用另外一组货号，不能将 101214 的兑换配置当作日服配置。 |

dev PVF `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`、release `E1F3A25C93502708D499283CF7A6B8840EDB39C354CEB09CCB9E1133F3C123F2` 和上游客户端 PVF `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7` 都保留该 EVT、DGN 和入口角色的资源。这些 PVF 同时含地区资源。日服客户端静态取证使用 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`（`AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`），构包与入口相关指令与已登记的 full b1 样本对照一致。前期在共享抓包索引、`ClientEvidence/traces` 与仓内 `protocol/patterns/data/traces` 未定位原服活动帧。当前候选的客户端实机覆盖见上节。

## 参照与主线覆盖

- **70Reference。** `Research/1995chen-dnf@504b4a37` 的 `other/等级补丁/70/df_game_r`（`CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`）检索 `Yundy`、`RacingDungeon`、`race event`、`marathon` 和运行相关符号。只定位 `RacingDungeon.cpp` 及其静态初始化入口（VA `0x0826E8FC`），未发现本活动的入场、结果或领奖处理。台服 `Script.20130704.pvf` 用旧格式读取器核对，`dungeon.lst` 将 DGN3055 指向 `Event/Race/DNFRider.dgn`，无 YundyRun 注册。A21 PVF 的 `dungeon/event/race/` 还保存 DNFRider 和 KingsRuins 文件，但两者未出现在当前 `dungeon.lst`。这是 `race` 与 DGN6001 两套资源的可复核差异。
- **上游参照。** ServerS4A21 `5ea893b6056426d3e0167963d229a2a7efb7376c` 及 `Research/third-party-s4a21-v3.3/decompiled/DfoServer` 的两个协议枚举版本都有 Yundy 专用名字。按 `YUNDY_EVENT`、`YUNDY_DUNGEON_INCOUNT`、`YUNDY_RUN_GIVE_REWARD_UNIV`、DGN/资源名和 `RACING_DUNGEON` 检索协议分发、Game 领域与结算，Yundy 专用项仅见枚举。两者的 `RacingDungeonCurrentEnterCount` 与分组条目出现在角色初始化快照或日常挑战构包，没有找到关联 DGN6001 的业务链。协议方向和客户端登记的差异见 [结果上报](../../../protocol/game/client-to-server/0x04B4.md#504-勇士酷跑结果上报)与[余次候选](../../../protocol/game/server-to-client/NOTI-0x049A.md#504-勇士酷跑余次候选)。
- **CurrentImplementation。** `DungeonEntryRoutingDomainService` 无 DGN6001 专用分支，Game 没有接入 `0x04B4`。该主线基线已覆盖 DGN 内容读取、商店数据解析及通用离场。未找到已合入或候选的 #504 PR。[#98](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/98) 的本地提交 `f8bdc0e45` 记录通用竞速与海战候选，DGN6001 继续由 #504 单列。[#546](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/546) 的本地提交 `cbcb23cab` 调查 `0x0268`／`0x0225` 的通关用时榜及 DGN3524 候选，未关联 DGN6001。两项均开放，现有交付均为文档，没有已确认须集成到 #504 的实现。
