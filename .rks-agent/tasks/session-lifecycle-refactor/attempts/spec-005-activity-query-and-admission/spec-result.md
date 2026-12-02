---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# Spec Result: 角色活动只读查询与集中准入表

## Delivered

- **Activities 领域**（`Server/src/Dfo.Server.Abstractions/Activities/`、`Server/src/Dfo.Server.Application/Activities/`）：
  - 16 种活动（`[Flags] CharacterActivity`）。每种由一个只读读取器从现有 owner 读出，读法只写在读取器中；魔塔座位只用 `IsInTower`，不调用有登记副作用的 `Find(session)`。
  - 按会话作键的 `ICharacterActivityQuery`／`ICharacterActivityAdmission`。当前会话限定只写一处（`CharacterActivityReading`：`sessions.Find(s.AccountId) == s`，否则无活动），旧代次查询不返回新会话的活动（单元测试锁定）。查询与读取器不持有状态。`ICharacterActivityQuery` 目前无生产调用方，供 5b 及之后改为只读活动存储时沿用。
  - 准入表 `ActivityAdmissionTable`：31 行「动作 → 按先后排列的冲突种类」，每行注明来源 P／Q（对照见下）。准入按行序逐个读取、命中即停，与原 `||` 短路问到的 owner 和次数一致。
  - 窄入口 `CharacterActivityReading.Conflict(action, session, readers…)`：只组合所需读取器，缺读取器或读取器重叠时按程序错误抛出。
  - 按角色入口 `CharacterActivityReading.ConflictOfCharacter(action, characterId, readers…)`：只接受按角色键的读取器（占位、两塔座位、普通 run、决斗席、摆摊），不做会话限定，供「手里只有角色标识」的判定点使用（保留类别 (d) 的统一落点）。
  - 组队准入 `IPartyAdmissionDomainService`（放在 `Activities`：队伍契约按 `PartyBoundaryArchitectureTests` 不得含会话身份；CMD 只能注入 `*DomainService`；它只依赖完整准入，没有 owner 依赖它）。
- **判定方迁移**：P1～P7、P9、P10、P19～P28 与 Q1、Q3～Q8、Q11～Q15 都在原检查位置经准入表回答，再映射为原拒绝码；协议 CMD 只做回包映射，`PartyRunAdmission`、`PartyStandsInADungeon` 已删除。Q11～Q15 的判定作为只读成员放在同一时点已被调用的领域服务上（虚弱、公会志愿、仓库整理、账号助战、物品使用效果）。
- **「在副本中」**：各拼法差别写成表中不同冲突集合（P1 占位＋幻影塔座位、镜像另问 run；P2 占位＋run；P3 只问塔模式；P4 run＋占位；P5 run＋占位＋按角色专家商店；P24 只问魔塔模式；P25～P28 只问 run；P9、P19、P20、P22、P23、Q8、Q11～Q14 只问占位）。三种占位种类的唯一来源是 `IDungeonParticipationDomainService`。
- **结构守护**：新增 `Server/tests/Dfo.Server.Protocol.Tests/Game/ActivityAdmissionSourceTests.cs`（Unit）：扫描 Protocol 源码中直接问占用 owner（`IsSeated`／`FindSeated`／`IsRecruitingMember`／`HasOpenStore`）、对交易／摆摊／街决斗 owner 调 `Find`、只判 run 是否存在三种形状；许可 25 个文件 30 处，分为分派／路由、投影内容、owner 自身流程、非冲突前提四类并写理由；含违规反例（在真实 `PartyProtocolCommands.cs` 加回 `PartyRunAdmission` 被拒）、许可用例、防空扫与按次数钉住。占位与塔查询仍由既有 `DungeonOwnerRoutingSourceTests` 钉住（已删去 5 个失效许可项）。已知缺口：先把 run 存进局部变量再判空的写法扫不到（注释写明）。
- **文档最小修正**：`Document/PvpDuel.md`（组队一侧经 `IPartyAdmissionDomainService.SeatConflict` 询问决斗席，窗口仍在写单元外）、`Document/AntonRaidDesign.md`（失效的 `PartyRunAdmission` 链接）、`Document/DungeonRunKinds.md`（占位为唯一来源，准入经活动准入查表）。

### 准入表 ↔ P／Q 对照

