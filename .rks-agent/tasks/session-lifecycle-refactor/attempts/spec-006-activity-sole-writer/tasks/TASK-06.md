# TASK-06 — 切换为只读存储，删除读取器与对照钩子，结构守护

## Task Unit Contract

- Revision: 1
- Outcome and references: 活动查询、准入、按角色入口、组队准入只读活动存储（及会话限定所需的选中会话服务）；读取器类型、对照钩子（`Compared`、`Agree`）与只为读取器存在的窄入口参数删除，窄入口不再有存在理由的判定方改注入完整准入；测试中依赖读取器或派生替身表示占用的改为布置时写存储；新增守护 (a) Activities 生产类型不引用占用 owner 契约，(b) 存储写成员只在登记的 owner 类型中调用、按种类钉住写方（离开编排的 `EndSession` 具名许可）。Spec RQ-005、RQ-009、RQ-010；AC-005、AC-009；Plan T-007。对照提交为 `b9abd4523`（TASK-05）。
- Owned boundary: `Server/src/Dfo.Server.Application/Activities/`；使用窄入口或 `CharacterActivityReading` 的判定方（构造与调用处，不改判定逻辑与拒绝码映射）；`ApplicationModule`／`ActivitiesRegistration`；测试：读取器与对照相关测试的改写、`TestActivities`／`TestRequired.ActivityReading` 等共享辅助、TASK-02 引入的 `IActivityStoreMirror` 与两个派生替身（`DerivedDungeonParticipation`、`ScriptedPvpRooms`）改为布置时写存储、新增两项守护（Application.Tests，`Category=Unit`）。不改准入表、准入表征用例文件（`*AdmissionCharacterization*.cs`）与任何 owner 的写方。
- Required checks: Release 0 警告（`--no-incremental`）；全部测试工程 `Category=Unit` 全绿；三项非 Unit 守护失败身份不超出基线；全部测试工程全量（含 PVF）失败身份都在 `../verification/baseline-failures.txt` 中（已知时序不稳定的单独复跑区分），特别关注 `CeraShopRecipientWireTests`（spec-005 曾因完整准入的构造时序失败）；`git diff e0b8019bf HEAD -- '*AdmissionCharacterization*'` 中测试类文件为空；`check.py` 通过；`git grep` 证明删除的类型无引用。
- Dependencies: TASK-05
- Result review: required — 切换后存储成为唯一回答，任何遗漏的替身或夹具都可能让测试以错误理由通过；守护若写得过宽或扫空，唯一写方无从保证；改动跨十余个判定方的构造。

## Detailed Plan

1. **读取收敛**：`CharacterActivityReading` 改为只依赖 `ISelectedSessionDomainService` 与 `CharacterActivityStore`：
   - `Read(session, wanted)`：会话限定不变（`sessions.Find(session.AccountId) != session` → None），之后 `store.Read(session, wanted)`。
   - `Conflict(action, session)`：会话限定后，按行的冲突先后返回第一个命中种类（读一次存储取行的全部种类，再按行序挑第一个；存储读取无副作用，不再需要逐 owner 短路）。
   - `ConflictOfCharacter(action, character)`：行须全为按角色键种类（否则抛 `InvalidOperationException`，保持 spec-005 的程序错误语义），`store.ReadCharacter`，按行序取第一个。
   - `CharacterActivityQuery`、`CharacterActivityAdmission`、`PartyAdmissionDomainService` 经它回答。
