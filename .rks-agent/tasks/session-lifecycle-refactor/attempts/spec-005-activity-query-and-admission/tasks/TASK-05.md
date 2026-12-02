# TASK-05 — 副本族判定方迁移（P1～P5、P19、P20、P22～P28）

## Task Unit Contract

- Revision: 1
- Outcome and references: 副本族判定方对占用的判定改为经 Activities 准入（完整 `ICharacterActivityAdmission` 或窄入口 `CharacterActivityReading.Conflict`）回答，再映射为原拒绝码；各处自拼的占位／座位／run 查询删除，只留（a）～（d）类直接调用并在 Result 中逐处注明类别与理由。Spec RQ-004、RQ-006、RQ-007、RQ-010，AC-005（副本族部分）、AC-008；Plan T-004。
- Owned boundary: P1～P5、P19、P20、P22～P28 所在的 Application 生产文件（位置见 `../admission-recheck.md` §2.1），必要时调整 `ActivityAdmissionTable` 行（只为与原判定等价，改动写进 Result）；`CharacterActivityReading` 的读取顺序（见计划第 0 步）及其单元测试；因构造参数变化需要补传参数的测试构造代码（只补参数，不改断言）。不动 Protocol，不动 P6～P17、P21。
- Required checks: Release 0 警告；Application、Host、Protocol `Category=Unit` 全绿；TASK-01 的表征测试（`FullyQualifiedName~AdmissionCharacterization`，带 PVF）测试体不改即全过；带 PVF 的 Application.Tests 全量失败身份不超出基线；三项非 Unit 守护失败身份是基线子集。
- Dependencies: TASK-04
- Result review: required — 跨十余个领域文件，改的是拒绝判定本身；表征测试覆盖不到的分支（如 P27 巨龙豁免、只读事务内暂存）出错不会被检查发现。

## Detailed Plan

依据：TASK-04 Result 的「依赖环清单」与「窄入口用法」；recheck §2.1、§5、§7。

0. 按 TASK-04 快速评审建议 S1：让准入按行内冲突的先后逐个读取对应读取器、命中即停（答案不变），使行内也像原 `||` 那样不多问 owner；补一条单元测试锁住「命中后不再读后面的读取器」。
1. 注入方式：不成环的判定方注入 `ICharacterActivityAdmission`；成环的（P1、P2／P3、P4、P22 的 `CharacterItemUseDomainService`、P25、P27 的祭坛／金银角／比武大会）注入 `CharacterActivityReading` 与所需读取器，调用窄入口。不要先 `Of` 再查表。
2. 每个判定点在原检查位置调用对应行，返回种类后映射为原拒绝结果；原代码中占用检查与非活动前提交错且拒绝码不同处保持原先后。
3. 保留项：P1 攻坚换图豁免的 run 身份比较（b）；P2 的本事务普通入场预留与本塔座位、P3 本塔座位、P4 本塔座位与 `TryClaim`（a／c）；P27 巨龙重挑豁免（b）；P23 魔塔商店分支属分派（`bossTower.Find(session)` 保留，非冲突）。豁免判定后改用 `RaidTransferEntry` 行；镜像分支追加 `MirrorEntry` 行。
4. 当前会话前提（TASK-04 快速评审 S2）：P22 的 `LuckyCharacter`、`ItemUseEffect`、`CharacterItemUse.PlaceAsync` 判定前不先查在世界；迁移前确认这些入口的会话来自当前选中会话（协议入口按连接取会话），否则按（d）类保留。只有角色标识的入口（P1 入场名单、P3 预留名单、P27 名单、`CharacterItemUseDomainService.PlaceAsync(CharacterId)`）：先查清名单／调用方是否都来自同一作业内的当前在世界会话（读名单的构造点）。能证明时，经 `ISelectedSessionDomainService.Find(accountId)` 或 `TryGetInWorld(characterId)` 取得当前会话再问准入，或把会话从调用方传入；证明不了时按（d）类保留原直接调用并注明。取不到会话时的结果须与原判定一致（原判定按角色查占用）。
5. 删除不再使用的 owner 注入与 using。补传构造参数的测试文件逐个列进 Result（只补参数）。
6. 运行 Required checks；任何表征测试失败都说明行为变了，先修实现，不改测试。

## Result