| 行 | 冲突（先后） | 来源 |
|---|---|---|
| DungeonEntry／RaidTransferEntry／MirrorEntry | 三种占位、幻影塔座位／幻影塔座位／普通 run | P1（豁免判定 (b) 留在 P1） |
| IllusionTowerEntry | 三种占位、普通 run | P2 |
| OrdinaryEntryReservation | 幻影塔占位、魔塔占位 | P3 |
| BossTowerEntry | 普通 run、三种占位 | P4 |
| GuardianAltarOpening | 普通 run、三种占位、专家商店（本角色） | P5 |
| PrivateStoreOpening | 专家商店（本会话） | P6 |
| ExpertStoreOpening | 摆摊、专家商店（本角色） | P7 |
| CareerChange | 三种占位、决斗席、交易（已接受） | P9 |
| StreetAssaultInvitation | 决斗席、交易（未接受）、交易（已接受） | P10 |
| ExpertJobGiveUp | 三种占位 | P19 |
| ExpertJobProduction／ExpertJobCraft | 三种占位／专家商店（本角色） | P20（学习与提取只问占位，故拆行） |
| ExpertMachineMaintenance | 专家商店（本会话） | P21 |
| TownItemAction | 三种占位 | P22 七处 |
| NpcShop | 三种占位 | P23 |
| ApcSummon | 魔塔占位 | P24 |
| GrowthCapsule／TeleportConsumable／RunKindEntry／GuardianAltarProgress | 普通 run | P25／P26／P27／P28 |
| PartyDuelSeat／PartyRaidRecruitment／PartyRun／PartyMemberRemoval | 决斗席／攻坚招募／普通 run／三种占位 | Q1、Q5／Q3、Q5、Q6、Q7／Q4、Q5／Q8 |
| StaminaRecovery／GuildVolunteerChange／CargoSort／AccountStrikerSelection | 三种占位 | Q11／Q12／Q13／Q14 |
| StackableItemUse | 练习房席 | Q15 |

不入表：P8（只查站位）、P17（不查活动，只要求真实队伍）、P18（无占用）、P11～P16（只有 owner 自身互斥，(c)）；Q2（站位前提）、Q9／Q10／Q17（委托 Application 判定方）、Q12 的「使用须在 run 中」、Q16（店主摊位）、Q18（须在 run 中）、Q19（离场流程）、P29（按入座选规则，分派）。

### 与原盘点（e147abefe）的差异

见 [admission-recheck.md](admission-recheck.md) §8。要点：清理单体已由会话离开编排取代（第 4 条后半、第 10 条一半不再成立）；交易与组队传送的同频道改调 `ISameChannelDomainService`；新增 P26～P29、Q18、Q19（基线已存在，原盘点漏列）；「在副本中」实际有九种拼法。

### 保留的直接 owner 调用

| 类别 | 位置 |
|---|---|
| (a) 本事务暂存预留 | P2 幻影塔 `Pending.OrdinaryEntries` |
| (b) 运行身份比较的豁免 | P1 安图恩换图（`runs.Find` 比较 run 身份）；P27 巨龙重挑豁免（run 已结算） |
| (c) owner 自身互斥 | P2／P3 幻影塔本塔座位、P4 魔塔本塔座位、两塔 `TryClaim`；P6 摊位已开；P7 `TryOpen`；P10 `active`；P11 对局；P12 交易；P13～P15 决斗房入座；P16 攻坚成员（`CanJoin` 按角色含留席）；攻坚小队编组的 run 检查（`AntonRaidDomainService.Squads.cs`，攻坚对自身出击状态的互斥） |
| (d) 只有角色标识 | 不再保留直接调用：P1 成员、P3 名单、P22 物品场所（对自己的判定，但接口只有 `CharacterId`）、P27 七个引擎统一改走 `ConflictOfCharacter`（完整结果评审 R1） |
| 非准入（分派、路由、离场、前提） | 逐处见 [tasks/TASK-07.md](tasks/TASK-07.md) Result「保留的直接 owner 调用」与 [tasks/TASK-08.md](tasks/TASK-08.md) Result「AC-005 检索清单」（后者成表于 R1 之前，其 (d) 行已由 R1 改为按角色入口） |

### 窄入口使用方与理由（AC-006）

