# TASK-04 — Activities 领域：活动种类、读取器、查询、准入表

## Task Unit Contract

- Revision: 1
- Outcome and references: 新增 `Activities` 领域，供后续迁移单元使用：活动种类、每种活动的只读读取器、完整活动查询（含当前会话限定）、准入表（全部行）、按动作查冲突的入口，以及单元测试与登记。本单元不改任何判定方。Spec RQ-002、RQ-003、RQ-008，AC-003、AC-004、AC-006（登记部分）；Plan T-003。
- Owned boundary: 新增 `Server/src/Dfo.Server.Abstractions/Activities/`、`Server/src/Dfo.Server.Application/Activities/`；`ApplicationModule` 中调用 `AddActivities()` 一行；现有守护登记表（`GameplayWriteEntryTableTests`、`GameplayStateCensusTests` 的 `StatelessEntries`／豁免、`RegistrationArchitectureTests` 等）中为新类型增加的行；新增 `Server/tests/Dfo.Server.Application.Tests/Activities/` 单元测试。
- Required checks: Release 构建 0 警告；Application.Tests `Category=Unit` 全绿（含 `DependencyGraphArchitectureTests`、`RequiredDependencyArchitectureTests`、`RegistrationArchitectureTests`）；三项非 Unit 守护失败身份是基线子集（新类型不出现在未分类清单中）；新单元测试全过。
- Dependencies: TASK-03
- Result review: required — 后续三个迁移单元都依赖这里的种类切分、准入表行与接口；种类或行写错会被迁移照搬，且单元测试只能证明表与查询自洽，证明不了表与 recheck 一致。

## Detailed Plan

### 形状

- Abstractions `Dfo.Server.Abstractions.Activities`：
  - `[Flags] enum CharacterActivity`：`None` 与 Spec「Definitions」表中的种类各一位：`OrdinaryDungeon`、`IllusionTowerDungeon`、`BossTowerDungeon`（占位三模式）、`IllusionTowerSeat`、`BossTowerSeat`、`OrdinaryRun`、`DuelSeat`、`PracticeDuelSeat`、`TradeUnaccepted`、`TradeAccepted`、`StreetAssaultInvitation`、`StreetAssaultBattle`、`PrivateStall`、`ExpertStoreOfSession`、`ExpertStoreOfCharacter`、`RaidRecruitment`；可加组合常量 `Dungeon = 三种占位`。注释写清每位读自哪个 owner 方法与键。
  - `enum ActivityAdmission`：每个动作一个成员（见下表）。
  - `ICharacterActivityQuery { CharacterActivity Of(SelectedSessionIdentity session); }`。
  - `ICharacterActivityAdmission { CharacterActivity? Conflict(ActivityAdmission action, SelectedSessionIdentity session); }`（完整查询＋查表）。