2. **删除**：`ICharacterActivityReader`、`ICharacterKeyedActivityReader`、11 个读取器类与其注册、`Complete`、`RowFor` 中只为读取器存在的检查、`Compared`、`Agree` 与对照调用；`ActivityAdmissionTable` 不动。
3. **判定方**：原来注入 `CharacterActivityReading` 加若干读取器的判定方（spec-005 spec-result「窄入口使用方与理由」所列），改为注入 `ICharacterActivityAdmission`（按会话）；需要按角色入口的保留注入 `CharacterActivityReading`（或在 Abstractions 增加按角色的准入接口，二选一，取改动最小且不泄露内部类型者）。若某判定方注入完整准入仍形成依赖环或组合无法解析，保留其注入 `CharacterActivityReading` 并在 Result 写明原因（交 spec-result 剩余风险）。判定逻辑、调用位置与拒绝码映射不变。
4. **测试**：
   - `CharacterActivityReadingTests`、`CharacterActivityQueryTests`、`CharacterActivityAdmissionByCharacterTests` 等对读取器的测试改为对存储与读取的等价断言（每种活动命中／未命中、旧代次不返回新会话活动、按角色入口拒收按会话键行、查询类型无可变状态）；记录改动类别。
   - `IActivityStoreMirror` 与两个派生替身：删除「查询时写存储」，改为在布置占用处写存储（与 TASK-02 其他替身的做法相同）；受影响的协议测试逐个确认仍以正确理由通过。
   - `TestActivities.Admission`、`TestRequired.ActivityReading`：改为基于存储构造；不再接受 owner 参数的调用方，改为布置时写存储。
5. **守护**（`Server/tests/Dfo.Server.Application.Tests/Activities/ActivitySoleWriterTests.cs` 或相近名，`Category=Unit`）：
   - (a) 反射：`Dfo.Server.Application.Activities` 命名空间生产类型的构造参数与字段类型只允许 `CharacterActivityStore`、`ISelectedSessionDomainService`、`IDomainTransactionAccessor`、Activities 自身类型与基础类型；不得引用盘点 O1～O17 的 owner 契约（可列出禁止的接口名）。含一个违规反例（例如构造一个假类型或对源码文本加入违规依赖后断言被拒）与防空扫（确认扫描到存储与读取类型）。
   - (b) 源码扫描 `Server/src/` 中对存储写成员（`Hold(`、`Drop(`、`EndSession(` 经存储实例）的调用：期望表为「文件（或类型）→ 允许写的种类」，覆盖 11 个 owner 与离开编排；表外文件出现写调用即失败；表内文件写了表外种类即失败（按调用处的 `CharacterActivity.Xxx` 字面识别，识别不出的写法视为违规）。含违规反例（在真实 owner 文件文本中加入写别的种类的调用后被拒）、许可用例与防空扫（扫描到全部表内文件）。
6. 按 Required checks 运行；`CeraShopRecipientWireTests` 若在完整准入下失败，先查是否仍与构造时序有关，再决定保留该判定方窄注入（写明原因）。

记录：Result 中写明删除的类型、各判定方的注入变化（窄入口是否全部删除，未删的原因）、测试改动清单与类别、守护的期望表、检查结论。

## Result

- Outcome: done
- Changed（对照基点 `b9abd4523`；生产 26 个文件，其中删除 1 个；测试修改 28 个、新增 1 个）：
  - **读取收敛**：`Activities/CharacterActivityReading.cs` 改为只依赖 `ISelectedSessionDomainService` 与 `CharacterActivityStore`。`Read(session, wanted)` 先做当前选中限定，再 `store.Read`；`Conflict(action, session)` 先取行（未知行仍抛 `ArgumentOutOfRangeException`），再做会话限定，然后对行的全部种类读一次存储，按行序取第一个命中（`Row.FirstConflict`）；`ConflictOfCharacter(action, character)` 在行含按会话键种类时抛 `InvalidOperationException`，否则 `store.ReadCharacter` 后按行序取第一个命中。`CharacterActivityQuery`、`CharacterActivityAdmission` 只注入 reading；`PartyAdmissionDomainService` 不变（经完整准入）。
  - **删除的类型与成员**：`ICharacterActivityReader`、`ICharacterKeyedActivityReader` 和 11 个读取器（`DungeonParticipation`、`IllusionTowerSeat`、`BossTowerSeat`、`OrdinaryRun`、`DuelSeat`、`Trade`、`StreetAssaultInvitation`、`StreetAssaultBattle`、`PrivateStall`、`ExpertStore`、`RaidRecruitment` 各 `…ActivityReader`），即整个 `CharacterActivityReaders.cs`；`ActivitiesRegistration.AddReader` 及 11 项注册；`CharacterActivityReading` 的 `Complete`、`RowFor`、`FirstConflict`、`ReaderOf`、`Checked`、`Compared`、`Agree`。窄入口 `Conflict(action, session, readers…)` 的读取器参数已删除，`ConflictOfCharacter` 也不再接收读取器。`All` 保留，因为 `CharacterActivityKeys.BySession` 依赖它。`ActivityAdmissionTable` 未改。测试侧删除了 `IActivityStoreMirror` 接口，以及两个派生替身在查询时写存储的逻辑。
  - **判定方注入变化**（调用位置、判定逻辑、拒绝码映射都不变）：