- 依赖环（RQ-008 原情形）：P1 `DungeonAdmissionDomainService`、P2／P3 `IllusionTowerDomainService`、P4 `BossTowerDomainService`、P6 `PrivateStoreDomainService`、P10 `StreetAssaultInvitationDomainService`、P22 `CharacterItemUseDomainService`、P25 `GrowthCapsules`、P27 祭坛／金银角／比武大会、Q11 `WeaknessDomainService`（包装的是原协议判定所用的占位 owner）。
- 部分模块组合无法解析（修订后 RQ-008）：P19 `ExpertJobDomainService`、P20 `ExpertJobProductionOperations`、P7 `ExpertStoreGameplayDomainService`、P21 附魔店／分解机（`AchievementTitleBookTests` 只组合三个模块，完整准入会带入只在 Protocol 登记的掉落规则）。
- 不在 RQ-008 字面所列情形（如实记录）：
  - P27 南部溪谷：完整准入使进入世界时在线补票首次解析它就连带构造全部 owner，推迟补票后的 0x0015 推送，使 `CeraShopRecipientWireTests` 在负载下失败（修正前 3/6，基线 0/4）；改窄后 0/6。处置见 [tasks/TASK-08.md](tasks/TASK-08.md)「控制器处置」。
  - P27 封印宝藏、赫拉斯、失落之地：按角色入口只有窄入口形态（R1），原完整准入随之撤去。
- 其余判定方注入完整 `ICharacterActivityAdmission`。

### 11 处不对称（供根 SC-12 交用户裁定；全部保持现状）

| # | 现状 | 锁定用例（测试名前缀） |
|---|---|---|
| 1 | 真实队伍：专家商店开店、街决斗邀请、决斗房、匹配拒绝；摆摊、攻坚招募不拒（攻坚先退队）；守护祭坛要求虚拟队；公会／光环组队传送要求真实队伍 | `P6_A1`、`P7_A1`、`P10_A1`、`P15_A1`、`P16_A1`、`P17_A1` |
| 2 | 交易：转职只拒已接受；街决斗邀请与交易自身拒任意交易；其余判定方不查 | `P9_A2`、`P10_A2`、`P12_A2` |
| 3 | 专家商店：守护祭坛、专家商店开店、专职制作按角色查；摆摊开店、附魔／分解维护按会话查 | `P5_…another_session`、`P6_A3`、`P7_A3`、`P20_…another_session`、`P21_A3` |
| 4 | 摆摊只被专家商店开店查（离开清理已有，此半条不再成立） | `P5_a_private_store_does_not_refuse…`、`P7_A4`、`P9_A4…`、`P10_A4…`、`P12_A4…` |
| 5 | 「在副本中」九种拼法（见上表差别） | P1～P4、P24、P26～P28 各用例、`Q4_A5_a_participation_without_a_run_does_not_refuse…` |
| 6 | 决斗席只被转职、街决斗邀请、组队（协议入口）、决斗房、堆叠物品（仅练习房）查 | `Q1_A6`、`Q5_A6`、`P9_P10_A6`、`A6_A7_…` |
| 7 | 攻坚招募成员只在组队相关判定中查 | `Q3_A7`、`Q5_A7`、`Q6_A7`、`Q7_A7`、`P9_A4_A7…` |
| 8 | 街决斗邀请查交易、决斗席、真实队伍，不查摆摊、专家商店、攻坚、对局；反向交易与组队不查街决斗 | `P10_A4_A7_A8…`、`P10_A8…`、`P12_A4_A7_A8…` |
| 9 | 判定所在层：本 Spec 已把协议层判定下沉到 Application，可观察后果不变 | Protocol 表征用例全部经协议入口断言 |
| 10 | 惰性扫描与主动释放混用（交易、街决斗邀请、光环邀请每秒扫描；攻坚审批惰性清） | 写方事项，本 Spec 未改；沿用既有扫描与离开测试 |
| 11 | 拒绝码各判定方自映射（`AlreadyInDungeon`±槽位、`NotStandingInTown`、4、0x22、`NotInTown`、`CharacterStateUnavailable` 等） | 各用例的拒绝码断言 |

表征测试与 P／Q 的逐条对照：[tasks/TASK-01.md](tasks/TASK-01.md)、[tasks/TASK-02.md](tasks/TASK-02.md)、[tasks/TASK-03.md](tasks/TASK-03.md) 的 Result。表征测试在 `66c1184d0` 提交完毕，早于第一个迁移提交 `f87b37432`（中间的 `8b4f60aa5` 只新增 Activities，不改判定方），此后测试体零改动（`git diff 66c1184d0 HEAD -- '*AdmissionCharacterization*'` 为空）。

### 测试改动

