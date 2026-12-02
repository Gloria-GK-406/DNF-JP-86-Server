# TASK-01 — 副本族判定点表征测试（Application）

## Task Unit Contract

- Revision: 1
- Outcome and references: 新增表征测试，按 Spec baseline 现状锁定副本族判定点 P1～P5、P19、P20、P22～P28 的「拒／不拒 + 拒绝码或失败原因」，以及经这些入口可达的不对称（第 5 条各拼法差别、第 3 条中 P5／P20 按角色查专家商店、第 11 条拒绝码各异）。Spec RQ-001、AC-001；Plan T-001。
- Owned boundary: 只新增测试文件（`Server/tests/Dfo.Server.Application.Tests/` 下，文件名含 `AdmissionCharacterization`），必要时在测试工程内新增或扩充测试夹具辅助类。不改任何生产代码，不改既有测试。
- Required checks: 新测试在当前提交（生产代码未改）上全部通过；`dotnet build Server/86JP.Server.slnx -c Release` 0 警告；`dotnet test` Application.Tests 的 `Category=Unit` 全绿（新测试若归 Unit 则一并通过）。
- Result review: not-required — 表征测试只断言现状并在未改的生产代码上运行，断言写错会直接失败暴露；遗漏的覆盖由完整结果评审对照 recheck 核对。

## Detailed Plan

现状依据：`../admission-recheck.md` §2.1（条件、拒绝结果、对象）、§5（拼法精确条件）、§6（已有覆盖）。已有测试覆盖的分支可直接在表征测试里引用（注释写明「已由 X 覆盖」），不重复写；没有覆盖的分支补用例。

逐判定点至少覆盖（每个冲突一例被拒，带码；与不对称相关的「不查」一侧一例不被拒）：

- P1 `DungeonAdmissionDomainService.PrepareAsync`：占位被拒（`AlreadyInDungeon`＋槽位）；幻影塔座位被拒；镜像时普通 run 被拒；安图恩换图豁免放行（若夹具构造代价过高，写明理由并以源码断言锁定）；魔塔座位本身不被 P1 查（只能经占位）可不单测。
- P2 幻影塔入场：占位、普通 run、本事务普通入场预留各被拒（已有 `IllusionTowerDomainServiceTests` 覆盖的引用之）。
- P3 `TryReserveOrdinaryEntry`：塔占位／塔座位被拒，普通占位不被拒。
- P4 魔塔入场：本塔座位、普通 run、占位被拒（`AlreadyInDungeon`＋槽位）。
- P5 守护祭坛开启：run、占位、专家商店（按角色）各返回 null；摆摊不被拒（不对称 4）。
- P19、P20：占位被拒；P20 专家商店（按角色）被拒。
- P22 七处：每处占位被拒并断言各自拒绝结果（装扮治疗、装扮转换、扩容、仓库移动、幸运角色、物品场所、装备解放；已有覆盖的引用）。
- P23：占位时商店不可用；在魔塔走魔塔商店分支（已有覆盖引用）。
- P24：魔塔占位拒绝召唤；普通占位不拒绝召唤（不对称 5 的模式差别）。
- P25 成长胶囊：普通 run 中被拒（码）；P26 传送道具：普通 run 中 `CharacterStateUnavailable`。
- P27：至少覆盖一个「普通 run 预检、不带槽位」的入场引擎与巨龙（带槽位、重挑豁免），其余引擎以同一断言形状各一例；构造成本过高的写明理由。
- P28：守护祭坛选择窗口内，普通 run 中操作返回 null。

做法：先读对应领域已有测试的夹具（recheck §6 列出的测试文件），沿用其构造方式；用测试替身构造占用时，只能通过 owner 的公开写方法或既有夹具，不能伪造 owner 内部字段。每个测试方法名或 `// P1` 形式注释标明 P 编号与不对称编号，供 spec-result 对照表引用。只断言拒绝结果，不断言帧。

## Result