- Application `Activities/`：
  - 每个 owner 一个内部只读读取器（`ICharacterActivityReader`，声明自己负责的种类，`Read(SelectedSessionIdentity)` 只调用 owner 现有查询方法）：占位（`IDungeonParticipationDomainService.Find(c)?.Mode`）、幻影塔座位（`IIllusionTowerDomainService.IsInTower(c)`）、魔塔座位（`IBossTowerDomainService.IsInTower(c)`，不得调用 `Find(session)`）、普通 run（`IDungeonRunQueryDomainService.Find(c)`）、决斗席（`IPvpRoomQueryDomainService.FindSeated(c)`，练习房另置 `PracticeDuelSeat`）、交易（`IPlayerTradeDomainService.Find(s)` 按 `Accepted` 分两位）、街决斗邀请／对局（各自 `Find(s)`）、摆摊（`IPrivateStoreQueryDomainService.Find(c)`）、专家商店（`HasOpenStore(s)`／`HasOpenStore(c)` 两位）、攻坚招募（`IAntonRaidDomainService.IsRecruitingMember(s)`）。
  - 当前会话限定只写一处（例如读取器外层的一个小类型）：`sessions.Find(s.AccountId) == s` 否则 `None`。
  - `CharacterActivityQuery`：组合全部读取器；`CharacterActivityAdmission`：完整查询＋表。
  - `ActivityAdmissionTable`：静态只读数据。每行 `动作 → 冲突种类按先后排列`，行上注释来源 P／Q；`FirstConflict(action, held)` 返回 `held` 中按行顺序最先出现的冲突，否则 `null`。
  - 窄查询：判定方因依赖环不能注入完整查询时，可直接注入所需读取器并经同一限定与同一张表回答（提供一个小的公共入口，如 `ActivityAdmissionTable.FirstConflict(action, gate.Read(session, readers…))`，形状由本单元定）。本单元在 Result 中依构造依赖列出哪些判定方注入完整查询会成环（已知候选：P1 副本准入被魔塔依赖；P2～P4 两塔；P6 摆摊；P10 街决斗邀请），供迁移单元使用。
  - `ActivitiesRegistration.AddActivities()`，在 `ApplicationModule` 中调用。

### 表的行（按 `../admission-recheck.md` §2、§5 填写；同码的冲突先后不影响结果，按原代码顺序写）

| 动作 | 冲突（按先后） | 来源 |
|---|---|---|
| 副本入场 | 三种占位、幻影塔座位 | P1（豁免时改用下一行） |
| 攻坚换图入场 | 幻影塔座位 | P1 豁免分支（豁免判定本身属（b）类，留在 P1） |
| 镜像入场附加 | 普通 run | P1 镜像分支 |
| 幻影塔入场 | 三种占位、普通 run | P2（本塔座位属（c），本事务预留属（a）） |
| 幻影塔预留普通入场 | 幻影塔占位、魔塔占位 | P3（本塔座位属（c）） |
| 魔塔入场 | 普通 run、三种占位 | P4（本塔座位属（c）） |
| 守护祭坛开启 | 普通 run、三种占位、专家商店（本角色） | P5 |
| 摆摊开店 | 专家商店（本会话） | P6（自身已开属（c）） |
| 专家商店开店 | 摆摊、专家商店（本角色） | P7 |
| 转职 | 三种占位、决斗席、交易（已接受） | P9（前三项与交易回不同码） |
| 街决斗邀请 | 决斗席、交易（未接受）、交易（已接受） | P10（双方各问一次；`active` 属（c）） |
| 放弃专职 | 三种占位 | P19 |
| 专职生产 | 专家商店（本角色）、三种占位 | P20 |
| 专家机器维护 | 专家商店（本会话） | P21 |
| 城镇物品动作 | 三种占位 | P22 七处 |
| NPC 商店 | 三种占位 | P23（魔塔商店分支属分派） |
| 召唤 APC | 魔塔占位 | P24 |
| 成长胶囊 | 普通 run | P25 |
| 传送道具 | 普通 run | P26 |
| 副本种类入场预检 | 普通 run | P27（巨龙重挑豁免属（b）） |
| 守护祭坛进度 | 普通 run | P28 |
| 组队请求（决斗席） | 决斗席 | Q1、Q5 |
| 组队（攻坚招募） | 攻坚招募 | Q3、Q5、Q6、Q7 |
| 组队（run） | 普通 run | Q4、Q5 |
| 踢人 | 三种占位 | Q8 |
| 恢复疲劳 | 三种占位 | Q11 |
| 公会志愿变更 | 三种占位 | Q12 |
| 仓库整理 | 三种占位 | Q13 |
| 账号助战选择 | 三种占位 | Q14 |
| 堆叠物品使用 | 练习房席 | Q15 |

P11～P16 只有 owner 自身互斥（（c）类），不需要行；若迁移单元决定让自身互斥也经表回答，届时加行。行名用英文枚举成员，注释写中文来源。

### 测试