既有测试只有三类改动，逐条记录在各单元 Result：补构造参数（TASK-05、06、07、R1）；改指向且断言等价（`LuckyCharacterEventTests` 经真实准入包装原占位替身、`ProtocolAlgorithmFixture.PartyAdmission`、`Support/TestActivities.cs`）；替身对齐生产契约（`ScriptedPvpRooms` 的 `IsSeated ⇔ FindSeated is not null`；虚弱与仓库整理接口新增成员，装饰器转发、纯替身答无）。守护登记：`GameplayWriteEntryTableTests` 新增 `WeaknessDomainService.RecoveryConflict` 为 R。见 [reviews/remediation-r1.md](reviews/remediation-r1.md) 的 R1 改动。

### 行为差异与需实机确认

- 有意行为变更：无。
- 时序差异（不影响拒绝结果）：
  - 读取顺序在同码内的小调整：P2（run 与本塔座位）、P5（专家商店与站位），所读 owner 无副作用。
  - Q4 位于 `InvitationOfAsync` 的 `await` 之后：若等待期间一方会话不再是当前选中，原式仍按角色查 run 回 0x08，现在答无冲突而进入 `RequestInvite`。单执行器串行下不可达，原代码注释也说明 Q4 今天不可达。
  - `Document/PvpDuel.md` 记载的组队查决斗席窗口未变化（仍在写单元外）。
- 需实机确认：无（无可观察行为变更）。
- 测试工程中的已知时序不稳定用例（本 Spec 未改其行为）：`EquipmentUpgradeWireTests.Lucky_tickets…`（基线 1/3 失败）、`PvpDuelWireTests.Ordinary_duel_relay_pairs…`、`BossTowerFrameIntegrationTests.Raw_move_loading_kill…`（单独复跑均 5/5 通过）。

## Verification

- 完整结果评审：[reviews/change-review.md](reviews/change-review.md)（第 1 轮 changes_required，R1 修复见 [reviews/remediation-r1.md](reviews/remediation-r1.md)；第 2 轮 approved）。
- 新鲜验证：[verification/completion-evidence.md](verification/completion-evidence.md)（判定口径见 [verification/baseline.md](verification/baseline.md)）。

## Repository Result

- Changed paths：`Server/src/Dfo.Server.Abstractions/Activities/`（新增）、`Server/src/Dfo.Server.Application/Activities/`（新增）、各判定方所在的 Application 生产文件（World、Inventory、Characters、ExpertJobs、Sessions、PrivateStore、Pvp、Marriage、Events、Guilds）、7 个 Protocol 命令文件、`ApplicationModule.cs`、三份 `Document/` 文件，以及 Application／Protocol 测试（表征测试、Activities 单元测试、守护、补参数与替身对齐）。
- Spec baseline：`846304195d65ae5a7ee6d41c8085fd3987c0264b`
- 检查点提交：`d1332709a`（规划）、`a2e82f124`、`1bfe89e16`、`66c1184d0`（表征测试）、`8b4f60aa5`（Activities）、`f87b37432`（副本族）、`8afbf93d2`（RQ-008 修订）、`9c18f65cb`（城镇族）、`829c22586`（协议下沉）、`3d03470ff`（守护与文档）、`e2094cd20`（R1 修复）。
- Rollback：not applicable
- Parent rollback required：no

## 交给根控制器的事项

- 根 SC-12：上表「11 处不对称」交用户裁定；裁定后只需改准入表的行（或读取器），判定方不动。
- 阶段 5b：完整查询 `ICharacterActivityQuery` 已就位但无生产调用方；改为只读活动存储时，按会话的入口与按角色入口（`ConflictOfCharacter`）需分别考虑（后者服务于手里只有角色标识的入场名单）。
- 阶段 7 文档：写明 Activities 是占用读取与准入的唯一入口、窄入口的三种理由、`IPartyAdmissionDomainService` 的位置理由；把生产注释中的 `spec-005 RQ-xxx`、`Q12` 等编号改为可独立读懂的表述；`Document/ProtocolCommands.md:90` 在基线即不准确，未改。
- 守护缺口：`ActivityAdmissionSourceTests` 不识别「先存局部变量再判空」与专家商店 `FindOwned`（Protocol 当前无调用）。
- 剩余风险：Q3／Q5「双方招募成员转小队邀请」与 `IsPreparing` 分支、P27 巨龙「重挑且已结算」豁免、P15 撮合房取消与计数、P16 已开打队长再建招募没有表征用例，等价性只靠代码比对与评审；Q4／Q5 的 run 拒绝、Q5 入座拒绝在既有 `PartyCommandHandlerTests` 中属基线失败（夹具无法构造 `StreetAssaultBattleProjection`），由 TASK-03 的新表征测试覆盖。