| 判定方 | 原注入 | 现注入 |
|---|---|---|
| `WeaknessDomainService`（Q11） | reading + 占位读取器 | `ICharacterActivityAdmission` |
| `ExpertJobDomainService`（P19） | reading + 占位读取器 | `ICharacterActivityAdmission` |
| `ExpertJobProductionOperations`（P20） | reading + 占位读取器 + 专家商店读取器 | `ICharacterActivityAdmission` |
| `DisjointerOperations`、`EnchanterStoreOperations`（P21） | reading + 专家商店读取器 | `ICharacterActivityAdmission` |
| `ExpertStoreGameplayDomainService`（P7） | reading + 摆摊读取器 + 专家商店读取器 | `ICharacterActivityAdmission` |
| `GrowthCapsules`（P25） | reading + run 读取器 | `ICharacterActivityAdmission` |
| `PrivateStoreDomainService`（P6） | reading + 专家商店读取器 | `ICharacterActivityAdmission` |
| `StreetAssaultInvitationDomainService`（P10） | reading + 决斗席读取器 + 交易读取器 | `ICharacterActivityAdmission` |
| `BossTowerDomainService`（P4） | reading + 占位读取器 + run 读取器 | `ICharacterActivityAdmission` |
| `IllusionTowerDomainService`（P2 按会话；P3 按角色） | reading + 占位读取器 + run 读取器 | `ICharacterActivityAdmission`（P2）＋ `CharacterActivityReading`（P3 按角色） |
| `DungeonAdmissionDomainService`（P1） | reading + 占位、幻影塔座位、run 读取器 | `CharacterActivityReading`（按角色） |
| `CharacterItemUseDomainService`（P22 物品使用地点） | reading + 占位读取器 | `CharacterActivityReading`（按角色） |
| 祭坛、金银角、赫拉斯、失落之地、封印宝藏、南部溪谷、比武大会（P27） | reading + run 读取器 | `CharacterActivityReading`（按角色） |

    **按会话的窄入口已全部删除。** 原因：完整准入现在只依赖存储与会话服务，原来的依赖环（RQ-008）和「部分模块组合无法解析」都不再存在。CeraShop 构造时序问题源于完整准入连带构造全部 owner，这一前提也已消失。南部溪谷原为此保持窄注入，现在只走按角色入口，`CeraShopRecipientWireTests` 在全量和 6 次单独复跑中都通过。**按角色入口保留为注入 Application 内部的 `CharacterActivityReading`**（计划二选一，取了改动最小的一种）：没有在 Abstractions 新增按角色接口，以免把「不做会话限定」的入口暴露给 Protocol。
  - **注释**：凡改动行上的 `spec-005 RQ-008`／`category c/d` 编号注释，以及只为窄入口存在的 remarks，都已删除或改写为可独立读懂的表述。`Abstractions/Activities/CharacterActivity.cs` 枚举 remarks 中「读取在 Application 的 activity readers」一句已失效，改为「由唯一 owner 写入活动存储、存储独自回答」（见偏离）。
  - **守护**（新增 `tests/Dfo.Server.Application.Tests/Activities/ActivitySoleWriterTests.cs`，5 例，`Category=Unit`）：
    - **(a) 依赖守护（反射）**：扫描 `Dfo.Server.Application.Activities` 命名空间的全部类型，包括嵌套类型与编译器生成类型。检查所有构造参数和字段类型，展开数组与泛型参数后逐一比对。允许的只有：`System.*`、两个 Activities 命名空间、`Dfo.Server.Data.*` 值类型、`ISelectedSessionDomainService`、`IDomainTransactionAccessor`，以及 `IDomainTransaction`（存储按事务找回暂存）。另列 O1～O17 的 owner 契约与实现共 35 个类型，断言它们都不在允许范围内；违规信息会标注「an occupancy owner」。
      - 违规反例：注入 `IDungeonParticipationDomainService` 的假类型、持有 `Dictionary<int, IAntonRaidDomainService[]>` 字段的假类型，都会被拒。
      - 防空扫：确认扫描到存储、reading、query、admission 和 PartyAdmission，并确认遇到了存储、会话服务、事务访问器和 `ICharacterActivityAdmission` 这几个依赖。
    - **(b) 写方守护（源码扫描 `Server/src`）**：识别规则如下。
      - 文件中以 `CharacterActivityStore` 声明的名字（参数、字段、局部变量，或 `var x = …CharacterActivityStore…`）上的 `Hold`、`Drop`、`EndSession` 调用都算写调用；任意接收者上、参数带 `ActivityWrite.` 的 `Hold`、`Drop` 也算。注释行跳过，存储自身文件除外。
      - 种类按第一个参数识别：纯 `CharacterActivity.X` 字面组合直接解析；计算出的表达式必须在该文件的具名表里，识别不出就判为违规。
      - 表外文件出现写调用、表内文件写了表外种类、`EndSession` 出现在离开编排之外，都判失败。
      - 使用计算表达式的文件，全文出现的 `CharacterActivity.X` 字面也不得超出本文件种类，以此约束表达式可能代表的值。
      - 整体断言：各文件种类两两不相交且覆盖 16 种；每个表内文件实际写到的种类与表完全相等；`EndSession` 只出现在离开编排；写调用至少 25 处（防空扫）。
      - 反例有 5 个：真实街决斗对局文件写 `TradeAccepted`；`CharacterActivityReading.cs` 经 `store.Drop` 写入；`DungeonRunStore.cs` 用未登记表达式 `kinds`；摆摊文件调用 `EndSession`；决斗房文件出现 `CharacterActivity.RaidRecruitment` 字面。另有离开编排具名许可的用例。
      - 变异检查：在 `AntonRaidDomainService.cs` 把 Hold 的种类改为 `TradeAccepted`，并在幻影塔文件加写 `Dungeon`，守护 2 例失败；已还原。

    守护 (b) 的期望表（路径相对 `Server/src/Dfo.Server.Application/`）：