- Outcome: done
- Changed（`App/` = `Server/src/Dfo.Server.Application/`；行号为当前工作区；「完整」= 注入 `ICharacterActivityAdmission`，「窄」= 注入 `CharacterActivityReading`＋所列读取器）：
  - **第 0 步（S1）**：`App/Activities/CharacterActivityReading.cs` `Conflict` 改为先校验读取器覆盖、再判当前会话，然后按行内冲突的先后逐个找对应读取器读取；同一读取器只读一次，命中即返回。答案不变（仍是行内最先持有的种类），行内不再多问 owner。单元测试 `CharacterActivityReadingTests.An_admission_asks_in_row_order_and_no_reader_after_the_first_conflict`（新增）锁住「命中后不读后面的读取器」「一个 owner 答多种只读一次」「无冲突时只读行内读取器」。
  - **准入表调整（只为与原判定等价）**：P20 原行 `ExpertJobProduction = [本角色专家商店, 三种占位]` 拆成两行。原因是占位检查在 `Context()` 中，学习配方（拒绝码 `InvalidItem`）、提取、制作、珠子制作共用；商店检查只在制作和珠子制作中、`Context()` 之后。如果用一行，学习与提取会多出商店拒绝。现为 `ExpertJobProduction = [三种占位]`（P20 Context）、`ExpertJobCraft = [本角色专家商店]`（P20 制作与珠子制作）。在 Abstractions `ActivityAdmission` 中新增成员 `ExpertJobCraft`，`ActivityAdmissionTableTests` 的期望表同步修改，并把原「生产先问商店」的混合先后断言换成守护祭坛「先 run 后商店」。
  - 逐判定点：

    | 点 | 位置（迁移后） | 行 | 入口 | 说明 |
    |---|---|---|---|---|
    | P1 | `World/DungeonAdmissionDomainService.cs:58`（调用）、`:273-285` `AlreadyInDungeon` | 非豁免时用 DungeonEntry，豁免时用 RaidTransferEntry；镜像时另问 MirrorEntry | 窄（占位、幻影塔座位、run） | 成员只有角色标识：先用 `sessions.FindByCharacter` 取其当前选中会话，取到就问准入；取不到时保留原按角色的直接调用（d） |
    | P2 | `World/IllusionTower/IllusionTowerDomainService.cs:92-93` | IllusionTowerEntry | 窄（占位、run） | 成员会话已先过 `IsInWorld`，所以是当前会话。本塔座位与本事务预留保留在塔内 |
    | P3 | 同文件 `:60`、`:67-70` `HoldsTowerParticipation` | OrdinaryEntryReservation | 窄（占位） | 名单只有角色标识，同 P1 的混合处理（d）；本塔座位保留在塔内 |
    | P4 | `World/BossTower/BossTowerDomainService.cs:91-93` | BossTowerEntry | 窄（占位、run） | 候选会话已先过 `ValidSession`（`IsInWorld`）；本塔座位保留在塔内 |
    | P5 | `World/GuardianAltarDomainService.cs:55` | GuardianAltarOpening | 完整 | 先 `IsInWorld`。行内的商店现在先于站位检查读取，但这几处都返回同一个 `null`，结果相同 |
    | P19 | `ExpertJobs/ExpertJobDomainService.cs:81` | ExpertJobGiveUp | 窄（占位），偏离计划，见 Why | 先 `IsInWorld` |
    | P20 | `ExpertJobs/ExpertJobProductionOperations.cs:211-212`（Context）、`:78`、`:123`（制作／珠子） | ExpertJobProduction／ExpertJobCraft | 窄（占位、专家商店），偏离计划，见 Why | `Context` 已保证 `owner == actor.CharacterId` 且 `IsInWorld(actor)`；制作的两行只在 `context` 非空后调用 |
    | P22 装备解放 | `Inventory/EquipmentEmancipateDomainService.cs:104` | TownItemAction | 完整 | 方法开头先 `IsInWorld` |
    | P22 装扮治疗 | `Inventory/AvatarTreatmentDomainService.cs:21` | TownItemAction | 完整 | 前面有 `IsInWorld` |
    | P22 扩容 | `Inventory/InventoryExpansionDomainService.cs:152` | TownItemAction | 完整 | `IsInWorld &&` |
    | P22 仓库移动 | `Inventory/CargoTransferDomainService.cs:23` | TownItemAction | 完整 | 前面有 `IsInWorld` |
    | P22 装扮转换 | `Inventory/AvatarConversionDomainService.cs:26` | TownItemAction | 完整 | 前面有 `IsInWorld` |
    | P22 幸运角色 | `Events/LuckyCharacterPlayerDomainService.cs:30` | TownItemAction | 完整 | 无前置在世界检查。唯一调用方 `GameLuckyCharacterBurningCommand` 在同一 CMD 内用 `TryGetInWorld(connection)` 取得会话，所以是当前会话 |
    | P22 物品场所 | `Characters/CharacterItemUseDomainService.cs:65`、`:72-79` `InDungeon` | TownItemAction | 窄（占位） | 公开接口只收 `CharacterId`（约 20 个调用方），同 P1 的混合处理（d） |
    | P23 | `Inventory/NpcShopDomainService.cs:43` | NpcShop | 完整 | 先 `IsInWorld`；魔塔商店分支 `bossTower.Find(session)` 属分派，保留 |
    | P24 | `Inventory/ItemUseEffectDomainService.cs:98` | ApcSummon | 完整 | 无前置检查。三条生产入口（`GameUseStackableCommand` 先 `IsInWorld`；`GameQuestClearCouponCommand` 先 `IsInWorld`；`SharedEffectSlice` 用 `FindByConnection` 取当前会话，并核对选定接收者）都在同一 CMD 内取会话 |
    | P25 | `Marriage/GrowthCapsules.cs:25-26` | GrowthCapsule | 窄（run） | 唯一调用方 `MarriageDomainService.CapsuleAsync` 先 `eligibility.IsCurrent`（即 `IsInWorld`） |
    | P26 | `Inventory/TeleportConsumableDomainService.cs:22` | TeleportConsumable | 完整 | 先 `IsInWorld` |
    | P27 祭坛 | `World/AltarDungeonEngine.cs:48-50` | RunKindEntry | 窄（run） | 同 P1 的混合处理（d） |
    | P27 金银角 | `World/GoldSilverHornDomainService.cs:39-41` | RunKindEntry | 窄（run），新增注入 `ISelectedSessionDomainService` | 同 P1（d） |
    | P27 封印宝藏 | `World/SealedTreasureDomainService.cs:31-33` | RunKindEntry | 完整，新增注入 sessions | 同 P1（d） |
    | P27 南部溪谷 | `World/SouthernDaleDomainService.cs:40-42` | RunKindEntry | 完整 | 同 P1（d） |
    | P27 暗精灵 | `World/DarkElfRuinsDomainService.cs:64` | RunKindEntry | 完整 | 前面已取 `selected = sessions.Find(member.AccountId)`，并校验角色一致与 `IsInWorld`，直接问它 |
    | P27 赫拉斯 | `World/HerasDungeonDomainService.cs:29-31` | RunKindEntry | 完整，新增注入 sessions | 同 P1（d） |
    | P27 失落之地 | `World/LostLandDungeonDomainService.cs:44-46` | RunKindEntry | 完整，新增注入 sessions | 同 P1（d） |
    | P27 比武大会 | `World/TournamentDungeonDomainService.cs:69-71` | RunKindEntry | 窄（run） | 同 P1（d） |
    | P27 守护祭坛 | `World/GuardianAltarDomainService.cs:96` | RunKindEntry | 完整 | 会话由 `FindByCharacter` 取得，并已过 `IsSelecting`（含 `IsInWorld`） |
    | P27 巨龙 | `World/GiantDragonDomainService.cs:31-33` | RunKindEntry | 完整 | `selected` 由 `TryGetInWorld` 取得且账号一致。重挑豁免改为「冲突且非（重挑意图且 `runs.Find(c) is { IsSettled: true }`）」，与原式等价 |
    | P28 | `World/GuardianAltarDomainService.cs:319、339、347` | GuardianAltarProgress | 完整 | `IsSelecting` 已含 `IsInWorld` |

  - 删除不再使用的注入：GuardianAltar 的 `participation`、`stores`；ExpertJobDomainService 的 `dungeons`；ExpertJobProductionOperations 的 `dungeons`、`stores`；P22 六处的 `participation`；NpcShop、ItemUseEffect 的 `participation`；GrowthCapsules、Teleport 的 `runs`。另删去 7 个因此变成多余的 `using Dfo.Server.Abstractions.World;`。