`Activities/` 下：每个种类命中与未命中（用 DI 取真实 owner，经公开写方法构造占用，参考 TASK-01、TASK-02 的夹具）；旧会话查询返回 `None`（同一角色先后两个会话，新会话处于某活动）；查询与读取器类型无可变实例字段（反射断言，或由状态普查覆盖）；魔塔座位读取器源码只调用 `IsInTower`；表：每行 `FirstConflict` 的先后与非冲突、每行都有来源注释（可用反射加一张期望表断言行内容，等于把上表固定下来）。按测试是否用 SQLite／PVF 决定 `Category=Unit` 标注。

## Result

- Outcome: done
- Changed（未改任何判定方 P／Q 的代码；守护登记表无需加行，见 Why）：
  - 新增 `Server/src/Dfo.Server.Abstractions/Activities/CharacterActivity.cs`：`[Flags] enum CharacterActivity`（16 个单一种类＋组合常量 `Dungeon`，每位注释写明 owner 查询方法与键、为什么单列）、`ICharacterActivityQuery { CharacterActivity Of(SelectedSessionIdentity session); }`。
  - 新增 `…/Abstractions/Activities/ActivityAdmission.cs`：`enum ActivityAdmission`（30 个动作）、`ICharacterActivityAdmission { CharacterActivity? Conflict(ActivityAdmission action, SelectedSessionIdentity session); }`。
  - 新增 `Server/src/Dfo.Server.Application/Activities/`：
    - `CharacterActivityReaders.cs`：内部接口 `ICharacterActivityReader { CharacterActivity Kinds { get; } CharacterActivity Read(SelectedSessionIdentity); }` 与 11 个读取器（`DungeonParticipationActivityReader`、`IllusionTowerSeatActivityReader`、`BossTowerSeatActivityReader`（只调 `IsInTower`）、`OrdinaryRunActivityReader`、`DuelSeatActivityReader`（练习房同时置 `DuelSeat|PracticeDuelSeat`）、`TradeActivityReader`、`StreetAssaultInvitationActivityReader`、`StreetAssaultBattleActivityReader`、`PrivateStallActivityReader`、`ExpertStoreActivityReader`（两种键各一位）、`RaidRecruitmentActivityReader`）。
    - `CharacterActivityReading.cs`：`CharacterActivityReading`（当前会话限定唯一一处 `sessions.Find(session.AccountId) != session → None`；`Read(session, wanted, readers)`；`Conflict(action, session, params ReadOnlySpan<ICharacterActivityReader> readers)` 即窄入口；`Complete(readers)` 校验读取器恰好各答一次全部种类；`All`）、`CharacterActivityQuery`、`CharacterActivityAdmission`。
    - `ActivityAdmissionTable.cs`：静态只读 `FrozenDictionary<ActivityAdmission, Row>`，`Row(Source, Conflicts)`，30 行，行顺序与冲突先后按本单元计划表；`RowOf`、`FirstConflict`。
    - `ActivitiesRegistration.cs`：`AddActivities()`；每个读取器按具体类型登记一次，并转发进 `ICharacterActivityReader` 集合（完整查询与准入以 `IEnumerable` 整组读取，符合 `RegistrationArchitectureTests`）。
  - `ApplicationModule.cs`：`services.AddParties();` 之后加 `services.AddActivities();`（及一行 using）。
  - 新增测试 `Server/tests/Dfo.Server.Application.Tests/Activities/`：`ActivityAdmissionTableTests.cs`（Unit，34 例）、`CharacterActivityReadingTests.cs`（Unit，17 例）、`CharacterActivityQueryTests.cs`（SQLite，非 Unit，14 例）。
