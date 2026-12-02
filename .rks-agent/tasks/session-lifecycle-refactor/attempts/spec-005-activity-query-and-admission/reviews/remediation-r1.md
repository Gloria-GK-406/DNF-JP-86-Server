---
kind: rks-remediation
target: change-review.md R1
base: 3d03470ff（工作区未提交改动）
---

# R1 修复记录：只有角色标识的判定点改为单一路径

## 结论

10 处判定点原来是「`FindByCharacter` 取到当前会话就查表，否则手写 owner 原式」两条路径。现在都只调用 Activities 新增的按角色准入入口 `CharacterActivityReading.ConflictOfCharacter`。冲突集合只保存在准入表里，每种活动的读法只写在读取器里。判定结果与原式逐字等价：是否拒绝、拒绝码、槽位都没有变。Abstractions 中按会话作键的公共接口没有改。

## 改动清单

### Activities（`Server/src/Dfo.Server.Application/Activities/`）

- `CharacterActivityReaders.cs`
  - 新增 `internal interface ICharacterKeyedActivityReader : ICharacterActivityReader`，加一个成员 `Read(CharacterId)`。
  - 以下六个读取器声明实现这个接口：占位、幻影塔座位、魔塔座位、普通 run、决斗席、个人摊位。它们的 owner 都只按角色键回答。
  - 这六个读取器的 `Read(SelectedSessionIdentity)` 一律改为 `=> Read(session.CharacterId)`。owner 调用只写在 `Read(CharacterId)` 一处，按会话读和按角色读共用它，没有复制。
  - 交易、街头决斗邀请、街头决斗对战、专家商店、攻坚招募这五个读取器按会话读，或同时按会话和角色读，不实现这个接口。
- `CharacterActivityReading.cs`
  - 新增 `ConflictOfCharacter(ActivityAdmission action, CharacterId character, params ReadOnlySpan<ICharacterActivityReader> readers)`：
    - 读取器中只要有一个没有实现 `ICharacterKeyedActivityReader`，就抛 `InvalidOperationException`，这时不读任何 owner。
    - 行内某种类没有读取器回答，或两个读取器回答同一种类，同样抛异常。这条覆盖「行不受支持」：例如行中含交易或专家商店，按角色就无法回答。
    - 通过校验后，按行内顺序逐个读取，命中即停，每个读取器最多读一次。
    - 不做当前会话限定，也不调用 `ISelectedSessionDomainService`。
  - 注释写明以下几点：
    - 这是 spec-005 的 (d) 类入口。
    - 为什么不加会话限定：原判定按角色查询，不管角色有没有当前选中会话；加上限定会放行「会话已不在、占用还残留」的角色。
    - 为什么和按会话的 `Conflict` 分开：限定只在以会话为键的地方生效；含按会话键种类的行，没有会话就无法回答。
  - 原 `Conflict` 的校验和「行序、命中即停」循环提取为 `RowFor` 与 `FirstConflict<TKey>` 两个私有静态方法，两个入口共用，行为不变。按会话的 `Conflict` 仍然先校验、再做会话限定、再读取，顺序与原来相同。
  - 类注释补一段，说明按角色入口的存在，以及它是唯一不做限定的准入。
- `ActivityAdmissionTable.cs`、`ActivitiesRegistration.cs`：未改。读取器仍按原来的方式注册，`ICharacterKeyedActivityReader` 不单独注册。

### 判定方

`(-)` 表示删除的注入，`(+)` 表示新增的注入。