- 保留的直接 owner 调用：

  | 位置 | 调用 | 类别 | 理由 |
  |---|---|---|---|
  | `DungeonAdmissionDomainService.cs:56-57` | `runs.Find(member) is { AntonRaid } current && current.RunId == source` | b | 安图恩换图豁免比较 run 身份；豁免成立时改问 RaidTransferEntry |
  | `DungeonAdmissionDomainService.cs:283-284` | `participation.Find`／`tower.IsInTower`／`runs.Find`（按角色） | d | 只在成员没有当前选中会话时执行。成员只有角色标识，来源包括 EPLP 重入按队伍名单构造、`DungeonVisitDomainService.EnterAsync(CharacterId)` 用 `AccountId(0)` 构造、攻坚准备名单，无法证明都是在世界会话。原判定按角色查，残留占位（离开失败等）仍会拒绝 |
  | `IllusionTowerDomainService.cs:60`、`:93` | `IsInTower(c)` | c | 幻影塔自身座位互斥 |
  | `IllusionTowerDomainService.cs:93` | `Pending.OrdinaryEntries.Contains(c)` | a | 本事务内 P3 写入的普通入场预留 |
  | `IllusionTowerDomainService.cs:70` | `participation.Find(c) is { Mode: not Ordinary }` | d | P3 名单只有角色标识，理由同 P1 |
  | `IllusionTowerDomainService.cs:128`、`BossTowerDomainService.cs:118` | `participation.TryClaim` | c | 认领自身占位（写入），不是判定 |
  | `BossTowerDomainService.cs:91` | `IsInTower(c)` | c | 魔塔自身座位互斥 |
  | `CharacterItemUseDomainService.cs:79` | `participation.Find(character)` | d | 公开接口只有 `CharacterId`，只在该角色没有当前选中会话时执行 |
  | P27 七处：`AltarDungeonEngine.cs:50`、`GoldSilverHornDomainService.cs:41`、`SealedTreasureDomainService.cs:33`、`SouthernDaleDomainService.cs:42`、`HerasDungeonDomainService.cs:31`、`LostLandDungeonDomainService.cs:46`、`TournamentDungeonDomainService.cs:71` | `runs.Find(c)`（按角色） | d | 入场名单只有角色标识，只在没有当前选中会话时执行，理由同 P1 |
  | `GiantDragonDomainService.cs:33` | `runs.Find(c) is { IsSettled: true }` | b | 重挑豁免看 run 自身状态；只在已判定冲突后读取 |
  | `NpcShopDomainService.cs:41` | `bossTower.Find(session)` | 非冲突（分派） | 决定走魔塔商店还是普通商店分支，原样保留 |

  混合处理说明：取会话用 `FindByCharacter`，返回的就是该账号当前选中的记录，所以 Activities 的当前会话限定必然通过，读取器读的 owner 与键都与原式相同；取不到时走原式。这样两条路径在任何状态下都与原判定一致。当前会话自己的判定（P2、P4、P5、P19～P26、P28 及 P27 暗精灵、巨龙、守护祭坛）都没有归入（d）。