- Why：
  - **准入只读该行的读取器**：参与、两塔、决斗房的查询在可写事务内被读到就会 `Enlist`（空参与者）。完整 `Of` 会全读；准入按行只问行内种类的 owner，答案与「完整查询＋查表」相同（表只看行内种类），且不会让判定方多问它原本不问的 owner。窄入口与完整准入走同一个 `CharacterActivityReading.Conflict`，区别只在调用方手里有哪些读取器；窄调用方若缺某行种类的读取器，按程序错误抛异常，避免「看不到就当没冲突」。
  - **种类切分**：按计划未合并、未再拆。`PracticeDuelSeat` 总与 `DuelSeat` 同时置位，所以「决斗席」行只写 `DuelSeat` 即覆盖练习房（Q1／Q5／P9／P10 现状都用 `IsSeated`／`FindSeated`，含练习房）。两交易位互斥；专家商店本会话开设时两位同置，另一会话的商店只置「本角色」（锁不对称 3）。
  - **守护登记**：新类型都无可变状态（字段只有接口、`ImmutableArray`、`FrozenDictionary`、主构造参数捕获的接口或 `CharacterActivityReading`），状态普查与写入口表看不到它们；若硬加行会被判 stale row。所以 `GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`RegistrationArchitectureTests` 都不需要新增行。
  - **命名**：接口名按合同沿用 `ICharacterActivityQuery`／`ICharacterActivityAdmission`；动作枚举成员 `ActivityAdmission.StreetAssaultInvitation` 与种类 `CharacterActivity.StreetAssaultInvitation` 同名，在 `using static` 下要写全名。
- Checks：
  - `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告、0 错误。
  - `dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --no-build --filter 'Category=Unit'`：1587 通过、0 失败（基线 1536＋本单元 51；含 `DependencyGraphArchitectureTests`、`CommandHandlerArchitectureTests`）。
  - Host.Tests `Category=Unit`：25 通过（含 `RegistrationArchitectureTests`、`RequiredDependencyArchitectureTests`，二者在 Host.Tests 而非 Application.Tests）；Protocol.Tests `Category=Unit`：1149 通过。
  - `FullyQualifiedName~Dfo.Server.Application.Tests.Activities`：65 通过、0 失败（带 PVF、不带 PVF 均通过）。
  - 三项非 Unit 守护（21 例中 3 例失败）：未分类成员 8 个（`EntryService.StageGiantDragonCardExpiry`、`EntryService.WithGiantDragonCards`、`PartyService` 两个利息接口各 3 个）、`CeraShopRuleService.cs:123`、普查 14 个持有者，与基线相同；新类型不在任何违规清单中。
  - `python3 -B Tool/ProjectReferences/check.py`：通过（13 个生产项目、32 条直接引用）。
