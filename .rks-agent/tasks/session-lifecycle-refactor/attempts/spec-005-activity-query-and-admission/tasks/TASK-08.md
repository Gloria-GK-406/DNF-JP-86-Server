# TASK-08 — Protocol 准入结构守护与收尾

## Task Unit Contract

- Revision: 1
- Outcome and references: 新增结构守护，拒绝 Protocol 生产代码为准入直接注入或调用占用 owner；以具名许可清单区分分派／路由、投影内容、owner 自身流程与非冲突前提。清理残留自拼查询；对因移动或删除而失效的现行文档语句做最小修正。Spec RQ-007、RQ-009，AC-005、AC-007；Plan T-007。
- Owned boundary: 新增守护测试（Protocol.Tests 或 Application.Tests 的结构测试目录）；残留的判定方小改动；`Document/` 中直接失效语句的最小修正（已知：`Document/PvpDuel.md` 中「组队一侧读 `IsSeated`」改为经组队准入；`Document/AntonRaidDesign.md:64` 仍链接已删除的 `PartyRunAdmission`；`Document/DungeonRunKinds.md` 关于「只问占位」的表述若与 Activities 不符则最小修正）。
- Required checks: 守护在 `Category=Unit` 中通过，含违规反例、许可用例、防空扫断言；Release 0 警告；全部 Unit 全绿；全量失败不超出基线。
- Dependencies: TASK-07
- Result review: required — 守护的判据若写得太宽会形同虚设，太窄会误拦合法用法，单靠它自己的测试看不出。

## Detailed Plan

依据：TASK-07 Result 的「保留的直接 owner 调用」表（许可清单起点）；TASK-05、TASK-06 Result 的保留清单；recheck §3.1（占用查询方法调用点归类）、§3.2（Protocol 注入占用 owner 的类型按用途分 A～D 组）；既有 `DungeonOwnerRoutingSourceTests` 与 `SameChannelSourceTests` 的写法。

- 判据（二选一或组合，由执行者按可靠性定）：源码扫描 Protocol 中占用判定方法的调用形状（`IsSeated(`、`FindSeated(`、`IsRecruitingMember(`、`HasOpenStore(`、`IsInTower(`、占位 `.Find(`），许可清单按文件钉住次数并写理由；或按构造参数类型扫描 Protocol 类型注入的占用 owner 接口，许可清单写用途。与 `DungeonOwnerRoutingSourceTests` 重叠部分不重复守护，在注释中说明分工。
- 反例：构造一份违规源码（或类型）被拒；许可用例通过；防空扫：扫描文件数大于阈值并包含已知文件。
- Required checks 另加：带 PVF 的 Protocol.Tests、Application.Tests、Networking.Tests 全量，失败身份与 `verification/baseline-failures.txt` 对照（前序单元未跑 Protocol／Networking 全量的部分在此补齐）。
- 完成提交上重新检索 AC-005 所列方法调用，整理「迁移／保留／不入表」清单供 spec-result。

## Result

- Outcome: done
- Changed（`App/` = `Server/src/Dfo.Server.Application/`，`Proto/` = `Server/src/Dfo.Server.Protocol/`；行号为当前工作区；未改任何生产代码）：
  - 新增 `Server/tests/Dfo.Server.Protocol.Tests/Game/ActivityAdmissionSourceTests.cs`（`Category=Unit`，6 例）。
  - 文档最小修正：`Document/PvpDuel.md`、`Document/AntonRaidDesign.md`、`Document/DungeonRunKinds.md`（见下）。