- 补传参数的测试文件（未改任何断言或测试体逻辑）：
  - P1 构造补 `activityReading`、`participationActivity`、`towerSeatActivity`、`runActivity` 四个具名参数，读取器包装同一构造中传入的 owner 表达式（Absent、`TestParties.Runs(...)` 等都是空的无状态替身）：`Support/DungeonVisitTestFactory.cs`、`World/DimensionDungeonTests.cs`、`World/DungeonEntryMaterialTests.cs`（3 处）、`World/DungeonVisitDomainServiceTests.cs`、`World/HellDungeonEntryTests.cs`（2 处）、`World/MirrorDungeonEntryTests.cs`。
  - `CharacterItemUseDomainService` 构造补 `TestRequired.Absent<ISelectedSessionDomainService>()`、`CharacterActivityReading`，以及包装同一参与替身的 `DungeonParticipationActivityReader`（sessions 取不到会话，所以走原按角色路径）：`Characters/CharacterIdentityTests.cs`、`Characters/CharacterItemUseTests.cs`、`Characters/CharacterRepositoryProductsTests.cs`、`Game/UseStackableHandlerTests.cs`。
  - `Game/UseStackableHandlerTests.cs`：`ItemUseEffectDomainService` 的具名参数 `participation: Absent<IDungeonParticipationDomainService>()` 因构造参数改名，改为 `activityAdmission: Absent<ICharacterActivityAdmission>()`。两者都表示「不存在」，该测试不走 APC 分支。
  - `Execution/GameplayWriteAssertionTests.cs`：BossTower（2 处）、IllusionTower、Tournament、Altar 构造补 `null!`，与该文件对其他依赖的写法一致。
  - `Events/LuckyCharacterEventTests.cs`：构造参数从参与服务改为 `ICharacterActivityAdmission`，现在传入 `Support.TestActivities.Admission([测试中同一会话字面量], <原参与替身>)`，即真实准入包装原参与替身，测试仍经参与占位判定。
  - 新增 `Support/TestActivities.cs`：用给定的当前会话与参与替身构造真实的 `CharacterActivityAdmission`，其余 owner 用 Absent 替身（行不涉及时不会被读）。
  - TASK-04 的单元测试（本单元边界内，因行为与行有意调整）：`CharacterActivityReadingTests` 中原断言 `(1, 3, 1)` 改为 `(1, 2, 0)`，因为第 0 步命中即停；新增一例。`ActivityAdmissionTableTests` 改 P20 两行期望，并替换一条混合先后断言。
  - 表征测试（`*AdmissionCharacterization*`）没有任何改动。