- Remaining：
  - **依赖环清单**（方法：在生产组合 `ServiceGraph.Production` 上，对每个读取器与 `CharacterActivityReading` 求可达集，判定方或其实现的接口落在某读取器的可达集里，即「判定方 → 完整查询 → 该读取器 → … → 判定方」成环。临时探针测试跑完已删除）：

    | 判定方（实现类型） | 注入完整查询会经哪些读取器成环 | 本判定点要用的行 | 窄入口（读取器组合） |
    |---|---|---|---|
    | P1 `DungeonAdmissionDomainService` | 魔塔座位、决斗席、街决斗邀请、攻坚招募 | DungeonEntry、RaidTransferEntry、MirrorEntry | `CharacterActivityReading`＋`DungeonParticipationActivityReader`＋`IllusionTowerSeatActivityReader`＋`OrdinaryRunActivityReader` |
    | P2、P3 `IllusionTowerDomainService` | 幻影塔座位、魔塔座位、决斗席、街决斗邀请、攻坚招募 | IllusionTowerEntry、OrdinaryEntryReservation | `CharacterActivityReading`＋`DungeonParticipationActivityReader`＋`OrdinaryRunActivityReader` |
    | P4 `BossTowerDomainService` | 魔塔座位 | BossTowerEntry | `CharacterActivityReading`＋`DungeonParticipationActivityReader`＋`OrdinaryRunActivityReader` |
    | P6 `PrivateStoreDomainService` | 决斗席、街决斗邀请、摆摊 | PrivateStoreOpening | `CharacterActivityReading`＋`ExpertStoreActivityReader` |
    | P10 `StreetAssaultInvitationDomainService` | 街决斗邀请 | StreetAssaultInvitation | `CharacterActivityReading`＋`DuelSeatActivityReader`＋`TradeActivityReader` |
    | P22 `CharacterItemUseDomainService`（只此一处） | 决斗席、街决斗邀请 | TownItemAction | `CharacterActivityReading`＋`DungeonParticipationActivityReader` |
    | P25 `GrowthCapsules` | 决斗席、街决斗邀请 | GrowthCapsule | `CharacterActivityReading`＋`OrdinaryRunActivityReader` |
    | P27 `AltarDungeonEngine`、`GoldSilverHornDomainService`、`TournamentDungeonDomainService` | 决斗席、街决斗邀请 | RunKindEntry | `CharacterActivityReading`＋`OrdinaryRunActivityReader` |
    | Q11 承接方 `WeaknessDomainService` | 幻影塔座位、魔塔座位、普通 run、决斗席、街决斗邀请、攻坚招募 | StaminaRecovery | `CharacterActivityReading`＋`DungeonParticipationActivityReader` |
    | Q1、Q3～Q8 若放进 `PartyService` | 幻影塔座位、魔塔座位、普通 run、决斗席、街决斗邀请、攻坚招募 | PartyDuelSeat、PartyRaidRecruitment、PartyRun、PartyMemberRemoval | **窄入口也成环**（所需的决斗席、攻坚招募、run 读取器本身就回到 `PartyService`）。须按计划另建队伍侧准入服务，且不得被任何 owner 依赖；新类型无被依赖方，可注入完整 `ICharacterActivityAdmission` |
    | owner 自身：P11 `StreetAssaultBattleDomainService`、P12 `PlayerTradeDomainService`、P13～P15 `PvpRoomDomainService`、P16 `AntonRaidDomainService` | 各自的读取器（交易还经多条） | 无（（c）类，无行） | 保留 owner 自身互斥 |

    注入完整查询**不成环**：P5／P27／P28 `GuardianAltarDomainService`、P7 `ExpertStoreGameplayDomainService`、P9 `CareerChangeDomainService`、P19 `ExpertJobDomainService`、P20 `ExpertJobProductionOperations`、P21 `EnchanterStoreOperations`／`DisjointerOperations`、P22 其余六处（`EquipmentEmancipate`、`AvatarTreatment`、`InventoryExpansion`、`CargoTransfer`、`AvatarConversion`、`LuckyCharacterPlayer`）、P23 `NpcShopDomainService`、P24／Q15 `ItemUseEffectDomainService`、P26 `TeleportConsumableDomainService`、P27 `SealedTreasure`／`SouthernDale`／`DarkElfRuins`／`HerasDungeon`／`LostLandDungeon`／`GiantDragon`、Q12 `GuildVolunteerDomainService`、Q13 `InventorySortDomainService`、Q14 `AccountStrikerDomainService`。
  - **实测对照**：临时给 `CareerChangeDomainService` 注入 `ICharacterActivityQuery`，`The_production_graph_has_no_loop` 通过（与「不成环」一致）；给 `GrowthCapsules` 注入后该测试 10 分钟未结束（成环时 `ServiceGraph.Production` 解析工厂登记不收敛），已终止；给 `DungeonAdmissionDomainService` 注入时测试工程编译失败（6 个测试文件手工构造它）。三处均已还原，最终 diff 不含判定方改动。
  - **窄入口用法**：判定方注入 `CharacterActivityReading` 与所需读取器的具体类型（均为 Application 内部单例），在原检查位置调用 `activities.Conflict(ActivityAdmission.X, session, readerA, readerB)`，再把返回的种类映射为原拒绝码；同一判定点需要多行时分别调用。P1 的队友手里只有 `CharacterId`，取会话或归入（d）由副本族迁移单元（Plan T-004）决定。
  - **给迁移单元的提示**：
    - Protocol CMD handler 只能注入 Abstractions 中以 `DomainService`／`DomainStore` 结尾的接口（`CommandHandlerArchitectureTests.ProductionCommandHandlers_OnlyTakeDomainShapes`）。`ICharacterActivityQuery`／`ICharacterActivityAdmission` 直接注入 CMD 会被拒；Q12～Q14 的承接服务不成环，可把判定移入这些服务，否则须加具名豁免或改名，由 T-006 决定。
    - 手工构造判定方的测试文件数（迁移补构造参数时要改）：`DungeonAdmissionDomainService` 6、`CharacterItemUseDomainService` 4、`PrivateStoreDomainService` 2、`WeaknessDomainService` 2，`StreetAssaultInvitationDomainService`、`BossTowerDomainService`、`IllusionTowerDomainService`、`AltarDungeonEngine`、`TournamentDungeonDomainService` 各 1。
    - `Of` 在可写事务内会让参与、两塔、决斗房登记空的事务参与者（它们的查询本身就这样）；判定方应走准入（按行只读），不要先 `Of` 再自己查表。