- 守护判据与许可清单：
  - **判据**：扫描 Protocol 生产源码（注释置空），识别三种形状，许可清单按（形状, 文件）钉住次数：
    - `OwnerQuery`：对 `IsSeated`、`FindSeated`、`IsRecruitingMember`、`HasOpenStore` 的成员访问，包括调用和方法组。这四个名字只由决斗房、攻坚、专家商店 owner 声明，不解析接收者。
    - `HolderLookup`：接收者以交易、摆摊（含查询接口）、街决斗邀请／对局 owner 类型声明，对其调用 `Find`。
    - `RunPresence`：接收者以 `IDungeonRun*DomainService` 声明，对 `Find(...)` 只做存在性判断（`is null`、`is not null`、`== null`、`!= null`、`is { }`、`is not { }`），也就是已删除的 `PartyRunAdmission` 的写法。读 run 状态（`?.RunId ==`、`is { Layout… }`）属于 run 自身流程或路由，不算。
  - **为什么不另扫注入**：注入的 owner 不被调用就不构成判定；计入的接收者本来就是源码中以 owner 类型注入的名字。若对 76 个注入文件逐一钉住，清单会随 run 内部流程频繁变动，守护形同噪声。这一点写在类注释中。
  - **已知缺口**（写在注释中）：先把 run 存进局部变量、再判空的写法扫不到。要覆盖它，就得把 run 自身命令里所有判空都列入清单。
  - **与 `DungeonOwnerRoutingSourceTests` 的分工**（写在类注释中）：占位登记 `IDungeonParticipationDomainService.Find` 与两塔的 `Find`／`IsInTower` 已由该守护逐处钉住，新守护不重复。新守护覆盖其余 owner：O4 run 存在性、O5 决斗席、O7 交易、O8／O9 街决斗、O10 摆摊、O11 专家商店、O12 攻坚招募。
  - **许可清单**（25 个文件、30 处，用途枚举 `Use` 分四类，每项写理由）：
    - 分派／路由（1 处）：`GameFinishQuestCommand`（受众）。
    - 投影内容（7 处）：`PvpTotalMatchCandidateProjection`×2、`DungeonCardSelectionProjection`、`DungeonClearCommandProjection`、`DungeonTownReturnProjection`、`GameGuardianAltarCommand`（回包中的祭坛状态）、`LevelUpTicketSlice`（只在 run 外发城镇状态帧）。
    - owner 自身流程（18 处）：`AntonRaidCommand`×2、`ExpertStoreSlice`（关店分派）、`PvpBattleCommands`×3、`PvpRoomCommands`、`GameMoveTradeItem`、`PeerTradeCommands`、`GameSetTradeStateCommandHandler`、`StreetAssaultBattleCommands`、`GamePartyTransitionCommandHandler.Stages`（离场，Q19）、`AntonRaidDeadlines`（攻坚成员离场）、`GameCardCommandHandler`×2、`GameUseRevivalCoinCommandHandler`、`GameGetItemCommandHandler.EpicLoot`、`LostLandCompletionCommands`。
    - 非冲突前提（4 处）：`PvpDailyHealthReport`（须在匹配对局中）、`GamePrivateStoreCommand`（Q16，店主须有在开的摊位）、`GameGuildVolunteerCommandHandler`（Q12，须在 run 中）、`TutorialLevelUpSlice`（Q18）。
  - **用例**：
    - 对当前代码通过（防空扫：扫描文件数 > 500，实为 947；包含 `PartyProtocolCommands.cs`、`PvpRoomCommands.cs`；解析出的接收者含 `runs`、`trades`）。
    - 许可用例：只含清单形状的合成文件通过。
    - 违规反例两组：一是在真实的 `PartyProtocolCommands.cs` 上加回 `PartyRunAdmission`，报 2 处 `RunPresence`；二是在未列入的文件中写出每种形状（入座、方法组 `raids.IsRecruitingMember`、`HasOpenStore`、交易／摆摊／对局 `Find`、run 的 `!= null`／`is { }`／`is not { }`），共报 10 处。
    - 钉住次数：清单文件多一处报「holds 2, pinned 1」，少一处报「holds 0, pinned 1」，加另一种形状报未列入。
    - 不误拦：注释、方法声明、读 run 状态、只取 run 不判空、占位登记查询、攻坚 `Find(channel, id)`、经准入服务询问，都不算违规。
  - **基线回测**：用同一判据扫描基线 `846304195` 的 Protocol，命中 `PartyProtocolCommands.cs` 15 处（Q1、Q3～Q6、`PartyRunAdmission`）、`.Stages.cs:383`（Q7）、`GameUseStackableCommand.cs:127`（Q15），都会被拒；Q8、Q11～Q14 由路由守护的 `ParticipationLookup` 拒绝。说明判据能拦住本 Spec 迁走的每一个协议判定点。