- Why：
  - P19、P20 偏离计划第 1 步，未用完整准入。带 PVF 全量首轮出现 3 个基线外失败（`AchievementTitleBookTests` 三例），报错为 `DropMaterializationLimits` 无法解析。用临时探针（已删）定位：这些夹具只组合 Application、Infrastructure、Persistence 三个模块，任务结算依赖 `IExpertJobDomainService`。完整准入要构造全部 11 个读取器，其中幻影塔／魔塔座位、决斗席、街决斗邀请、攻坚招募读取器的 owner 会传递依赖 `DropMaterializationRuleService`，而它的 `DropMaterializationLimits` 只在 Protocol 中登记。生产组合不受影响，但这会让专职服务新增它原本没有的依赖。改为窄入口后，读取器只包装两者原来就依赖的参与与专家商店 owner，不新增依赖边，三例恢复通过。其他完整准入使用方不在这类组合的解析链上（同一探针逐个排除）。
  - 「在副本中」的拼法差异都写在表行里：P1 占位＋幻影塔座位（镜像另加 run）、P2 占位＋run、P3 只问塔模式、P4 先 run 再占位、P5 run＋占位＋按角色商店、P24 只问魔塔模式、P25～P28 只问 run、P19／P20／P22／P23 只问占位。占位种类的来源只有 `DungeonParticipationActivityReader`（即 `IDungeonParticipationDomainService.Find`）。
  - 原判定里，占用检查与非活动前提交错且拒绝码不同之处都在原位置调用，先后不变：P1 每成员先豁免判断再问行、P20 Context 在前制作商店在后、P22 装备解放的槽位类拒绝仍在占位检查之前。拒绝码相同处（P2 run 与本塔座位的先后、P5 商店与站位的先后）的读取顺序有小调整，所读 owner 均无副作用（run 存储不感知事务，`HasOpenStore` 只读），见上表。
  - 本单元执行中曾误用 `git checkout -- .`（在 `Server/tests/Dfo.Server.Application.Tests` 目录下），还原了本单元刚改的两份 Activities 单元测试，已当即重做。开工时工作区只有未跟踪的 TASK 文件（TASK-04 已提交于 `8b4f60aa5`），没有他人改动受影响。
- Checks：
  - `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告、0 错误。
  - `Category=Unit`：Application.Tests 1589 通过、0 失败（含 `DependencyGraphArchitectureTests`）；Host.Tests 25 通过（含 `RegistrationArchitectureTests`、`RequiredDependencyArchitectureTests`）；Protocol.Tests 1149 通过。
  - `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，`FullyQualifiedName~AdmissionCharacterization`：Application.Tests 75 通过、0 失败；Protocol.Tests 45 通过、0 失败。测试体未改。
  - 带 PVF 的 Application.Tests 全量：8181 例，25 失败、11 跳过。25 个失败身份全部在 `verification/baseline-failures.txt` 中（逐条比对 trx，无新增）。
  - 三项非 Unit 守护：未分类成员 8 个（`EntryService` 2 个、`PartyService` 两个利息接口各 3 个）、`CeraShopRuleService.cs:123`、普查 14 个持有者，与基线相同；新类型不在任何违规清单中。
  - `python3 -B Tool/ProjectReferences/check.py`：通过（13 个生产项目、32 条直接引用）。