| 点 | 文件 | 注入变化 |
|---|---|---|
| P1 | `World/DungeonAdmissionDomainService.cs` | (-) `IIllusionTowerDomainService tower`、`IDungeonParticipationDomainService participation`（只在手写分支中使用）。保留 `sessions`（双人副本、镜像、`IsInWorld` 仍在使用）和 `runs`（安图恩换图豁免，属 (b) 类）。删除了不再使用的 `using …World.IllusionTower` |
| P3 | `World/IllusionTower/IllusionTowerDomainService.cs` | 无（`sessions`、`participation` 在别处仍有使用） |
| P22 | `Characters/CharacterItemUseDomainService.cs` | (-) `IDungeonParticipationDomainService participation`、`ISelectedSessionDomainService sessions`（`sessions` 是 spec-005 为 `FindByCharacter` 加的） |
| P27 祭坛 | `World/AltarDungeonEngine.cs` | 无（`runs`、`sessions` 在别处仍有使用） |
| P27 金银角 | `World/GoldSilverHornDomainService.cs` | (-) `IDungeonRunQueryDomainService runs`（只在这里使用）、`ISelectedSessionDomainService sessions`，以及对应的 `using …Sessions` |
| P27 封印宝藏 | `World/SealedTreasureDomainService.cs` | (-) `runs`、`sessions`、完整的 `ICharacterActivityAdmission`。(+) `CharacterActivityReading`、`OrdinaryRunActivityReader` |
| P27 南部溪谷 | `World/SouthernDaleDomainService.cs` | 无（`runs`、`sessions` 在别处仍有使用） |
| P27 赫拉斯 | `World/HerasDungeonDomainService.cs` | (-) `runs`、`sessions`、`ICharacterActivityAdmission`。(+) `CharacterActivityReading`、`OrdinaryRunActivityReader` |
| P27 失落之地 | `World/LostLandDungeonDomainService.cs` | (-) `runs`、`sessions`、`ICharacterActivityAdmission`。(+) `CharacterActivityReading`、`OrdinaryRunActivityReader` |
| P27 天下第一 | `World/TournamentDungeonDomainService.cs` | 无（`runs`、`sessions` 在别处仍有使用） |

关于删除的注入：
- 金银角、封印宝藏、赫拉斯、失落之地的 `runs` 原本只为这一处判定注入。改为读取器后，这个参数不再被读取，在 `TreatWarningsAsErrors` 下会触发 CS9113，所以删除。
- 它们改用 `OrdinaryRunActivityReader`，这个读取器包装的是同一个 run 存储，没有新增依赖。
- 封印宝藏、赫拉斯、失落之地原来注入完整的 `ICharacterActivityAdmission`，这里是唯一用处。改为窄入口后，这些服务构造时会少构造一批 owner。

## 10 处逐点前后对照

| 点 | 修复前（双路径） | 修复后（单一路径） | 等价依据 |
|---|---|---|---|
| P1 地下城准入 `AlreadyInDungeon` | 有当前会话：`Conflict(Raid?RaidTransferEntry:DungeonEntry, current, 占位, 塔座, run) ∨ mirror ∧ Conflict(MirrorEntry, current, run)`。否则：`participation.Find(c)≠null ∧ ¬raid ∨ tower.IsInTower(c) ∨ mirror ∧ runs.Find(c)≠null` | `ConflictOfCharacter(Raid?RaidTransferEntry:DungeonEntry, c, 占位, 塔座, run) ∨ mirror ∧ ConflictOfCharacter(MirrorEntry, c, run)` | DungeonEntry 行依次问占位三种、塔座，RaidTransferEntry 行只问塔座，MirrorEntry 行只问 run，与原式的先后和短路一致。占位模式枚举只有三值，所以「Find 不为 null」等于「三种之一」。拒绝码 `AlreadyInDungeon` 和槽位 `member.Slot` 仍由调用处给出，没有变 |
| P3 幻影塔 `TryReserveOrdinaryEntry` | 有当前会话：`Conflict(OrdinaryEntryReservation, current, 占位)`。否则：`participation.Find(c) is { Mode: not Ordinary }` | `ConflictOfCharacter(OrdinaryEntryReservation, c, 占位)` | 行内容是 [IllusionTowerDungeon, BossTowerDungeon]，正好是「非 Ordinary 模式」。塔座位 `IsInTower` 和事务内的 `Pending` 仍由塔自己判断 |
| P22 物品使用 `PlaceAsync`／`InDungeon` | 有当前会话：`Conflict(TownItemAction, current, 占位)`。否则：`participation.Find(c)≠null` | `ConflictOfCharacter(TownItemAction, c, 占位)` | 行内容是占位三种，等于「Find 不为 null」。返回值仍是 `ItemUsePlace.Dungeon` |
| P27 祭坛 | 任一成员：有当前会话：`Conflict(RunKindEntry, current, run)`。否则：`runs.Find(c)≠null`（Combat 接口） | 任一成员：`ConflictOfCharacter(RunKindEntry, c, run)` | 行内容是 [OrdinaryRun]。各 run 接口的 `Find(CharacterId)` 都委托 `DungeonRunStore.Find`。拒绝码 `AlreadyInDungeon` 不变 |
| P27 金银角 | 同祭坛，`runs` 为 Query 接口 | 同上 | 同上 |
| P27 封印宝藏 | 有当前会话：完整准入 `Conflict(RunKindEntry, current)`。否则：`runs.Find(c)≠null` | 任一成员：`ConflictOfCharacter(RunKindEntry, c, run)` | 完整准入对这一行也只问 run 读取器，结果相同 |
| P27 南部溪谷 | 同祭坛，`runs` 为 Combat 接口 | 同上 | 同上 |
| P27 赫拉斯 | 单人：完整准入或 `runs.Find` | `ConflictOfCharacter(RunKindEntry, player, run)` | 同上 |
| P27 失落之地 | 单人：完整准入或 `runs.Find` | `ConflictOfCharacter(RunKindEntry, Participants[0], run)` | 同上 |
| P27 天下第一 | 单人：窄入口或 `dungeonRuns.Find`（Entry 接口） | `ConflictOfCharacter(RunKindEntry, player, run)` | 同上 |