- 文档修正：
  - `Document/PvpDuel.md`：组队一侧由「读 `IsSeated`」改为「经组队准入 `IPartyAdmissionDomainService.SeatConflict` 询问决斗席」，并保留「发生在组队写入之外」的窗口说明（TASK-07：窗口未变）。
  - `Document/AntonRaidDesign.md:64`：去掉指向已删除 `PartyRunAdmission` 的失效链接，改为「组队命令经组队准入 `IPartyAdmissionDomainService` 询问招募成员，是否转入攻坚小队流程仍由攻坚实例决定」，链接到 Abstractions 契约。
  - `Document/DungeonRunKinds.md`「是否在副本中」：「只问 `IDungeonParticipationDomainService.Find`」改为「唯一来源是…」，并补一句：为准入拒绝而问时，经活动准入（或判定方所属领域服务）查表，三种占位活动只从这里读出。
  - 已检查、未改：
    - `Document/ProtocolCommands.md:54、89`（两塔只在定位器与清单中）仍成立。`:90`「占用登记的 `Find` 只出现在定位器」不准确（还有周常签到投影一处），但基线时就已不准确，不是本 Spec 造成，列入 Remaining。
    - `Document/CurrentCharacterFacts.md:20` 说物品场所问占位登记，仍成立（经 Activities 的占位读取器，或（d）分支直接读）。
    - `Document/ArchitectureBaseline.md:71` 的 C9 是基线快照（锚定 `e147abefe`），不改。
    - `Document/tasks/*` 是历史任务资料，不改。
  - 全仓检索 `PartyRunAdmission`、`PartyStandsInADungeon`：只剩新守护里的反例字符串。