| 文件 | 允许写的种类 | 具名表达式 |
|---|---|---|
| `World/DungeonParticipationDomainService.cs` | OrdinaryDungeon、IllusionTowerDungeon、BossTowerDungeon | `held`、`CharacterActivity.Dungeon & ~held` → Dungeon |
| `World/IllusionTower/IllusionTowerDomainService.cs` | IllusionTowerSeat | — |
| `World/BossTower/BossTowerDomainService.cs` | BossTowerSeat | — |
| `World/DungeonRunStore.cs` | OrdinaryRun | — |
| `Pvp/PvpRoomDomainService.cs` | DuelSeat、PracticeDuelSeat | `seats`、`held`、`seats & ~held` → 两种座位 |
| `Trade/PlayerTradeDomainService.cs` | TradeUnaccepted、TradeAccepted | `held`、`dropped` → 两种交易 |
| `Pvp/StreetAssaultInvitationDomainService.cs` | StreetAssaultInvitation | — |
| `Pvp/StreetAssaultBattleDomainService.cs` | StreetAssaultBattle | — |
| `PrivateStore/PrivateStoreDomainService.cs` | PrivateStall | — |
| `Sessions/ExpertStoreDomainService.cs` | ExpertStoreOfSession、ExpertStoreOfCharacter | — |
| `Raids/AntonRaidDomainService.cs` | RaidRecruitment | — |
| `Sessions/Lifecycle/SessionDepartureCoordinator.cs` | 仅 `EndSession`（具名许可） | — |

  - **测试改动清单与类别**（RQ-009）：
    - **读取器测试改为对存储与读取的等价断言**：
      - `Activities/CharacterActivityReadingTests` 重写：16 种逐种「写入即命中、仅命中本种、清除即不命中」（经 query 与 reading）；非当前选中（含旧代次）不得任何种类，准入无冲突；按会话键只认精确持有会话，按角色键认角色；准入按行序取第一个命中，行外种类不算；未知行抛错；活动类型无可变状态（保留并更新）。
      - 删除的读取器专属用例：读取器只问 `IsInTower`、占位模式映射、交易按接受拆分、专家商店两键、注册读取器完备、`Complete`、窄入口缺读取器或读取器重叠、只问行内读取器、首个命中后不再问 owner。前四项的口径由各 owner 写方用例（TASK-02～05）与 `CharacterActivityQueryTests` 覆盖；后几项是读取器机制本身，随读取器一起删除。
      - `Activities/CharacterActivityAdmissionByCharacterTests` 重写：按角色时按行序取命中；他人与行外种类不算；行含按会话键种类即程序错误；遍历全表，断言「行可按角色询问 ⇔ 行内全为按角色键种类」；无当前选中而占位仍在的角色仍被拒（原用例保留，去掉读取器参数）。
      - `Activities/CharacterActivityStoreTests` 删除对照钩子用例。
      - `Sessions/ExpertStoreActivityTests.AssertHeld`：原经读取器比较 owner 与存储，现改为直接断言 owner 的 `HasOpenStore` 两键、reading 与存储三者一致。
    - **派生替身改为布置时写存储**：
      - 删除 `IActivityStoreMirror`，以及 `DerivedDungeonParticipation.Find`、`ScriptedPvpRooms.FindSeated` 中的写存储逻辑。
      - `ProtocolAlgorithmFixture.PartyAdmission` 只按 sessions 与存储构造，存储取值依次为：显式提供的、手工 run 的、新建的。
      - `DungeonOwnerRoutingWorld`：塔替身入座时写入「座位＋塔占位模式」；普通 run 布置（`EnterOrdinary`／`EnterOrdinaryParty`）写入 `OrdinaryDungeon`。
      - `PvpRoomInviteTests`：World 持有存储并传给 PartyAdmission，两例布置改为 `SeatElsewhere(session)`，即 `AlsoSeated` 加存储写入。
      - `PartyCommandHandlerTests.Removing_a_member_in_a_run…`：布置 run 后为两名成员写入 `OrdinaryDungeon`。
      - `Support/TowerPresenceProxy`：原来在解析占位注册时把座位挂到存储上，现改为在存储构建时挂接。原写法依赖读取器连带解析占位，切换后不再发生；3 个塔成员用例因此失败，属于夹具问题，修夹具后通过。
    - **共享辅助**：`Support/TestActivities.Admission(current, activities?)` 不再接受 owner 参数，基于存储构造；调用方 `LuckyCharacterEventTests` 改为只传存储。`TestRequired.ActivityReading` 未改。
    - **补构造参数／去读取器参数**：`CharacterIdentityTests`、`CharacterItemUseTests`（另把失效的 `seats` 参数与 `TowerSeat` 替身收为只写存储的静态辅助）、`CharacterRepositoryProductsTests`、`UseStackableHandlerTests`、`WeaknessTests`、`GameplayWriteAssertionTests`、`PrivateStoreVisitTests`（CRLF 保持）、`OccupancyDepartureTests`（含 `.Activities`）、`DungeonVisitTestFactory`、`DimensionDungeonTests`、`DungeonEntryMaterialTests`、`DungeonVisitDomainServiceTests`、`HellDungeonEntryTests`、`MirrorDungeonEntryTests`。这些站点移除的读取器包的都是 `Absent`／`NobodyThere`、新建的空 run 服务，或者与 reading 共用存储的真实 owner，所以占用表达不变。
    - 未改任何 `*AdmissionCharacterization*` 文件，也未改准入表。