修复前的「有当前会话」分支本来就等于按角色查询：`FindByCharacter` 返回的就是当前选中会话，限定一定通过，而这些种类本身按角色读取。所以合并成单一路径后，任何状态下的答案都不变。巨龙的重挑豁免（(b) 类）不在这 10 处之内，没有改动。

## 测试改动

### 新增

1. `Server/tests/Dfo.Server.Application.Tests/Activities/CharacterActivityAdmissionByCharacterTests.cs`（`Category=Unit`，7 例）。各例使用的会话目录在被问到时直接失败，以此证明入口不做会话限定。
   - `A_held_kind_refuses_in_row_order_and_nothing_after_it_is_asked`：命中；按行序读取；命中即停；行外的读取器不读；同一个 owner 回答多种类时只读一次。
   - `Nothing_held_answers_null_after_asking_every_reader_of_the_row_once`：未命中时返回 null，行内每个读取器各读一次；持有的种类不在行内时不算冲突。
   - `A_reader_that_does_not_read_by_character_is_a_program_error`：传入按会话读的读取器（无论行是否需要它），或传入真实的 `ExpertStoreActivityReader`，都抛异常，并且没有读取。
   - `A_row_naming_a_kind_no_reader_by_character_answers_is_a_program_error`：CareerChange（含交易）、ExpertJobCraft、PartyRaidRecruitment 都抛异常；两个读取器重叠也抛异常。
   - `The_readers_by_character_are_those_whose_owner_takes_a_character_alone`：锁定实现 `ICharacterKeyedActivityReader` 的就是那六个注册读取器。
   - `A_reader_by_character_reads_a_session_through_its_character`：按会话读和按角色读走同一个 owner 调用，键都是角色。
   - `A_character_without_a_current_selection_whose_participation_stays_is_still_refused`：
     - 用真实的 `DungeonParticipationDomainService` 提交一条占位，账号没有当前选中会话。
     - 按会话的 `Conflict` 因限定返回 null；`ConflictOfCharacter` 对 TownItemAction 和 DungeonEntry 都返回 `OrdinaryDungeon`；换成其他角色则返回 null。
2. `Server/tests/Dfo.Server.Application.Tests/Characters/CharacterItemUseTests.cs` 新增 1 例 `A_character_without_a_current_selection_whose_participation_stays_is_still_in_the_dungeon`。
   - 走判定方入口：真实占位 owner、会话目录为空（`Absent`），只能在村庄使用的物品得到 `PlaceNotAllowed`。
   - 这个用例从判定方入口锁住 (d) 类的现状。
   - 另外，该文件已有的 `A_tower_member_uses_the_existing_dungeon_item_rules` 等用例同样没有选中会话。它们原来走手写分支，现在走单一入口，依然通过。

### 既有测试：只调整构造参数

