# 特快列车追击战可玩首版

范围为 [#527](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/527)，对应 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 10 项。首轮取证基线为 `6352d39b2`。[#459](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/459) 汇总多个普通及剧情副本机制。已合入的 [PR #465](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/465) 负责根特北门载具。

## 玩家路径与证据

Nexon 在 2014 年「大转移」公告中确认海上列车新增特快列车追击战。当年的现场试玩记录见自动卷轴快艇与障碍物，玩家实录说明沉船后仍可登车打 Boss，追车完成可获得短期增益。PVF 的两条目的地用于本服首版。历史攻略里的掉率、经验和 APC 分歧按历史版本保留。 [Nexon 公告](https://jp.nexon.com/news/130993?device=pc) · [GAME Watch 现场试玩](https://game.watch.impress.co.jp/docs/news/657539.html) · [2014 玩家实录](https://jingyan.baidu.com/article/fec7a1e5135b571190b4e709.html)

| 环节 | 来源与结论 |
|---|---|
| 入口与资格 | **ContentStatic / Confirmed**。dev PVF `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。海上列车 `worldmap/lufthafen.wdm` 的进行中行同时出现 DGN2006、任务 12687 和循环 DGN8002。两版最低等级 68，禁止练习。任务 12687 由 NPC65 提供，前置 2304，类型为支线猎杀，内容指向 DGN2006，奖励 7772×1。任务如何影响选图需实机确认。现行 `etc/circledungeoninfo.etc` 未登记 DGN8002，主线从该表校验 [CMD 0x0308 循环副本配对](../../../protocol/patterns/flow-cycle-dungeon.md)。需找到实际开放的历史期次、其他普通／任务入口或合法循环配对，才能在该路径复现。 |
| 开场与参与者 | **ContentStatic / ClientStatic**。两版起始格各有多张开场候选图，17073／36298 是分别含追车对象 39721 的样本。脚本声明开场禁复活币。客户端报告由本地队长槽位条件放行，统计八个席位中的合格角色对象。谓词确切含义、掉线或阵亡怎样反映到各客户端仍待实机。见 [0x026D 静态记录](../../../protocol/game/client-to-server/0x026D.md)。 |
| 结果与成败房 | **ContentStatic / Confirmed**。DGN 声明失败去 (1,0) 的 17074／36299，成功去 (6,0) 的 17079／36304。两种后房各有自己的演出对象，DGN 也声明一次强制复活。2026-12-11 的单人 A21 复测中，成功和失败均先请求 (1,0)，随后才分别报告 1 和 0。详见 [0x026D 实机接收记录](../../../protocol/game/client-to-server/0x026D.md)。 |
| 增益与奖励 | **ContentStatic / Confirmed**。`etc/gamemode/specialdungeonmodule.etc` 的 `[sea chase]` 配成功增益 51/52/53、失败为空。只有配置值，尚无 A21 发放对象、线序、叠加、复活和移除实证。两版 DGN 分别将 17080/17083、36305/36306 列为清图目标。小游戏本身独立掉落和金币变动未证实，普通结算与任务奖励有各自入口。见 [0x0270 金币物件观察](../../../protocol/game/client-to-server/0x0270.md)。 |

## 三方对照和主线边界

- **A21 / ClientStatic**。使用已登记的 20260922 RVA dump（SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，ImageBase `0x00400000`）复核结果发送、队长条件、换房调用和响应读取。单人 DGN2006 成败路径已有 **ClientVerified** 记录。原始双向帧仍待补录。
- **70Reference**。`Research/1995chen-dnf/other/等级补丁/70/df_game_r`（`CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`）窄查 ELF 符号、`.rodata` 与 `.strtab` 的 SeaChase／warp／强制复活标记未命中专用机制。用 legacy PVF reader 检查 `Script.20130704.pvf` 文件索引，未命中 SeaChase 路径。70 通用地图候选与方向规则见 [DungeonStructureRules](../../DungeonStructureRules.md)。这次查验仅排除可识别的同名线索。
- **ServerS4A21**。`5ea893b6` 的 `DungeonCommandParser` 读 i32，`SpecialDungeonMechanismApplicationService.ApplySeaChaseResult` 用零／非零挑选增益，在首次报告投影增益，`SpecialDungeonNotifier` 给报告者发 `01`，重复已完成事件补 ACK。通用离场计划消费已记录增益。未找到结果驱动成败房的转移分支，`TryApplyGentWarpOverride` 专用于根特潜入。旧单体 `25e6f0af` 有同类结果测试，仅供参照。A21 接收器会在成功信封后尝试读取一字节，上游单字节 ACK 与 JP 线级格式的关系待证。见[参照结果处理](https://gitgud.io/rewio/ServerS4A21/-/blob/1870c85860375f7232a022b6b1b98e78cf840e4f/Server/DfoServer/Network/Handlers/Dungeon/SpecialDungeonNotifier.cs#L232)。
- **CurrentImplementation**。主线复用普通、剧情与循环入场，以 `DungeonVisitDomainService`、`DungeonStructureRuleService`、`DungeonRunStore` 负责共享房间、疲劳、回访和清场。普通相邻路径可表达 (1,0)，(6,0) 非相邻，列车的多目的地传送未装入 layout。现有暗精灵遗迹 `Warps` 每个起点只容纳一个目的地。列车隐藏图显式绑定在 AA 格，普通候选不保留该格，Boss 房出口也会被普通规则拦下。增益已有 `DungeonBuffProjection` 和 `DungeonBuffDepartureParticipant`，当前无列车的效果记录或离场清理。

dev、release `E1F3A25C…` 和 upstream-ref `8FA275A3…` 均有 DGN8002 定义，三份 `etc/circledungeoninfo.etc` 均无 DGN8002 条目。

## 首版规则

- 入场沿用 DGN2006 普通和任务路径、等级、难度和疲劳。DGN8002 也冻结同一套局内规则，循环开放依然要求内容合法配对、区域开放任务和连接迷宫。现行档案没有开放该入口。
- 原生快艇由开场 MAP 加载。只接受当前局、当前代际的队长报告，开场须已加载，上报人数须在零到当前在局人数之间。开场等待 `0x026D`，零落近端失败房 `(1,0)`，正数跳到成功房 `(6,0)`。先到的 `0x002D` 不推进房间。匹配的重复报告只补回执，跨局陈旧帧和相反结果不改变已确定的分支。
- 转移、开场结果和倒地成员的一次性免费扶起在同一局事务提交。开场禁止用复活币和普通团灭回城，后房恢复普通战斗规则。复用 `START_MAP` 和生命状态通知同步在局成员。有效报告回执 `01 00` 的尾字节是本服占位，参照 A21 读取后丢弃的行为。
- 成功向每位在局成员投影 PVF `[success buff]` 中的 51（属性）和 52（速度），沿现有副本增益通知添加、离场移除。失败无开场增益。装备掉率 53、金币妖精的额外收益和小游戏资产奖励留待独立规则与实机确认。两条路线后续均可清最终 Boss，并沿用普通通关和任务奖励。
- 首版围绕快艇成败闭环。APC 生存、隐藏 Boss 房及其额外掉落仍属独立机制，已有清图目标声明作为内容证据保留。
- NPC 65 贝伦·博内哥特已静态摆放在鲁夫特悬空海港站台（城镇 9、区域 1），该站台同时放置普通地下城门。入口沿用客户端静态点位和原有任务投影，任务前置是 2304。源码不需要新增托管活动显隐或动态 NPC 点位。见 [城镇活动 NPC 显隐规范](../../TownEventNpcVisibility.md)。
- 12687 的 PVF 目标是 DGN2006 的 `hunt enemy` 被动对象 19000，计数 100。任务目标声明精确难度 0，DGN2006 只允许指定难度 1。服务端仅对该任务、目标和当前列车局兼容这对值，沿现有 `0x0021` 任务报告链路推进。领取 `7772×1` 沿既有任务完成事务和 `IItemDeliveryDomainService` 入包或溢出邮件。

## 自动验证

- 解决方案构建通过，零警告。使用同一 dev PVF，限定范围回归通过，Protocol 161 项、Application 95 项、Infrastructure 38 项。覆盖两版真实内容的布局和多人分房、队长校验、事务回滚、免费扶起和无额外复活币消耗，也复测了写入审计和共享传送解析。
- `SeaChaseTcpTests` 从 9:1 站台和普通选图进入 DGN2006，分别覆盖成功与失败各自直接上报、先请求近端房再上报。四条路径都检查实际落点、回执、重复报告、Boss 结算和离场，也检查成功发增益、失败无增益。可设置 `PVF_ARCHIVE_PATH` 指向以上 dev 档案，再运行 `dotnet test Server/tests/Dfo.Server.Host.Tests --filter FullyQualifiedName~SeaChaseTcpTests`。
- 成功用例给 12687 预置最后一点进度，验证城镇触发无效，在列车内通过 `0x0021` 归零，回城通过 `0x0022` 完成，最后从 SQLite `item_slots` 读到一份 7772。接任务、计数动画和组队路径仍需在 A21 实机核对。
- 全量 Protocol 的两项选角帧断言和全量 Application 的 33 项已有失败，用同一 dev PVF 在 `6352d39b2` 的独立导出树复现。Application 初跑另发现 `TryMoveBySeaChaseResult` 缺写入审计登记，已登记并纳入通过的 95 项复跑。
- 此轮仅使用自动夹具启动短期测试宿主，未启动 A21 客户端或接触玩家库。

## A21 实机验收

2026-12-11 在修正版 `cb8575bff` 上，用户以 86 级角色单人从海上列车站台普通选图进 DGN2006，确认沉船和完成快艇段的落点符合预期。宿主解码日志读回如下。

| 路径 | 服务端读回 |
|---|---|
| 沉船 | 开场 `17073`。序号 66 请求 `(1,0)`，序号 67 报告 0，随后进 `17074` 并完成加载。 |
| 完成快艇段 | 开场 `17140`。序号 205 请求 `(1,0)`，序号 206 报告 1，随后直达 `17079` 并完成加载。接着进入 Boss 房 `17080`，通关结算并回城。 |

## 实机复测步骤

1. 启用独立测试服后，使用当前 dev PVF 和 ClientStore 的 A21 `trace` 档。用 `clienthack-frame-capture.log` 抓双向帧。宿主为 `Dfo.Server.Protocol.Game.GameMapLoadingCommandHandler` 开启 Debug，采集 `Sea chase result connection=` 与 `Move map` 日志，并标记角色、队员席位、地图、局与测试时刻。
2. 在海上列车用 68 级以上角色正常点 DGN2006。第一次故意撞障碍沉船，预期登上近端车厢 17074。第二次完成快艇段，预期进 17079，并获得 51、52。各自从进入起点录到落到后续房、重新加载完成，保留 C→S `0x002D`、`0x026D`、`0x0270`，S→C 同号 CMD、NOTI `0x001D` 和增益通知 `0x01E8–0x01EA`。若换房失败，保留请求坐标与服务端拒绝原因。使用可运行参照环境时另录一对完整成败样本。
3. 以 NPC65 接任务 12687 后重做 DGN2006，检查可选图、过场与击杀进度。DGN8002 在可自然选到的版本或含合法副本／任务配对的测试档开放后复测，保存 `0x0308` 配对和实际地图。
4. 双人组队分别测两人成功、队员先倒而队长存活、队长先倒且队员存活，必要时加全灭。两端同时录包，核对谁提交、上报数量、目的房、强制复活对象和效果归属。
5. 完成两条路线的 Boss 清图，确认结果界面及普通结算。成功后分别走回城、放弃、退队和重进新局，核增益清除、费用及任务与背包。新增实帧标明采自候选服、原生日服或参照环境。