- AC-005 检索清单（完成状态，Application＋Protocol；「迁移」= 已经由 Activities 回答，读取器是该种类的唯一读法；（a）～（d）为保留类别）：

  | 方法 | 位置 | 归类 |
  |---|---|---|
  | `IsInTower(` | `App/Activities/CharacterActivityReaders.cs:50、63` | 迁移（两塔座位读取器；魔塔只调 `IsInTower`） |
  | | `App/World/DungeonAdmissionDomainService.cs:283` | 保留（d）：P1 成员没有当前选中会话时 |
  | | `App/World/IllusionTower/IllusionTowerDomainService.cs:60、93`；`BossTower/BossTowerDomainService.cs:91` | 保留（c）：P3／P2、P4 本塔座位 |
  | | `Proto/Game/Party/TowerRunKind.cs:63、98`；`TowerPartyDeparture.cs:83` | 非准入：塔适配器转发、离场投影（路由守护许可） |
  | `HasOpenStore(` | `App/Activities/CharacterActivityReaders.cs:135、136` | 迁移（P5、P6、P7、P20、P21 已经由表回答） |
  | | `App/Sessions/SessionAdjacentEntryDomainService.cs:51` | 非准入：投影内容（入场状态） |
  | | `Proto/Game/ExpertJobs/ExpertStoreSlice.cs:130` | 保留：owner 自身流程（关店分派） |
  | `IsSeated(` | `App/Pvp/PvpRoomDomainService.Matchmaking.cs:141` | 保留（c）：P15 |
  | | （Q1、Q5、P10 已迁移，无调用） | — |
  | `FindSeated(` | `App/Activities/CharacterActivityReaders.cs:81` | 迁移（P9、P10、Q1、Q5、Q15） |
  | | `App/Pvp/PvpRoomDomainService.cs:120、356、409`；`Matchmaking.cs:125、203` | 保留（c）：P13、P14、P15 |
  | | `App/Pvp/PvpRoomDomainService.cs:558、830、980`；`PvpRoomDepartureParticipant.cs:53` | 非准入：房内操作取所在房间、离开 |
  | | `App/Pvp/PvpTotalMatchTeamDomainService.cs:74`；`PvpSkillEditPolicy.cs:27` | 不入表：P29 按是否在房选规则（分派） |
  | | `Proto/Game/PvpBattle/PvpBattleCommands.cs:123、139、184`；`PvpRoom/PvpRoomCommands.cs:163` | 保留：owner 自身流程 |
  | | `Proto/Game/PvpDailyMission/PvpDailyHealthReport.cs:95` | 不入表：非冲突前提（须在匹配对局中） |
  | | `Proto/Game/PvpTotalMatchTeam/PvpTotalMatchCandidateProjection.cs:39、62` | 非准入：投影内容 |
  | `IsRecruitingMember(` | `App/Activities/CharacterActivityReaders.cs:145` | 迁移（Q3、Q5～Q7 经 `IPartyAdmissionDomainService`） |
  | | `Proto/Game/AntonRaid/AntonRaidCommand.cs:104、145` | 保留：owner 自身流程（攻坚自身命令） |
  | 占位 `.Find(` | `App/Activities/CharacterActivityReaders.cs:34` | 迁移（P1～P5、P9、P19、P20、P22～P24、Q8、Q11～Q14 的占位种类唯一读法） |
  | | `App/World/DungeonAdmissionDomainService.cs:283`；`IllusionTower/IllusionTowerDomainService.cs:70`；`App/Characters/CharacterItemUseDomainService.cs:79` | 保留（d）：P1、P3 名单只有角色标识；物品场所只在角色没有当前选中会话时走直接分支 |
  | | `App/Characters/CharacterCurrentStateQueryDomainService.cs:67`；`App/Effects/ReplayStateDomainService.cs:173`；`Proto/Game/WeeklyAttendance/WeeklyAttendanceSlice.cs:146` | 非准入：投影内容 |
  | | `Proto/Game/Dungeons/DungeonLocator.cs:55` | 非准入：分派／路由 |
  | | 占位 owner、`DungeonRunStore.Entry`、塔 `TryClaim`／`Release` 内部 | owner 内部 |
  | run `.Find(` 用于拒绝 | `App/Activities/CharacterActivityReaders.cs:73` | 迁移（P1 镜像、P2、P4、P5、P25～P28、Q4） |
  | | `App/World/DungeonAdmissionDomainService.cs:57`；`GiantDragonDomainService.cs:33` | 保留（b）：安图恩换图豁免、巨龙重挑豁免 |
  | | `App/World/DungeonAdmissionDomainService.cs:284`；P27 七处：`AltarDungeonEngine.cs:50`、`GoldSilverHornDomainService.cs:41`、`SealedTreasureDomainService.cs:33`、`SouthernDaleDomainService.cs:42`、`HerasDungeonDomainService.cs:31`、`LostLandDungeonDomainService.cs:46`、`TournamentDungeonDomainService.cs:71` | 保留（d）：名单只有角色标识，且该角色没有当前选中会话时 |
  | | `App/World/IllusionTower/IllusionTowerDomainService.cs:35`、`BossTower/BossTowerDomainService.cs:44`（`InOrdinary`） | 非准入：塔事务提交时的不变量校验（不符则抛异常，不是拒绝请求） |
  | | `App/Raids/AntonRaidDomainService.Squads.cs:58`（`PlanSquadInvite`）、`:110`（`SquadIdle`） | 保留（c）：**原盘点 P／Q 之外**。攻坚在 Attacking／Break 阶段编组小队，出击中的成员（在 run 中）不能改编。这是攻坚对自身出击状态的检查；改走准入会让攻坚 owner 依赖含攻坚读取器的完整准入而成环，因此不迁 |
  | | `App/Guilds/GuildVolunteerDomainService.cs:121、131`；`Proto/Game/GuildVolunteers/GameGuildVolunteerCommandHandler.cs:41` | 不入表：Q12「须在 run 中」，比较 run 内状态 |
  | | `Proto/Game/TutorialLevelUp/TutorialLevelUpSlice.cs:138` | 不入表：Q18 |
  | | `Proto/Game/GamePartyTransitionCommandHandler.Stages.cs:470、485` | 不入表：Q19 离场流程 |
  | | 其余 run `Find`（Application 约 90 处、Protocol 约 80 处） | 非准入：run 内部流程、投影、路由。Protocol 中的存在性判断由新守护逐文件钉住 |
  | `trades.Find(` | `App/Activities/CharacterActivityReaders.cs:94` | 迁移（P9、P10） |
  | | `App/Trade/PlayerTradeDomainService.cs:73、79`（内部 `Find`）、`:166、183` | 保留（c）：P12 交易自身互斥与有效性 |
  | | `App/Trade/PlayerTradeDepartureParticipant.cs:16` | 非准入：离开 |
  | | `Proto/Game/MoveItemSpace/GameMoveTradeItem.cs:21`；`Party/PeerTradeCommands.cs:46`；`Trade/GameSetTradeStateCommandHandler.cs:26` | 保留：owner 自身流程 |
  | `privateStores.Find(`／`storeQuery.Find(` | `App/Activities/CharacterActivityReaders.cs:126`（`stalls.Find`） | 迁移（P7） |
  | | `App/PrivateStore/PrivateStoreDepartureParticipant.cs:21`（`query.Find`） | 非准入：离开 |
  | | `Proto/Game/PrivateStore/GamePrivateStoreCommand.cs:172` | 不入表：Q16（访问须有店主在开的摊位） |
  | 街决斗 `Find(`（补充） | `App/Activities/CharacterActivityReaders.cs:108、117` | 迁移（种类已有，现只被 owner 自身判定使用） |
  | | `App/Pvp/StreetAssaultBattleDomainService.cs:25`；`StreetAssaultInvitationDomainService.cs:34`（`active`） | 保留（c）：P11、P10 自身互斥 |
  | | `App/Pvp/StreetAssaultDepartureParticipants.cs:19、28、49`；`Proto/Game/StreetAssault/StreetAssaultBattleCommands.cs:66` | 非准入（离开）／owner 自身流程 |

  - `PartyRunAdmission` 不存在。没有发现漏迁的准入判定；唯一在原盘点之外的点是攻坚小队编组的 run 判定，归（c），理由见上表。