调整原因：生产构造函数删除了不再使用的参数，测试中对应的实参必须一并删除。没有改动任何断言或测试逻辑。

- `Support/DungeonVisitTestFactory.cs:24-25`：从 `DungeonAdmissionDomainService` 的构造中删除位置实参 `tower ?? TestRequired.Absent<IIllusionTowerDomainService>()` 和具名实参 `participation: TestRequired.Absent<IDungeonParticipationDomainService>()`。后面传给 `DungeonVisitDomainService` 的 `tower` 保留。
- `World/DimensionDungeonTests.cs:342`：同一个构造，删除 `tower:`、`participation:` 两个具名实参。
- `World/DungeonEntryMaterialTests.cs:259、284、439、465`：四处构造，各删除 `tower:`、`participation:`。
- `World/DungeonVisitDomainServiceTests.cs:90`：删除 `tower:`、`participation:`。
- `World/HellDungeonEntryTests.cs:311、552`：两处构造，各删除 `tower:`、`participation:`。
- `World/MirrorDungeonEntryTests.cs:213`：删除 `tower:`、`participation:`。
- `CharacterItemUseDomainService` 的构造，以下四处都删除位置实参 `participation` 和 `sessions`：
  - `Game/UseStackableHandlerTests.cs:844`：`NobodyThere…` 和 `Absent<ISelectedSessionDomainService>()`。
  - `Characters/CharacterRepositoryProductsTests.cs:118-119`：同上。
  - `Characters/CharacterIdentityTests.cs:166-167`：同上。
  - `Characters/CharacterItemUseTests.cs:609`：`seats ?? NobodyThere…` 和 `Absent<ISelectedSessionDomainService>()`。`seats` 仍通过 `DungeonParticipationActivityReader(seats ?? …)` 传入。

删除的这些实参原本都是 `Absent`／`NobodyThere`。对应的读取器实参在 spec-005 中已经补上，包装的是同样的 `Absent` 或同一个 owner，所以测试的观测面没有变。

### 表征测试

`git diff -- '*AdmissionCharacterization*'` 为空，零改动。

## 检查结果

环境：Release；`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`。

| 检查 | 结果 |
|---|---|
| `dotnet build Server/86JP.Server.slnx -c Release --no-incremental` | 0 个警告，0 个错误 |
| Application.Tests `Category=Unit` | 1597 例全部通过 |
| Protocol.Tests `Category=Unit` | 1155 例全部通过 |
| Host.Tests `Category=Unit` | 25 例全部通过 |
| Application.Tests `FullyQualifiedName~AdmissionCharacterization`（带 PVF） | 75 例全部通过 |
| Protocol.Tests `FullyQualifiedName~AdmissionCharacterization`（带 PVF） | 45 例全部通过 |
| Protocol.Tests 的 `ActivityAdmissionSourceTests`、`DungeonOwnerRoutingSourceTests`、`CommandHandlerArchitecture` | 15 例全部通过 |
| 新增用例（7＋1） | 8 例全部通过 |
| Application.Tests 全量（带 PVF） | 8190 例：8154 通过，25 失败，11 跳过。25 个失败与 `verification/baseline-failures.txt` 中的 25 个 Application 条目完全一致，没有新增 |
| 三项非 Unit 守护（`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests`） | 21 例，3 例失败，失败内容与基线相同：未分类成员 8 个、`CeraShopRuleService.cs:123`、普查 14 个持有者。Activities 没有新增单例或状态 |
| `python3 -B Tool/ProjectReferences/check.py` | 通过（13 个生产项目、32 条直接引用） |
| Networking 全量 | 按指示未跑，由控制器另行运行 |

## 留给控制器的注意点

- 封印宝藏、赫拉斯、失落之地从完整准入换成了窄入口，构造时会少构造一批 owner。S1 记录过：南部溪谷因为多构造 owner 而改变了 Networking 用例的时序。这次是反方向，少构造，预计不会引入新的时序问题，但需要以控制器的 Networking 运行结果为准。
- 决斗席、个人摊位两个读取器也声明了按角色读取。这只是如实标注它们 owner 的键，目前没有按角色入口的调用方使用它们。