- Outcome: done
- Changed（只新增测试文件，未改生产代码与既有测试体；A 编号＝recheck §4 不对称序号）：
  - `Server/tests/Dfo.Server.Application.Tests/World/DungeonAdmissionCharacterizationTests.cs`（P1–P4、P24，夹具＝`BossTowerDomainServiceTests.Fixture`＋幻影塔合成规则）
  - `…/World/DungeonAdmissionCharacterizationTests.Town.cs`（同一 partial 类：P19、P20、P22、P23、P26）
  - `…/World/DungeonRunKindAdmissionCharacterizationTests.cs`（真实 PVF：P5、P27、P28）
  - `…/Marriage/MarriageHousingTests.AdmissionCharacterization.cs`（既有 partial 类，复用其私有 `MarriedAsync`：P25）

| P | 测试（类名.方法名） | 已有覆盖（引用，未重复写） |
|---|---|---|
| P1 | `DungeonAdmissionCharacterizationTests.P1_a_participation_alone_…`、`P1_an_illusion_tower_seat_…`、`P1_a_mirror_entry_with_an_ordinary_run_…`、`P1_the_anton_raid_transfer_…_is_exempt_and_nothing_else_is`（A5）、`P1_the_transfer_exemption_does_not_cover_a_run_that_is_not_an_anton_raid`；均断言 `AlreadyInDungeon`＋槽位 2 | — |
| P2 | `P2_a_participation_alone_…`、`P2_an_ordinary_run_…`、`P2_a_boss_tower_seat_…`（`"AlreadyInDungeon"`，无槽位） | 本塔座位 `IllusionTowerDomainServiceTests.Duplicate_and_stale_sessions_…`；本事务预留 `Ordinary_and_tower_entry_are_exclusive_…`、`Rolled_back_ordinary_reservation_…` |
| P3 | `P3_an_illusion_tower_seat_…`、`P3_a_tower_participation_…`（BossTower／IllusionTower）、`P3_an_ordinary_participation_does_not_refuse_…`（A5） | — |
| P4 | `P4_the_own_boss_tower_seat_…`、`P4_an_ordinary_run_…`、`P4_a_participation_alone_…`、`P4_an_illusion_tower_seat_…`（`"AlreadyInDungeon"`＋槽位 1） | — |
| P5 | `DungeonRunKindAdmissionCharacterizationTests.P5_an_ordinary_run_…`、`P5_a_participation_alone_…`、`P5_an_expert_store_of_the_character_…`（当前会话／另一会话，A3）、`P5_a_private_store_does_not_refuse_…`（A4） | — |
| P19 | `P19_a_participation_refuses_giving_up_…`（对照 `InsufficientGold` → `InvalidState`） | — |
| P20 | `P20_a_participation_refuses_crafting_…`、`P20_an_open_expert_store_…`、`P20_an_expert_store_held_under_another_session_…`（A3） | — |
| P22 | 装扮治疗 `P22_avatar_treatment_…`（`InvalidRequest`）、装扮转换 `P22_avatar_conversion_…`（`NoSession`）、扩容 `P22_inventory_expansion_…`（`NoSession`）、仓库移动 `P22_a_cargo_move_…`（`ItemCannotOccupySlot`）、物品场所 `P22_item_use_place_is_the_dungeon_…`（`Dungeon`）；各带无占用对照 | 装备解放 `EquipmentEmancipateDomainTests.Dungeon_occupancy_refuses_conversion_…`；幸运角色 `LuckyCharacterEventTests.Burning_cannot_change_…`；塔座位另见 `CharacterItemUseTests.A_tower_member_…`、`WarehouseStorageTests.Tower_members_…` |
| P23 | `P23_a_participation_outside_the_boss_tower_makes_the_shop_unavailable`（释放后购买成功） | 魔塔商店分支 `BossTowerDomainServiceTests.Npc_exchange_requires_…` |
| P24 | `P24_only_a_boss_tower_participation_refuses_an_apc_summon`（BossTower 拒；IllusionTower、Ordinary 不拒，A5） | 真实魔塔座位 `BossTowerDomainServiceTests.Apc_doll_is_refused_…` |
| P25 | `MarriageHousingTests.P25_an_ordinary_run_refuses_every_capsule_action_and_a_participation_alone_does_not`（-6／-7／-8，A5、A11） | — |
| P26 | `P26_an_ordinary_run_refuses_a_teleport_…_and_a_participation_alone_does_not`（`CharacterStateUnavailable`，A5） | 协议路径 `TeleportConsumableTests.Destination_level_requirement_…`（未断言码） |
| P27 | `P27_a_run_kind_engine_refuses_an_ordinary_run_before_admission_without_a_slot`（金银角 4123、封印宝藏 3557、南部溪谷 100、赫拉斯 3900、失落之地 4000、比武大会 120、祭坛 11006、暗精灵 5006；无槽位，A11）；`P27_the_giant_dragon_…_with_the_members_slot_even_for_a_rechallenge_of_an_unsettled_run`（槽位 2）；`P27_the_guardian_altar_refuses_…_without_a_slot` | 既有封印宝藏／南部溪谷／金银角／巨龙用例未断言槽位，且南部溪谷那例实际由 P1 拒绝（同事务 run 未发布） |
| P28 | `P28_an_ordinary_run_inside_the_selection_window_refuses_every_progress_change`（ResetStars 对照放行；Set／Exchange／Buy／Claim 均 null） | — |