- Why：
  - **只扫调用形状、不扫注入**：理由见「守护判据」。
  - **按（形状, 文件）钉次数，不按成员钉**：守护要防的是「新增一处准入式询问」，按文件钉已经能抓住多一处、少一处。按成员钉会让方法重命名、拆分这类不改语义的重构也触发失败。按次数钉的写法与 `SameChannelSourceTests` 一致。
  - **run 存在性也算 `is { }`／`is not { }`**：拒绝可以写成 `is { }` 而不使用绑定变量，只列 `null` 比较会漏掉。代价是多列 10 处 run 内部流程，每处都有理由，且这些代码稳定。
  - **`OwnerQuery` 不解析接收者**：四个方法名只属于占用 owner，经别名或包装调用时也能拦住；要求 `.` 前缀，所以 owner 自身的方法声明不会被误认为调用。
- Checks：
  - `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告、0 错误。
  - `Category=Unit`：Pvf 37、Application 1590、Host 25、HttpApi 1、Infrastructure 23、Networking 28、Protocol 1155（较 TASK-07 多 6 例，即新守护）全部通过；Persistence 没有 Unit 用例。`DungeonOwnerRoutingSourceTests`、`CommandHandlerArchitectureTests`、`DependencyGraphArchitectureTests`、`RegistrationArchitectureTests`、`RequiredDependencyArchitectureTests` 都在其中通过。
  - `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf` 下 8 个测试工程全量，逐条比对 trx 中的完整名称（含参数）与 `verification/baseline-failures.txt`：

    | 工程 | 总数 | 失败 | 与基线对照 |
    |---|---|---|---|
    | Pvf.Tests | 83 | 0 | — |
    | Application.Tests | 8182（跳过 11） | 25 | 全部在基线中 |
    | Host.Tests | 334 | 3 | 全部在基线中 |
    | HttpApi.Tests | 146 | 0 | — |
    | Infrastructure.Tests | 1135（跳过 2） | 1 | 在基线中 |
    | Persistence.Tests | 561 | 4 | 全部在基线中 |
    | Protocol.Tests | 2860 | 27 | 全部在基线中（`PartyCommandHandlerTests`、`PvpRoomInviteTests` 等夹具类失败与基线相同） |
    | Networking.Tests | 284 | 第 1 次 19、第 2 次 18、第 3 次 20 | 每次各有 1～2 个基线外身份，见下 |

  - Networking 的基线外身份（均为时序问题，非本 Spec 行为变化）：
    - `EquipmentUpgradeWireTests.Lucky_tickets_settle_on_the_native_methods_and_keep_rejected_assets`：第 2、3 次全量失败。在**基线 `846304195` 的导出副本**上单独跑 6 次，失败 1 次，错误相同：等待单个回包的窗口里多了一个服务器公告通知 0x01F7。spec-002 的基线清单中曾记录它失败，spec-003 中又通过。因此它是既有的时序不稳定用例，只是不在本 Spec 的基线清单里。
    - `CeraShopRecipientWireTests.The_native_gift_query_replies_on_the_same_connection_with_only_the_query_result`：当前代码的 3 次全量中失败 2 次；单独跑 10 次全部通过；基线副本单独跑 10 次通过，基线副本跑 1 次全量也通过（失败 16 个，都在基线中）。错误是首个礼物查询 0x0088 的窗口里多了一个可接任务列表通知 0x0015。原因链（读代码推断）如下：
      1. 进入世界时，选角在线补票调用 `SouthernDaleDomainService.RefillOnlineTicketAsync`。
      2. 它发出领域事件 `SouthernDaleDailyRefillCompleted`。
      3. 订阅者经 `SouthernInventoryRefreshHandler` 异步推送 0x0015。
      4. 用例在 `EnterWorldAsync` 之后没有等这条通知到达，就开始断言单个回包。

      这个竞态在基线中就存在。本 Spec 只给 `SouthernDaleDomainService` 加了 `ICharacterActivityAdmission` 构造依赖：首次解析要多构造读取器，可能推迟补票通知，使它更常落进第一次查询的窗口。通知内容、是否发送以及礼物查询的结果都没有变（单独运行全部通过）。礼物查询、任务列表、补票路径的代码本 Spec 都没有改。
    - 基线清单中 `OutboundRealSocketTests.A_slow_reader…` 第 1 次全量通过，属于已知的时序不稳定用例。
  - 三项非 Unit 守护的失败内容与基线相同：未分类成员 8 个（`EntryService` 2 个、`PartyService` 两个利息接口各 3 个）、普查 14 个持有者、`CeraShopRuleService.cs:123`。
  - `python3 -B Tool/ProjectReferences/check.py`：通过（13 个生产项目、32 条直接引用）。
- Remaining：
  - **交控制器裁定**：`CeraShopRecipientWireTests` 在负载下出现的基线外失败，不满足 AC-010「全量失败身份是基线子集」的字面要求。
    - 根因是测试没有等待进入世界后的异步通知，本 Spec 只改变了时序。
    - 建议二选一：
      1. 把该用例与 `EquipmentUpgradeWireTests.Lucky_tickets…` 一并记为已知时序不稳定用例，写入 completion-evidence；
      2. 另开小改：在该用例进入世界后先等待补票通知，或断言时忽略非 0x0088 的通知。这需要改 Networking 表征测试，不在本单元边界内。
  - `Document/ProtocolCommands.md:90`「占用登记的 `Find` 只出现在定位器」：基线时就不准确（还有周常签到投影的许可项），建议在阶段 7 同步。新守护 `ActivityAdmissionSourceTests` 的说明，以及「新增合理用法时在清单登记理由」的提示，也建议在阶段 7 写入 `ProtocolCommands.md`「CMD 的边界」一节。
  - `Document/ArchitectureBaseline.md` 的 C9 行号已过时，它属于基线快照，留给偏离审查或基线更新处理。
  - spec-result 需要补充：
    - 攻坚小队编组 run 判定（`AntonRaidDomainService.Squads.cs:58、110`）是原盘点外的点，归（c）；
    - AC-005 清单可以直接使用上表。

## Quick Review

### Independent Quick Review R1

- 对象：TASK-08 Result（执行第 1 轮，合同 Revision 1，无修订）；HEAD `829c22586` 上的未提交改动：新增 `ActivityAdmissionSourceTests.cs`，修改 `PvpDuel.md`、`AntonRaidDesign.md`、`DungeonRunKinds.md`。
- 依据：reviewing-work 的 Task Unit、Code、Deliverable 准则；spec RQ-007、RQ-009、AC-005、AC-007；admission-recheck §3.1、§3.2；`Document/Architecture.md`（具名理由与违规反例）、`RefactorPreferences.md`、`DocumentationGuidelines.md`。
- 证据：
  - 只跑了 `ActivityAdmissionSourceTests`（Release，`--no-build`，dll 晚于源文件），6/6 通过。逐条命中输出与许可清单一致：25 个文件、30 处，四类用途的计数核对无误。
  - 逐行读了 30 处命中的上下文，理由属实：都是自身流程、投影、受众，或「须在活动中」的前提，没有发现因另一活动而拒绝的判定藏在许可里。
  - 复核了 `IsInTower`／`HasOpenStore`／`IsSeated`／`FindSeated`／`IsRecruitingMember`、`trades`／`storeQuery`／`stalls`／占位 `Find` 在 Application 与 Protocol 中的调用点，AC-005 表没有遗漏。未运行 Networking 测试和全量测试。

```yaml
kind: rks-review
verdict: approved
```

- 判断：
  - 守护能拦住本 Spec 迁走的协议判定形状：调用形状、owner 持有者的 `Find`、run 存在性判断。
  - 防空扫有三重：文件数、已知文件、接收者解析；每种形状的许可计数也会在判据失效时报错。
  - 反例齐全：在真实 `PartyProtocolCommands.cs` 上重新加入 `PartyRunAdmission`；对未列入文件逐种形状造反例；多一处、少一处、换一种形状都会报错。另有不误拦用例。
  - 与 `DungeonOwnerRoutingSourceTests` 的分工属实，后者钉住了 `ParticipationLookup` 与 `TowerLookup`。
  - 已知缺口是「先存局部变量、再判空」的写法扫不到。这个缺口已写在注释中；要覆盖它，就得把 run 内部所有判空列入清单，代价过高，可以接受。
  - 不扫注入、只扫调用的取舍，在类注释里有理由，符合同类源码守护的写法。
  - 三处文档只改了失效语句，表述与代码一致：组队请求、应答在写入前调用 `SeatConflict`，窗口说明仍成立；失效链接已改为指向 Abstractions 契约。
- 必改项：无。
- 建议项：
  1. `OwnerQuery` 可补上 `FindOwned`。它是专家商店 `HasOpenStore` 的同义读法，Protocol 中目前 0 处调用，加入不会增加许可项；不补的话，在注释的已知缺口里写明。
  2. 攻坚小队编组的 run 检查（`Squads.cs:58、110`）归入（c）可以接受：它检查的是攻坚自身小队是否在出击中，不是因另一活动而拒绝。但当前理由只写了「改走完整准入会成环」，而 RQ-008 本来允许用窄查询解决依赖环，所以这个理由不足以说明为什么不迁。spec-result 中的理由宜改为「攻坚对自身出击状态的互斥，（c）允许保留」，依赖环只作补充。
  3. `DungeonRunKinds.md:90` 的「三种占位活动只从这里读出」中，「这里」指代不清，「三种占位活动」在文档中也没有定义。宜直接写明「普通副本、幻影塔、魔塔三种占位，活动读取器只从占用登记读出」。
  4. `AntonRaidDesign.md:64` 新句子里「交给攻坚实例裁决」和「仍由攻坚实例决定」意思重复，可以合并成一句。
  5. 守护里的 `spec-005 RQ-009`、`Q12`／`Q16`／`Q18` 等编号，要读 `.rks-agent/` 才能理解；本 Spec 其他接口注释中也有同样的写法。建议在阶段 7 统一改成能独立读懂的表述，本单元不单独处理。
- 范围外说明：Networking 出现的基线外时序失败（`CeraShopRecipientWireTests`）已列入 Result 的 Remaining，交控制器裁定。本评审未复跑，也不作判断。

## 控制器处置（Networking 基线外失败）

- 复核：基线 `846304195` 导出副本跑 Networking 全量 3 次，`CeraShopRecipientWireTests.The_native_gift_query…` 0 次失败（连同执行者的 1 次共 0/4）；当前代码修正前 6 次中失败 3 次。`EquipmentUpgradeWireTests.Lucky_tickets…` 在基线 3 次中失败 1 次，属既有时序不稳定用例。
- 判断：Cera 用例的竞态在基线已存在，但本 Spec 让 `SouthernDaleDomainService` 注入完整准入，进入世界时在线补票首次解析它会连带构造全部活动 owner，推迟补票后的 0x0015 推送，使其更常落进礼物查询窗口。这是可避免的时序退化。
- 修正（本单元边界「残留的判定方小改动」内）：`SouthernDaleDomainService` 改用窄入口（`CharacterActivityReading`＋`OrdinaryRunActivityReader`，只包装它原本就问的 run 存储），符合修订后的 RQ-008。判定结果不变。
- 修正后复跑：Networking 全量 4 次，Cera 0/4；基线外失败只有第 1 次的 `EquipmentUpgradeWireTests.Lucky_tickets…`（基线同样出现）与 `PvpDuelWireTests.Ordinary_duel_relay_pairs…`（单独复跑 5/5 通过）；修正前第 2 次出现的 `BossTowerFrameIntegrationTests.Raw_move_loading_kill…` 单独复跑 5/5 通过。三者记为已知时序不稳定用例。Application、Protocol、Host `Category=Unit` 全绿；`AdmissionCharacterization`＋南部溪谷相关 97 例全过；Release 0 警告。