- Remaining：
  - Protocol、Networking 的非 Unit 全量本单元未跑（合同未要求）。生产改动经 Protocol 入口可达，建议在 TASK-08 的完成验证中一并跑。
  - 混合处理中（d）路径只在「名单中的角色没有当前选中会话」时执行，正常流程中基本不可达，表征测试覆盖不到。它与原式逐字相同，没有单独测试。
  - P27 巨龙豁免在原式中「已结算重挑」分支仍无测试（TASK-01 Remaining 已记）。改写后的等价性依赖 `Conflict ≠ null ⇔ runs.Find(c) ≠ null`，成立条件是 `selected` 为当前会话，而这点已由 `TryGetInWorld` 保证。
  - P20 拆行新增了 Abstractions 枚举成员 `ExpertJobCraft`，spec-result 的「准入表 ↔ P／Q 对照表」需写入这两行。
  - 窄入口使用方在 TASK-04 清单之外新增 P19、P20（原因见 Why），spec-result 的 AC-006 依赖环说明需一并列出。

## Quick Review

- 评审对象：TASK-05 合同 Revision 1 的第 1 轮执行结果（上方 Result）；HEAD `8b4f60aa5` 上的未提交改动（29 个生产文件、14 个测试文件，新增 `Support/TestActivities.cs`）。
- 依据：reviewing-work 的 Task Unit 与 Code 准则；TaskContract Constraints（行为保持、（a）～（d））、spec RQ-004／006／007／008／010、AC-005／008，admission-recheck §2.1、§5、§7，TASK-04 Result 与 Quick Review，AGENTS.md。评审者独立于实现者，只追加本节。
- 复跑：带 PVF 的 `AdmissionCharacterization`＋`Activities`＋`LuckyCharacterEventTests`＋`UseStackableHandlerTests`＋`CharacterItemUseTests`，Application.Tests 共 227 项通过、0 失败。表征测试文件在 `git status` 中无改动。其余检查（Release 0 警告、Unit 全量、PVF 全量基线对照、非 Unit 守护）未复跑，以 Result 为准。

```yaml
kind: rks-review
verdict: approved
```

### 核对结论

1. **逐点等价**（对照 recheck §2.1／§5.1）：
   - P1：非豁免走 DungeonEntry［三种占位, 幻影塔座位］，豁免走 RaidTransferEntry［幻影塔座位］，镜像另问 MirrorEntry［run］。合起来就是 `(F∧¬Exempt)∨Ti∨(Mirror∧R)`。码和槽位都不变；豁免仍在问行之前计算。
   - P2：表行［F, R］＋本塔座位＋本事务预留，码相同，无槽位。
   - P3：本塔座位＋［幻影塔、魔塔模式］，等于 `Ti ∨ F{非 Ordinary}`。
   - P4：本塔座位＋［R, F］，先后与原式相同，槽位不变。
   - P5：只有商店与站位的先后变了，所有拒绝都返回 `null`，结果相同。
   - P19、P22、P23、P24、P25、P26、P28：行与原拼法一一对应，非活动前提的位置不变。
   - P27：七处只问 R。暗精灵、守护祭坛、巨龙手里已有当前会话。巨龙改写后为 `Conflict≠null ∧ ¬(重挑 ∧ IsSettled)`；因为 `selected` 由 `TryGetInWorld` 取得，`Conflict≠null ⇔ R`，所以与原式等价。
   - P20 拆行理由成立：`TryLearnRecipeAsync` 在 `Context` 为 null 时回 `InvalidItem`（`ExpertJobProductionOperations.cs:42-46`），原式只在制作和珠子制作中、`Context` 之后查商店（`:78`、`:123`，`attempts == 0` 仍在商店之前）。合成一行会给学习和提取多加一个商店拒绝。