- Why：
  - 存储读取无副作用，不再需要「逐 owner 短路、只问行内 owner」的机制；按行序挑第一个命中就是原准入的回答。会话限定仍由 reading 单独做，存储不做。
  - 完整准入已不连带任何 owner，窄入口失去存在理由，因此全部删除。按角色入口保持内部类型，不扩大 Abstractions 面。
  - 守护 (b) 不能用语法树，所以计算种类的写法用「具名表达式＋同文件字面约束」兜底：新增任何识别不出的写法，或在已登记文件中引入外来种类，都会失败，必须改表才能通过。
- Checks（原始输出在 `/private/tmp/claude-501/-Users-puxianguo-project-DNF-JP-86-Server/bd77a8c2-fd2b-4029-95f7-b19912636fc1/scratchpad/spec006/task06/`）：
  - `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告 0 错误（`build.txt`；最终修改后的 `build-final.txt` 同为 0／0）。
  - **全部测试工程 `Category=Unit`**（最终构建）：Application 1650、Protocol 1155、Networking 28、Host 25、Infrastructure 23、HttpApi 1、Pvf 37，全部通过；Persistence 与 DbMigrate 没有 Unit 用例（`unit-*.txt`）。
  - **三项非 Unit 守护**（`guards.txt`）：`GameplayWriteEntryTableTests` 未分类 8 个、`GameplayStateCensusTests` 未登记 14 个、`ItemLifetimeSourceTests` 为 `CeraShopRuleService.cs:123`，与 TASK-05 的 `guards.txt` 逐行相同，唯一差别是扫描文件数 2834 → 2833，因为读取器文件已删除。新增守护 5 例与 `PartyBoundary` 通过。
  - **全量（含 PVF，全部 9 个工程）**，比对 `baseline-failures.txt`（`compare.py`）：
    - 首轮（`full-*.txt`）：Application 30、Protocol 30、Networking 16、Host 3、Persistence 4、Infrastructure 1，其余 0。
    - 基线外失败共 10 例：
      - Persistence 2 例：Theory 参数截断，与 TASK-05 相同，按前缀对应基线第 50、51 行。
      - Application 4 例（塔成员）与 Protocol 3 例（决斗席组队邀请、run 中移除成员）：替身表达占用而存储未写，属于夹具问题，已按上述方式修夹具。
      - `MirrorDungeonEntryTests.Refused_mirror_entry…(boundary: "quota")` 1 例：见下方单独说明。
    - 修正后在最终构建上重跑 Application 与 Protocol 全量（`full2-*.txt`）：Application 26（基线外只剩上述 quota 一例）、Protocol 27（全在基线中），与 TASK-05 的 25／27 相比，只多出该 quota 一例。
    - quota 一例与本改动无关：用例按「UTC+8 当天日期」写入每日次数，而每日重置在 06:00；运行时间在北京时间 00:28～00:33，此时业务日仍是前一天，所以配额未命中。用 HEAD（`b9abd4523`）临时工作树单独复跑该用例同样失败（`head-mirror-quota.txt`，已移除临时工作树），因此判为北京时间 00:00～06:00 窗口内的时间性失败，不在已知时序不稳定名单中。
    - 已知时序不稳定的用例这次没有出现在基线外。
  - `CeraShopRecipientWireTests`：全量通过，单独复跑 6/6 通过（`cerashop.txt`）。
  - `git diff e0b8019bf HEAD -- '*AdmissionCharacterization*'` 与工作区差异都为空。`python3 -B Tool/ProjectReferences/check.py` 通过（`check.txt`）。
  - `git grep` 中 `ActivityReader`、`IActivityStoreMirror`、`Compared`、`Agree`、`Complete(` 在 `Server`、`Document`、`protocol`、`Tool`、`Web` 下没有引用；Activities 生产代码不引用任何 owner 契约或 owner 命名空间。
  - 换行符：`git diff --stat` 与 `--ignore-cr-at-eol` 的统计相同；两个 CRLF 文件（`PrivateStoreDomainService.cs`、`PrivateStoreVisitTests.cs`）仍为 CRLF，新文件为 ASCII／LF。
- Remaining：
  - 偏离计划：
    - `ConflictOfCharacter` 的接受条件按 spec-006 键别定义改为「行内全为按角色键种类」。`ExpertStoreOfCharacter` 在存储中属于按角色键，所以只含它（及摆摊）的行，例如 `ExpertJobCraft`、`ExpertStoreOpening`，现在可以按角色询问；spec-005 时期按读取器划分会判为程序错误。生产中没有按角色询问这些行的调用方，不可观察；新用例遍历全表钉住了这条规则。
    - 改了 Owned boundary 之外的 `Abstractions/Activities/CharacterActivity.cs` remarks 一句，因为删除读取器后这句已失效，只改注释。
    - 测试侧另外调整了 `TowerPresenceProxy`、`DungeonOwnerRoutingWorld`、`PvpRoomInviteTests`、`PartyCommandHandlerTests` 的布置。它们属于「替身表达占用改为布置时写存储」类别，计划没有逐个列出。
  - 生产写方没有发现遗漏：切换后所有基线外失败都归因于测试替身或夹具，或者是与本改动无关的时间窗口失败。
  - 交给后续：quota 用例在北京时间 00:00～06:00 会失败，与活动无关，建议另行修正用例的日期计算，或在 completion-evidence 中注明。守护 (b) 是文本扫描，已知缺口有两处：经非 `CharacterActivityStore` 声明的别名、且不带 `ActivityWrite` 参数的 `EndSession` 调用扫不到；写在同一行尾注释里的写调用会被当作代码。都已在守护注释中说明到「注释行跳过」为止。

## Quick Review

### Independent Quick Review R1

- 评审对象：TASK-06 Result（执行第 1 轮，合同 Revision 1，无修订）；改动为 HEAD `b9abd4523` 之上的未提交工作区（`git diff` 54 个文件，+342／−1040，另新增 `ActivitySoleWriterTests.cs` 与本任务文件）。
- 依据：本文件合同与计划；`../spec.md` RQ-005、RQ-009、RQ-010（AC-005、AC-009）；TASK-02～05 的写入点表；`../verification/baseline.md`、`baseline-failures.txt`；reviewing-work 的 Task Unit 与 Code 评审标准（只看本单元的局部缺陷）。
- 独立复核：
  - 逐行读过 `CharacterActivityReading`、`ActivitiesRegistration`、`CharacterActivityStore` 注释、全部判定方、守护测试与夹具的差异。
  - Release 构建 0 错误。
  - 应用层 Activities、准入表征、塔成员、物品使用、离场相关用例：211 通过，16 跳过（跳过来自未改动的表征文件，原本就跳过）。
  - 协议层 `PvpRoomInviteTests`、`Removing_a_member_in_a_run…`、`DungeonOwnerRouting*`、准入表征、`CeraShopRecipientWireTests`：221 通过，10 失败，失败的全部在 `baseline-failures.txt` 中。
  - 用执行者的 `compare.py` 重新比对 `full*-*.txt`，结论与 Result 一致。

```yaml
kind: rks-review
verdict: approved
```

#### 结论依据

1. **读取收敛**：查询、按会话准入、按角色准入、组队准入都只经 `CharacterActivityStore` 与 `ISelectedSessionDomainService` 回答。
   - `Conflict` 先取行（未知行仍抛错），再做当前选中限定，然后按行序取第一个命中。存储读取无副作用，所以去掉逐 owner 短路后，第一个冲突与原来相同。
   - `Read`、`Conflict` 的限定条件 `sessions.Find(AccountId) != session` 与 spec-005 相同。
2. **按角色入口的接受条件变化（偏离第 1 条）可以接受**：spec RQ-005 原文写的就是「按角色入口只接受全部为按角色键种类的行」。`ExpertStoreOfCharacter` 在存储中按角色键，所以 P7、P20 这类行变为可按角色询问。生产代码中没有调用方这样询问，行为不可观察，新用例遍历全表钉住了这条规则。这是 spec 规定的结果，不算对计划的偏离。
3. **删除彻底**：`git grep` 中 `ActivityReader`、`ICharacterKeyedActivityReader`、`IActivityStoreMirror`、`Agree`、`RQ-008` 在 `Server/`、`Document/`、`protocol/`、`Tool/`、`Web/` 下都已没有引用；`Compared` 只剩无关英文注释；`Complete` 没有残留调用。
4. **判定方只改了注入与调用**：十余个判定方的改动都只是构造参数，以及把 `Conflict(action, s, readers…)` 换成 `admission.Conflict(action, s)` 或 `ConflictOfCharacter(action, c)`；调用位置、条件表达式和拒绝码（例如 GrowthCapsules 的 −6／−7／−8）原样保留。按会话的窄入口已全部删除，按角色入口留在 Application 内部，没有扩大 Abstractions 面。
5. **测试改写在许可类别内，没有发现以错误理由通过的用例**：
   - HEAD 的双读对照覆盖全部 16 种。凡经读取器回答过的种类，都已与存储比对，并在完整测试集上通过。因此只剩「查询时写存储」的两个派生替身会制造假的一致，本单元正是把它们改成了布置时写存储。
   - 首轮全量中 `A_party_invitation_from_or_to_a_seated_character_is_refused`（2 例）与 `Removing_a_member_in_a_run…` 落在基线外，说明这些用例确实依赖占用。修夹具后改为在布置处写 `DuelSeat`、`OrdinaryDungeon` 等，表达的占用与原替身相同，现已通过。
   - 塔夹具改为写「座位＋塔占位模式」，与原派生替身答出的模式一致。
   - `CharacterItemUseTests` 的 `TowerSeat` 仍在存储中写 `IllusionTowerDungeon`。
   - 其余去掉的读取器参数包的都是 `Absent`／`NobodyThere`、空的 run 服务，或者与 reading 共用存储的真实 owner。
6. **两项守护有效**：
   - (a) 列出了 O1～O17 的 35 个 owner 类型，并断言它们都不在允许范围内。两个违规反例（构造参数中的 owner、泛型字段中的 owner）都会被拒；防空扫确认扫描到了存储、会话服务、事务访问器和准入。
   - (b) 期望表与 TASK-02～05 的写入点表逐项一致：12 个文件、16 种、两两不相交且覆盖全部种类。`grep` 结果中，生产代码共 29 处 Hold／Drop 写调用和 1 处 `EndSession`，全部落在表内文件。5 个反例都断言恰好产生一条违规，另有离开编排的具名许可用例，以及「至少 25 处」的防空扫。
7. **准入表征用例零改动**：`git diff e0b8019bf HEAD -- '*AdmissionCharacterization*'` 与工作区差异都为空，涉及 10 个文件。准入表也未改动。
8. **quota 失败的归因可信**：用例第 206 行按「UTC+8 当天日期」写入 `character_mirror_daily`，而每日重置在 06:00。复核时本机为北京时间 00:39，落在这个窗口内。`head-mirror-quota.txt` 显示 HEAD 上同一用例同样失败（1 失败／5 通过）。本单元对该文件的改动只是删掉了读取器构造参数。
9. **换行符**：`--ignore-cr-at-eol` 前后的 `shortstat` 相同。两个 CRLF 文件仍为 CRLF：`PrivateStoreDomainService.cs` 的 CR 行数从 464 变为 461，与删除的 3 行相符；`PrivateStoreVisitTests.cs` 为 267/267。新文件为 ASCII／LF。没有整文件改写。

#### 发现（均不阻塞）

- **F1（不阻塞，守护缺口）**：守护 (b) 只把「本文件声明为 `CharacterActivityStore` 的名字」或「带 `ActivityWrite.` 字面参数的调用」认作写调用。因此在 owner 的 partial 文件中（例如 `AntonRaidDomainService.Rejoin.cs`、`.Combat.cs`，存储字段在主文件声明），以变量传入 `ActivityWrite`，或调用 `EndSession`，都扫不到。目前没有这类写法，Result 的剩余风险里也只写了 `EndSession` 别名一项。建议在守护注释或 spec-result 剩余风险中补上 partial 文件这一点，或者把同一类型的 partial 文件合并进扫描范围。
- **F2（不阻塞，证据边界）**：以下协议用例在基线中就失败，因为夹具构造 `StreetAssaultBattleProjection` 时抛出 `MissingMethodException`，还没到准入就停了：「组队有 run 时申请／邀请」「run 中单人入队」「接受邀请时有人在决斗席」。所以这些路径在去掉镜像替身后没有协议级运行证据，只能依靠应用层与 `PartyAdmissionCharacterizationTests` 的覆盖。这不是本单元引入的问题，但修复那处夹具之后，如果这些用例依赖派生参与登记，需要在布置时写存储。建议在 completion-evidence 中注明。
- **F3（不阻塞，记录口径）**：Result 把按角色入口接受条件的变化列为「偏离计划」，但它其实是 spec RQ-005 的规定。建议在 spec-result 中把它写成「相对 spec-005 的语义变化（按 RQ-005）」，以免后续误读为自由裁量。