- Why：占用只经 owner 公开写方法构造：裸占位用 `IDungeonParticipationDomainService.TryClaim`（唯一能得到「有占位、无 run、无座位」的方式，用来分开读占位与读 run 的拼法）；run 用真实 run 存储 `PreparePartyEntry`（会同时认领 Ordinary 占位，与生产一致，不用 `IllusionTowerDomainServiceTests` 夹具里那种「有 run 无占位」的测试 run 存储）；塔座位用真实塔入场；专家商店用 `TryOpen`（它不校验会话，所以能建出「同角色另一会话的商店」，用来锁 A3 按角色查）；摆摊用真实 `OpenAsync`＋会员许可行。所有服务取自 DI，迁移时不必补构造参数。每个拒绝尽量配同一输入的无占用对照，证明答案是占用改变的。P27 成员放在槽位 2，用来区分引擎预检（无槽位）与 P1（带槽位）。新测试都使用 SQLite 或 PVF，按 server-ci-release.md 不标 `Category=Unit`，在 Release 全量测试中运行。
- Checks：
  - `dotnet build Server/86JP.Server.slnx -c Release`：0 警告、0 错误。
  - `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --filter 'FullyQualifiedName~AdmissionCharacterization'`：46 通过、0 失败、0 跳过。
  - `dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --filter 'Category=Unit'`：1536 通过、0 失败。
  - 带 PVF 的 Application.Tests 全量（`--no-build`）：8049 通过、25 失败、11 跳过；25 个失败与 `verification/baseline-failures.txt` 中 Application.Tests 的 25 条逐条一致，没有新增失败。
- Remaining：
  - P1 魔塔座位：P1 只经占位看到它（不查 `IBossTowerDomainService`），按计划不单测；占位路径已由 P1 裸占位用例锁定。
  - P1 镜像项与占位项不能分开观察：生产中 R ⇒ F，镜像用例锁的是合并后的结果（recheck §5.2 第 2 条）。
  - P27 巨龙「重挑且 run 已结算」豁免：需要当前房间 `ClearOpen` 并经结算认领与提交的 run，合成单房间 run 能否到达这一状态未验证，结算属 run 内部流程，成本高未覆盖；已锁定「重挑但未结算」仍被拒（带槽位）。豁免放行后 P1 是否仍以占位拒绝，仍为待查。
  - P25 Take：不在婚房内本来就回 -8，无法用对照区分 run 判定，只锁结果码。
  - 「有 run 无占位」、只读事务内塔 `Lookup` 读暂存、入场事务内 F∧¬R 窗口（recheck §5.2 第 3、4 条）：生产流程构造不出来，或只存在于单个 CMD 内部，外部看不到，未覆盖。