2. **混合处理**：`FindByCharacter` 从按账号存放的 `selections` 中取值（`OnlineStateRegistry.cs:220-224`），取到的必然满足 `Find(s.AccountId) == s`，所以当前会话这道关一定放行。这些行涉及的读取器都按角色查询，用的是原来的 owner 与原来的键。因此两条路径在任何状态下都等于原式，取不到会话时逐字走原式。
   - 归入（d）的范围：P1、P3、P27 的名单只有角色标识。`CharacterItemUse` 在原式中是对自己的判定，但只有在该角色没有当前选中时才走直接调用，属于 RQ-007 所说的「角色已断线而占用仍在」，没有违反合同。
   - 拿着会话的自身判定点都没有误归（d）。前置条件已逐处核对：`IsInWorld` 用 `FindExact`，表示当前会话；Lucky 由 `TryGetInWorld(connection)` 取得；P24 的三条入口分别是 `FindByConnection`、`IsInWorld`、`IsInWorld`；P25 有 `eligibility.IsCurrent`。
3. **保留清单**：用 grep 检索 owned 文件中剩下的 `participation.Find`、`IsInTower(`、`HasOpenStore`、`ordinary.Find`、`runs.Find`，与 Result 的保留表一致，类别也属实。其余命中都不是准入判定：死亡处理、清图查询、提交时的 `InOrdinary` 校验、秘密商店、`StageCloseOwned`。没有发现漏迁的自拼查询。
4. **测试改动**：
   - 构造补参数各处都只加了参数。`GameplayWriteAssertionTests` 用 `null!`，到不了判定点。
   - `LuckyCharacterEventTests` 改为由真实准入包装原来的参与替身，会话字面量与测试调用时用的相同，断言没动，属于改指向且断言等价。
   - `UseStackableHandlerTests` 只是把具名参数改名，「不存在」的含义不变。
   - TASK-04 的两处期望变更，都直接来自第 0 步的短路和 P20 拆行。替换上去的混合先后断言仍覆盖了「行内先后」。
5. **第 0 步**：表的每一项都是单一种类，`ReaderOf` 找到的就是答该种类的读取器。结果先用 `& reader.Kinds` 截取，命中即返回。对生产读取器来说，答案与 `FirstConflict(Read(...))` 相同：读取器之间互不重叠，各自只返回自己的种类。当前会话检查仍在覆盖校验之后。

### 必改项

无。

### 建议项（不阻塞）

- S1 **交控制器处置：P19、P20 用窄入口超出 RQ-008 的条件。** RQ-008 只允许在依赖环时用窄查询。这两处在生产中不成环，用窄入口的原因是只组合 Application、Infrastructure、Persistence 的夹具解析不了 `DropMaterializationLimits`。这一偏离已如实披露，效果是不新增依赖边，作为局部选择合理。控制器需要在 spec-result 的 AC-006 处把它记为窄入口的另一种理由，或者修订 RQ-008 的措辞。
- S2 **双路径有更直接的写法。** 这些行只含按角色查询的种类，而 `FindByCharacter` 让当前会话这道关形同虚设，所以准入分支在任何状态下都与直接分支同值。双路径的作用只是让检索结果显示「经过了表」。更直接的做法有两种：在 `CharacterActivityReading` 增加按角色、只接受按角色种类的窄入口，只保留单一路径，不保留（d）；或者明确整处归（d）。本单元不要求修改，spec-result 中应如实写明「准入分支与（d）分支同值」。
- S3 **`CharacterItemUse` 在 spec-result 中的说法。** 应写成「对自己的判定，只有接口按角色；直接分支只在角色无当前选中时执行」，不要与 P1、P27 的「他人名单」混为一类。
- S4 **测试覆盖不均。** P1 与 `CharacterItemUse` 的手工构造单元测试传入的 sessions 是 Absent，只覆盖（d）分支。准入分支靠表征测试覆盖，夹具中是已选中的会话。现在没有缺陷，后续改动混合处理时要注意这一点。
- S5 **窄入口缺少重叠校验。** 窄入口不检查传入的读取器是否重叠。现在没有调用方传入重叠的读取器，但第 0 步改为取第一个匹配的读取器后，重叠时答案会与旧的 `Read` 不同。可以考虑在 `Conflict` 的覆盖校验中一并拒绝重叠。
