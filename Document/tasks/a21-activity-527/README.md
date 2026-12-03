# 特快列车追击战取证与验收

范围为 [#527](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/527)，对应 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 10 项。核对基线为 `origin/main@6352d39b2`。[#459](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/459) 汇总多个普通及剧情副本机制。主线已包含 [PR #465](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/465) 的根特北门载具。旧本地分支 `task/a21-followup-459` 的 `b18d37352`、`d48a79d88` 同样属于载具交付。#527 当前无 GitHub 阻塞依赖。

## 玩家路径与证据

| 环节 | 来源与结论 |
|---|---|
| 入口与资格 | **ContentStatic / Confirmed**。dev PVF `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。海上列车 `worldmap/lufthafen.wdm` 的进行中行同时出现 DGN2006、任务 12687 和循环 DGN8002。两版最低等级 68，禁止练习。任务 12687 由 NPC65 提供，前置 2304，类型为支线猎杀，内容指向 DGN2006，奖励 7772×1。任务如何影响选图需实机确认。现行 `etc/circledungeoninfo.etc` 未登记 DGN8002，主线从该表校验 [CMD 0x0308 循环副本配对](../../../protocol/patterns/flow-cycle-dungeon.md)。需找到实际开放的历史期次、其他普通／任务入口或合法循环配对，才能在该路径复现。 |
| 开场与参与者 | **ContentStatic / ClientStatic**。两版开场图 17073／36298 的对象 39721 驱动追车。脚本声明开场禁复活币。客户端报告由本地队长槽位条件放行，统计八个席位中的合格角色对象。谓词确切含义、掉线或阵亡怎样反映到各客户端仍待实机。见 [0x026D 静态记录](../../../protocol/game/client-to-server/0x026D.md)。 |
| 结果与成败房 | **ContentStatic / Confirmed**。DGN 声明失败去 (1,0) 的 17074／36299，成功去 (6,0) 的 17079／36304。**ClientStatic / Confirmed**。失败路径向换房函数传显式 (1,0)，调用位置先于同一收尾函数的结果发送。成功房的原生请求或触发源待取证。到达两种后房时各有自己的演出对象，DGN 也声明一次强制复活。 |
| 增益与奖励 | **ContentStatic / Confirmed**。`etc/gamemode/specialdungeonmodule.etc` 的 `[sea chase]` 配成功增益 51/52/53、失败为空。只有配置值，尚无 A21 发放对象、线序、叠加、复活和移除实证。两版 DGN 分别将 17080/17083、36305/36306 列为清图目标。小游戏本身独立掉落和金币变动未证实，普通结算与任务奖励有各自入口。见 [0x0270 金币物件观察](../../../protocol/game/client-to-server/0x0270.md)。 |

## 三方对照和主线边界

- **A21 / ClientStatic**。使用已登记的 20260922 RVA dump（SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，ImageBase `0x00400000`）复核结果发送、队长条件、失败换房调用和响应读取。以 CMD 类型十进制 621 和十六进制标记检索仓库 trace 与 ClientEvidence 文本 trace，未定位对应追车样本，字节内恰含 026D 的其他类型帧不计入。因此 **WireCaptured / ClientVerified** 待补。
- **70Reference**。`Research/1995chen-dnf/other/等级补丁/70/df_game_r`（`CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`）窄查 ELF 符号、`.rodata` 与 `.strtab` 的 SeaChase／warp／强制复活标记未命中专用机制。用 legacy PVF reader 检查 `Script.20130704.pvf` 文件索引，未命中 SeaChase 路径。70 通用地图候选与方向规则见 [DungeonStructureRules](../../DungeonStructureRules.md)。这次查验仅排除可识别的同名线索。
- **ServerS4A21**。`5ea893b6` 的 `DungeonCommandParser` 读 i32，`SpecialDungeonMechanismApplicationService.ApplySeaChaseResult` 用零／非零挑选增益，在首次报告投影增益，`SpecialDungeonNotifier` 给报告者发 `01`，重复已完成事件补 ACK。通用离场计划消费已记录增益。未找到结果驱动成败房的转移分支，`TryApplyGentWarpOverride` 专用于根特潜入。旧单体 `25e6f0af` 有同类结果测试，仅供参照。A21 接收器会在成功信封后尝试读取一字节，上游单字节 ACK 与 JP 线级格式的关系待证。见[参照结果处理](https://gitgud.io/rewio/ServerS4A21/-/blob/1870c85860375f7232a022b6b1b98e78cf840e4f/Server/DfoServer/Network/Handlers/Dungeon/SpecialDungeonNotifier.cs#L232)。
- **CurrentImplementation**。主线复用普通、剧情与循环入场，以 `DungeonVisitDomainService`、`DungeonStructureRuleService`、`DungeonRunStore` 负责共享房间、疲劳、回访和清场。普通相邻路径可表达 (1,0)，(6,0) 非相邻，列车的多目的地传送未装入 layout。现有暗精灵遗迹 `Warps` 每个起点只容纳一个目的地。列车隐藏图显式绑定在 AA 格，普通候选不保留该格，Boss 房出口也会被普通规则拦下。增益已有 `DungeonBuffProjection` 和 `DungeonBuffDepartureParticipant`，当前无列车的效果记录或离场清理。

dev、release `E1F3A25C…` 和 upstream-ref `8FA275A3…` 均有 DGN8002 定义，三份 `etc/circledungeoninfo.etc` 均无 DGN8002 条目。

## 本地实施范围

单独接入现行 A21 的 `0x026D` 四字节正文解码，以连接、入站序号与报告值记录 Debug 事件，和已有换房日志按连接与序号关联。等待线级样本期间，报告只进入遥测，不授予增益、不决定目的房、不改玩家资产，也不生成推定 ACK。主线的入场、换房和结算继续按现有规则运行。相关自测验证接线和已知正文，实机才可以确认客户端上报顺序。

样本补齐后由 run 管理一次开场的分支状态，按精确会话、房间版本和队长规则收敛请求。由换房领域服务使用 PVF 冻结的候选路线，复用房间创建、多人投影、疲劳与换房通知。考虑失败分支的原生调用顺序，设计须处理结果报告抵达时队伍可能已经换房。待证实增益效果与对象后，在同一局状态上登记，由既有离场参与者按成员清除。隐藏房需要独立采样，避免把副本 Boss 房的普通离场规则全局放宽。

## 自动验证

- 使用同一 dev PVF，协议解码及注册、路由守护、两版真实 PVF 布局合计 44 项通过。布局用例验证起点、成败房候选、Boss 和清图目标。
- 全量 Protocol 测试 2865 通过、2 失败，Application 的地下城结构和实档测试 66 通过、1 失败。用 `git archive` 导出 `6352d39b2` 后在独立目录使用同 PVF 复现三项失败。分别为 `AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline` 第 13 帧摘要，`ApplicationProducedResult_EncodesTheCompleteStaticStream` 的 73／74 帧数，以及 `Clearing_a_quest_removes_it_from_the_offered_set` 的 42／30 数值。
- 自动验证未启动实机客户端或长期运行的游戏服务，未接触玩家库。

## 实机接手步骤

1. 等安排独立服务窗口后，使用当前 dev PVF、ClientStore 的 A21 `trace` 档和独立测试环境。用其 `clienthack-frame-capture.log` 抓双向帧。宿主 Debug 采集 `Sea chase result connection=` 与 `Move map` 日志，并标记角色、队员席位、地图、局与测试时刻。
2. 在海上列车用满足最低等级的角色正常点 DGN2006。先故意失败，再开新局完成追车。各自从进入起点录到落到后续房、重新加载完成，保留 C→S `0x002D`、`0x026D`、`0x0270`，S→C 同号 CMD、NOTI `0x001D` 和现有增益投影对应的 `0x01E8–0x01EA`。若换房失败，保留请求坐标与服务端拒绝原因。使用可运行参照环境时另录一对完整成败样本。
3. 以任务 12687 的 NPC/选图入口重做 DGN2006，检查是否改变可选图、过场及击杀进度。DGN8002 先找到能自然选到的版本或入口，若走循环则保存 `0x0308` 的实际副本／任务配对，再重做成败各一次。
4. 双人组队分别测两人成功、队员先倒而队长存活、队长先倒且队员存活，必要时加全灭。两端同时录包，核对谁提交、上报数量、目的房、强制复活对象和效果归属。
5. 完成各路线的实际后续清图，记录隐藏房触发和通关结算。成功后分别回城、放弃、退队和重进新局，核增益清除、费用及任务/背包对账。新增实帧应按原生日服或参照环境分别标明来源。
