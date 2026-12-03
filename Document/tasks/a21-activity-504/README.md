# A21 勇士酷跑（#504）

[#504](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/504) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 37 项。远端 `main` 核对基线为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。活动地图、规则资源、结果构包及国服兑换已对上。日服 A21 原生入口可达性、局次与发奖待取证，Issue 保持开放。

## A21 玩家路径与证据

| 环节 | 已确认 | 待确认 |
| --- | --- | --- |
| 活动入口 | **ContentStatic / Confirmed**。`event/runninggameevent.evt` 指向 DGN6001。`npc/npc.lst` 中 3081 和国服 20203 均声明 `[enter yundy run] 0`，分别挂商店 147 与 101214。**ClientStatic / Confirmed**。NPC 标签登记在 RVA `0x026366B3–0x026366E3`，DGN `yunDyRun Dungeon` 映射为类型 `0x27`（`0x026B4134–0x026B4171`）。 | 54 份 `worldmap/*.wdm` 无 DGN6001；211 份 `map/town/*.map` 无 NPC 3081 号。20203 仅在 `Underfoot_Event.map` 的 `[day attacked monster info]` 段命中，无证据表明该段提供可交互 NPC。现行日服菜单、激活消息、NPC 生成条件及首次上行待确认。 |
| 资格与地图 | **ContentStatic / Confirmed**。DGN6001 明示 Lv17、单人、不支持练习、零疲劳也可进入、不耗疲劳、经验倍率 0。五张地图 80000–80004 均在 DGN 声明为起点候选，也都有 `[running game map]` 标签。 | 起点如何选、是否有移图、账号次数何时检查和扣除、配额重置及拒绝回执。DGN6001 在账号次数配置中有记录，具体通知见 [余次候选](../../../protocol/game/server-to-client/NOTI-0x049A.md#504-勇士酷跑余次候选)。 |
| 局中进度 | **ContentStatic / Confirmed**。EVT 配置速度值 500、生命值 3，区分伤害对象 70712–70714、奖励对象 70711，以及限时状态或替换用的 70715、70716。**ClientStatic / High**。资源由客户端运行时加载，运行过程中存在分段上报。 | 开始计时的锚点、可见进度与各计数器的对应、碰撞或超时的终止条件、终点判定及服务器能独立核验的数据。未定位独立排行榜或多人匹配。 |
| 结束与结算 | **ClientStatic / Confirmed**。[`0x04B4`](../../../protocol/game/client-to-server/0x04B4.md#504-勇士酷跑结果上报) 有三个 13 字节分支，末次结果路径随后发送 `0x002A`。EVT 声明奖励物品 490003423。 | 到终点、最后一次碰撞、超时、主动退出各自的结果帧，哪一类有发放和发放数量，局内计数、客户端显示、服务端账本和邮件的对应。 |
| 兑换 | **ContentStatic / Confirmed**。490003423 是国服账号绑定活动材料，NPC 20203 的商店 101214 以该材料兑换 490003401–490003405。**CurrentImplementation**。现有商店内容解析可读取五项材料价格和两项日限；已有购买路径负责材料扣除和购买额度。 | 日服 A21 可达的商店、货单和购买回执。3081 的商店 147 使用另外一组货号，不能将 101214 的兑换配置当作日服配置。 |

dev PVF `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`、release `E1F3A25C93502708D499283CF7A6B8840EDB39C354CEB09CCB9E1133F3C123F2` 和上游客户端 PVF `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7` 都保留该 EVT、DGN 和入口角色的资源。这些 PVF 同时含地区资源。日服客户端静态取证使用 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`（`AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`），构包与入口相关指令与已登记的 full b1 样本对照一致。共享抓包索引、`ClientEvidence/traces` 的文本帧与仓内 `protocol/patterns/data/traces` 未定位可归因于本活动的原始帧或实机记录。`WireCaptured` 与 `ClientVerified` 均待建立。

## 参照与主线覆盖

- **70Reference。** `Research/1995chen-dnf@504b4a37` 的 `other/等级补丁/70/df_game_r`（`CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`）检索 `Yundy`、`RacingDungeon`、`race event`、`marathon` 和运行相关符号。只定位 `RacingDungeon.cpp` 及其静态初始化入口（VA `0x0826E8FC`），未发现本活动的入场、结果或领奖处理。台服 `Script.20130704.pvf` 用旧格式读取器核对，`dungeon.lst` 将 DGN3055 指向 `Event/Race/DNFRider.dgn`，无 YundyRun 注册。A21 PVF 的 `dungeon/event/race/` 还保存 DNFRider 和 KingsRuins 文件，但两者未出现在当前 `dungeon.lst`。这是 `race` 与 DGN6001 两套资源的可复核差异。
- **上游参照。** ServerS4A21 `5ea893b6056426d3e0167963d229a2a7efb7376c` 及 `Research/third-party-s4a21-v3.3/decompiled/DfoServer` 的两个协议枚举版本都有 Yundy 专用名字。按 `YUNDY_EVENT`、`YUNDY_DUNGEON_INCOUNT`、`YUNDY_RUN_GIVE_REWARD_UNIV`、DGN/资源名和 `RACING_DUNGEON` 检索协议分发、Game 领域与结算，Yundy 专用项仅见枚举。两者的 `RacingDungeonCurrentEnterCount` 与分组条目出现在角色初始化快照或日常挑战构包，没有找到关联 DGN6001 的业务链。协议方向和客户端登记的差异见 [结果上报](../../../protocol/game/client-to-server/0x04B4.md#504-勇士酷跑结果上报)与[余次候选](../../../protocol/game/server-to-client/NOTI-0x049A.md#504-勇士酷跑余次候选)。
- **CurrentImplementation。** `DungeonEntryRoutingDomainService` 无 DGN6001 专用分支，Game 没有接入 `0x04B4`。基础覆盖是 DGN 内容读取、专用商店数据的通用兑换能力以及通用离场。未找到已合入或候选的 #504 PR。[#98](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/98) 的本地提交 `f8bdc0e45` 记录通用竞速与海战候选，DGN6001 继续由 #504 单列。[#546](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/546) 的本地提交 `cbcb23cab` 调查 `0x0268`／`0x0225` 的通关用时榜及 DGN3524 候选，未关联 DGN6001。两项均开放，现有交付均为文档，没有已确认须集成到 #504 的实现。

## 实施边界

入口与可核验结算确定后，由酷跑玩法域持有一次运行的状态。若原生入口进入现有副本引擎，在入场路由选择专用 `DungeonRunMode`，由这局持有开始、进度与终态；若实际独立于选图和副本运行，再按原生房间生命周期决定归属。以服务器确认的局次与已接收分段决定是否接受结果，先确认消息字段及是否存在服务端独立进度来源。次数作用域明确后复用准入和次数机制；结算和发放在同一工作单元内保持一次性，实际投递渠道确认后复用物品交付服务。兑换继续走 NPC 商店的材料与限购规则。活动启用使用既有托管活动边界，入口的激活条件由样本确定。

本轮交付内容回归及协议取证。入场、分段结算和发奖均依赖尚未得到的原生行为证据。新增 `YundyRun_shop_resolves_fragment_costs_and_account_limits`，核对 NPC 20203 对应商店、材料费用及账号日限；`ADungeonDeclaringNoExperienceGetsNone` 核对 DGN6001 的零经验配置。两个测试在 dev 与 release PVF 上分别通过。扩大的 dev 商店测试在无本任务改动的基线上已有 `The_two_sampled_npcs_resolve_their_actual_shop_pages` 的赛丽亚货单断言失败。排除该项后，相关内容测试 9 项通过。协议 `check-acceptance.py` 的 4 项既有诊断与基线逐字一致，新增的相对链接及锚点已核对。

## 下一次实机取样

1. 按用户安排启用隔离 A21 trace 客户端和测试服务。记录客户端及 PVF 哈希、频道、账号/角色、服务器活动配置、实际入口的 NPC/按钮。准备 Lv16 与 Lv17 及以上角色，并预留第二个同账号角色用于判断次数作用域。若当前没有可开启的入口，先取得可运行的活动期次、原始启用样本或明确授权的恢复配置。采集可见入口即可作为首轮目标。
2. 从选角开始双向录原始帧，在 NPC 可见后点击入口。对照普通状态、资格不足、合格入场三个场景，记录 DGN ID、起图、入场请求和回执。关注 `0x000F`、NOTI `0x049A`，也要保留两者之外实际发生的帧。记录入场前后疲劳和次数。
3. 分别走到终点、耗尽生命、等待超时及主动回城。给首次拾取、第一次分段、结束界面和回城打时标，对齐 `0x04B4` 各字段、`0x002A`、界面计分、实际物品交付。若该配置会发邮件，采集附件、数量和领取帧；存档样本时记录是否有未领取状态。
4. 在同账号另一角色进场，测余次共享、拒绝行为和重登。查完成与主动提前退出的资产差异，并在隔离服验证重复结果只结算一次。最后从实际活动 NPC 兑换一项物品，核对货号、材料扣减、回执及重登库存。