## Quick Review

- 评审对象：TASK-04 合同 Revision 1 的第 1 轮执行结果（上方 Result）；HEAD `66c1184d0` 上的未提交改动：`Server/src/Dfo.Server.Abstractions/Activities/`、`Server/src/Dfo.Server.Application/Activities/`、`ApplicationModule.cs`（+2 行）、`Server/tests/Dfo.Server.Application.Tests/Activities/`。
- 依据：reviewing-work 的 Task Unit 与 Code 准则；spec.md（Definitions、RQ-002、RQ-003、RQ-008、AC-003、AC-004）、plan.md（Approach and Shared Decisions）、admission-recheck.md（§1、§2、§5、§7）、AGENTS.md。评审者独立于实现者，只追加本节。
- 复跑：`dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --filter 'FullyQualifiedName~Dfo.Server.Application.Tests.Activities'`，65 项通过、0 失败。其余检查（Release 0 警告、Unit 全量、非 Unit 守护基线子集）未复跑，以 Result 为准。

```yaml
kind: rks-review
verdict: approved
```

### 核对结论

1. **读取器与 owner 查询**：11 个读取器的方法与键都和 recheck §1、§2 中原判定方用的一致，已逐一对照源码。
   - 占位：`IDungeonParticipationDomainService.Find(c)`，按 Mode 分三位。P9、P19、P20、Q14 的 `dungeons` 都是这个接口。
   - 幻影塔／魔塔座位：只用 `IsInTower(c)`。魔塔读取器不调用 `Find(session)`，有代理测试锁住。
   - run：`IDungeonRunQueryDomainService.Find(c)`，与各子接口共用 `DungeonRunStore` 的实现。
   - 决斗席：`FindSeated(c)`；`IsSeated` 的实现就是 `FindSeated(c) is not null`（`PvpRoomDomainService.cs:102`），事务暂存可见性相同。练习房同时置 `DuelSeat|PracticeDuelSeat`。
   - 交易：`Find(s)` 按 `Accepted` 拆成两位，失效但未关闭的交易照旧算持有。
   - 摆摊：`IPrivateStoreQueryDomainService.Find(c)`，与 P7 注入的接口相同，自带 `IsInWorld` 过滤。
   - 专家商店：`HasOpenStore(s)` 和 `HasOpenStore(c)` 各占一位，都只加锁读取，没有登记副作用。
   - 攻坚招募：`IsRecruitingMember(s)`，不含留席。
   - 读取器在调用方的上下文中同步调用，事务暂存的可见性与原判定方相同。
2. **当前会话限定**：只在 `CharacterActivityReading.Read` 写了一处，判断为 `sessions.Find(session.AccountId) != session → None`。`SelectedSessionIdentity` 是 record，`!=` 按全部字段比较，与 spec 的定义一致。连接已撤销、尚未拆除的会话仍是当前会话，与现状相同。
3. **准入表**：30 行与本单元计划表逐行一致，冲突集合、先后和来源 P／Q 都对得上。这些行也符合 recheck §2 的条件：
   - P1 拆成三行（入场、豁免、镜像）。
   - P2、P4 不含本塔座位，归（c）类；P3 只列塔模式。
   - P5 的商店按角色问，P6、P21 按会话问；P9 只算已接受的交易，P10 两种交易都算。
   - P24 只列魔塔模式，Q15 只列练习房。
   - 同一拒绝码内的先后不影响结果。在 P5、P6、P9 等判定点，表中种类之间夹着非活动前提，拆行或原位调用由迁移单元负责。
4. **准入只读行内读取器**：`Read` 只调用种类与行有交集的读取器，再用 `& wanted` 截取结果。表只看行内种类，所以答案与「完整查询＋查表」相同，有单元测试锁住。这样不会问行外的 owner，也就不会产生新的事务登记。窄调用方缺读取器时抛异常，是正确的选择：静默返回「无冲突」会把漏传读取器变成放行。
5. **依赖环与窄入口**：临时探针已删除，环清单无法复现。但每个窄入口只是把判定方已经注入的 owner 包成读取器，不新增依赖边，所以结论可信。已抽查：P1 已注入 participation、`IIllusionTowerDomainService`、runs；P2／P4 已注入 participation、ordinary；P6 已注入 expertStores；P10 已注入 rooms、trades；P25 已注入 runs。组队侧连窄入口也成环，需要另建准入服务，与 plan 一致。CMD handler 只能注入 `*DomainService` 的提示，对 T-006 有用。
6. **测试**：
   - 每个种类在真实 owner 上都有命中，构造前为 `None` 算作未命中。
   - 旧会话返回 `None`，查询和准入两条路径都测了。
   - 可写事务内能看到暂存，回滚后清空。
   - 表测试反射比对期望表，覆盖每行的先后、行外不冲突、来源格式，以及无可变字段。
   - 两种塔座位只和占位一起测过，没有单独命中的用例（旧代次座位残留的情形）。读取器逻辑只有一行，不构成缺陷。

### 必改项

无。

### 建议项（不阻塞）

- S1 行内不短路：一行内各种类的读取器都会被调用，原判定是 `||` 短路的。例如 P9 在占位命中时原本不会读决斗房和交易，现在会读，可能让决斗房或占位在可写事务内多登记一个空参与者。这和 Result 所说的「不让判定方多问原本不问的 owner」只在行级成立，在行内并不成立。我判断空参与者无害，但建议迁移单元（T-004、T-005）在 Result 中注明，或让准入按行顺序逐个读取，命中即停。按行顺序读取不改变答案。
- S2 当前会话限定的风险点（spec 已有要求，非本单元缺陷，留给迁移单元）：
  - recheck §7 指出，P22 中 `LuckyCharacter`、`ItemUseEffect`、`CharacterItemUse.PlaceAsync(CharacterId)` 判定前不先查 `IsInWorld`。如果旧代次会话的请求能到达这些判定点，现状按角色键会拒绝，限定后会放行。
  - P1 的队友、P27 的入场名单手里只有 `CharacterId`，需要先取当前会话，否则只能归入（d）类。
  - 迁移单元应逐处确认判定对象确实是当前会话，再改用 Activities。
- S3 `ActivityAdmission.StreetAssaultInvitation` 与 `CharacterActivity.StreetAssaultInvitation` 重名，在 `using static` 下容易写错。可以考虑把动作改名，例如 `StreetAssaultInviting`。
