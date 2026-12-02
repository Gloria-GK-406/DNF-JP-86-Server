# TASK-04 — 迁移 L1～L4 到副本离开触发点

## Task Unit Contract

- Revision: 2（控制器处置 task-rework：扩展 Owned boundary，见下方「控制器处置」）
- Outcome and references: 让 L1（EPLP 离开）、L2（放弃）、L3（副本中离队）、L4（回城计时普通分支）只经 `IDungeonDepartureTrigger` 交出离开，并删除这几条路径里对登记表移除、离场 Buff 清除、离场卡牌取消的直接调用。覆盖 RQ-002、RQ-008 中这四条路径的部分；Plan T-003。
- Owned boundary:
  - `Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler.cs`、`GamePartyTransitionCommandHandler.Stages.cs`，以及该处理器的其他 partial 文件（仅限构造参数变化）；
  - `Server/src/Dfo.Server.Protocol/Game/DungeonReturnTimerCommands.cs`；
  - 受构造参数变化影响的测试支撑与驱动，例如 `Server/tests/Dfo.Server.Protocol.Tests/Support/DungeonExitDrivers.cs`、`Server/tests/Support/ProtocolAlgorithmFixture.cs`，以及直接构造这些处理器的测试辅助代码。
  - 修订 2 新增：`Server/tests/Dfo.Server.Application.Tests/Commands/CommandHandlerArchitectureTests.cs` 的 `Exempt` 表中，为 `IDungeonDepartureTrigger` 加一条豁免并写明理由；`Server/src/Dfo.Server.Protocol/Game/TowerReturnCommands.cs` 中 L4 处理器的构造参数。
  - 不改 TASK-01、TASK-02 表征测试的断言，也不改其他既有测试的断言。若某个既有测试需要改断言，停止并在 Blocker 中说明。
- Required checks:
  - Release 构建 0 警告；
  - 三组表征测试类（`DungeonDepartureFinishCharacterizationTests`、`DungeonDepartureCommandFinish`、`DungeonDepartureProtocolCharacterizationTests`）全部通过，且测试文件无 diff；
  - `Category=Unit` 全绿；
  - `git grep` 显示四条路径不再直接调用 `ParticipantDeparted`、`DungeonBuffProjection.ClearAsync`、`cardPresentation.Cancel`／`wipeCards.Cancel`；
  - 新增测试：L1、L4 的结束单元抛错时不触发（可用处理器级测试，加记录型触发点替身）。
- Dependencies: TASK-03
- Result review: required — 这是首次把真实路径切到新机制。帧位置或成员事实一旦给错，只能靠表征测试发现；失败边角上的差异需要独立复核，确认其分类正确。

## Detailed Plan

成员事实与调用位置以 Plan「各路径的调用方式」为准，下面只补充执行细节。

- **L1**（`GamePartyTransitionCommandHandler.cs`，约 245-271 行）：
  - 删除单元前的卡牌循环。
  - 结束单元返回后，按以下规则构造成员，然后立即 `await departures.DepartAsync(new(currentRun.RunId, DungeonDepartureReason.PartyReturn, currentRun, members), ct)`：
    - `returning` 中的每个成员：会话取其会话，`Ended` 取 `endedCharacters` 是否包含该成员；
    - 在 `ended` 中但不在 `returning` 中的角色：会话取 `registry.Find(run)` 中同角色的冻结会话，取不到则为空，`Ended=true`。
  - 调用之后保留原有的 `!runEnded` 提前返回、`returning.RemoveAll` 与发起者检查。
  - 删除原 Buff 循环。
  - `registry` 字段若仍被处理器的其他代码使用（例如 `SettleAltarExitAsync` 中的 `AltarTransitionProjection.Participants`），保留它的读取用途。
- **L2**（约 388-404 行）：删除单元前的 `cardPresentation.Cancel`。单元返回后调用一次触发点，原因 `GiveUp`，成员 `(session.CharacterId, session, gaveUp.Ended)`，快照为 `currentRun`。调用位置在原 `if (ended)` 块的位置，之后才是组队投影。
- **L3**（`Stages.cs`，约 492-497 行）：在原条件成立时调用触发点，原因 `PartyLeave`，成员 `(departing, Ended=true)`，快照为 `departingRun`。
- **L4**（`DungeonReturnTimerCommands.cs`，约 59-74 行）：在 `ended` 非空后调用触发点，原因 `ReturnTimer`，成员为 `frozen` 中的每个会话，`Ended` 为该会话的角色是否在 `ended.Participants` 中，快照为 `ended`。删除原卡牌、登记表、Buff 循环；`recipients` 的计算保留，用于返回值。
- **构造参数**：注入 `IDungeonDepartureTrigger`；`IDungeonCardPresentationControl` 若已无其他用途则移除；`wipeRegistry` 仍用于 `Find` 时保留。
- **测试驱动**：处理器级驱动按类型补依赖时，需要提供真实的 `DungeonDepartureCoordinator` 与三个真实参与者，并让它们使用驱动所给的登记表、卡牌控制、会话目录和发件箱。这样，既有处理器级测试对登记表和帧的断言才能保持不变。实现方式建议在测试支撑中加一个工厂方法（例如 `ProtocolAlgorithmFixture.Departures(registry, sessions, outbox, cards?)`），由各驱动调用。
- **失败边角差异**（在 Result 中逐项列出，并说明为什么只在失败边角出现）：
  - (a) L1、L2 的卡牌取消改到单元提交之后，单元抛错时不再取消；
  - (b) 某一收尾失败时，其余收尾仍会执行；
  - (c) L1 中「已结束但不在回城成员内」的角色（例如其当前视图加载失败或位置缺失）：若会话在世，会多出一次 Buff 清除；同时会多出一次卡牌取消（来自 TASK-03 评审 S1）。
  - 若发现成功路径上有任何可观察差异，立即停止并写 Blocker。

## Result

- Outcome: done（执行轮次 1 遇到的阻塞已由控制器处置解决，见下方「控制器处置」；原阻塞说明保留在本文件末尾「执行轮次 1 的阻塞」）

Changed：
- `Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler.cs`：注入 `IDungeonDepartureTrigger`（字段 `dungeonDepartures`，避免与已有的 `Departures` 属性同名），移除 `IDungeonCardPresentationControl`（迁移后已无其他用途）；`registry` 仍保留，供 `SettleAltarExitAsync` 读取 `AltarTransitionProjection.Participants`，并在 L1 读取冻结受众。
  - L1：删除单元前的卡牌循环、单元后的 `ParticipantDeparted` 与之后的 Buff 循环；单元返回后立即调用触发点，原因 `PartyReturn`，快照为 `currentRun`。成员由新私有方法 `PartyReturnMembers` 构造：回城成员（`Ended` = 在结束集合中），加上结束集合中不在回城成员内的角色（会话取 `registry.Find(run)` 中同角色的会话，取不到为空，`Ended=true`）。调用位于 `!runEnded` 提前返回之前；`returning.RemoveAll`、发起者检查与再挑战意图恢复保持原位。
  - L2：删除单元前的 `cardPresentation.Cancel` 与 `if (ended)` 块；单元返回后无条件调用一次，原因 `GiveUp`，成员 `(session, Ended=gaveUp.Ended)`。之所以无条件调用：现状的卡牌取消也不看 `Ended`。登记表与 Buff 则由参与者按 `Ended` 筛选，与原 `if (ended)` 等价。组队投影仍在其后。
- `GamePartyTransitionCommandHandler.Stages.cs`（L3）：在原条件成立时调用，原因 `PartyLeave`，成员 `(departing, Ended=true)`，快照为 `departingRun`。
- `DungeonReturnTimerCommands.cs`（L4）：字段 `wipeCards` 换成 `wipeDepartures`；删除卡牌、登记表与 Buff 循环；`ended` 非空时调用，原因 `ReturnTimer`，成员为 `frozen` 的每个会话，`Ended` 表示其角色在 `ended.Participants` 中，快照为 `ended`。`recipients` 的计算方式不变，仍用作返回值。
- `TowerReturnCommands.cs`：只改 `TowerReturnCommandHandler` 的构造参数（`IDungeonCardPresentationControl cards` 换成 `IDungeonDepartureTrigger departures`）。它是 L4 处理器的另一个 partial 文件，构造函数在这里。合同为 `GamePartyTransitionCommandHandler` 写的「其他 partial 文件（仅限构造参数变化）」，本单元按同一口径用于 L4 处理器，属于偏离，需复核时确认。
- 测试支撑：
  - `Server/tests/Support/ProtocolAlgorithmFixture.cs`：`Create<T>` 遇到未提供的 `IDungeonDepartureTrigger` 参数时，构造真实的 `DungeonDepartureCoordinator` 与三个真实参与者，并且与组件本身共用同一个登记表、会话目录、发件箱（优先取组件已解析的实参），卡牌控制取测试提供的实例。新增工厂 `Departures(params object?[])`，供直接构造处理器的测试使用；原有参数解析逻辑抽成 `Argument`，行为不变。这样，所有经 `Create` 构造的驱动（`DungeonExitDrivers`、`TowerAlgorithmDrivers`、`PartyMutationTestDriver`、`ExactTowerPhysicalClosureTests`）都不需要改动。
  - `Server/tests/Dfo.Server.Protocol.Tests/Game/DungeonClear/LeaveDungeonTests.cs`：`ExitBusHandler` 用位置参数直接构造处理器，需要把卡牌控制参数换成 `ProtocolAlgorithmFixture.Departures(registry, selected, outbox)`，并让处理器与触发点共用同一个 `GameOutboxFixture`。断言未改。
- 新增测试 `Server/tests/Dfo.Server.Application.Tests/World/DungeonDepartureTriggerRollbackTests.cs`（4 个，Unit，经生产容器，触发点替换为记录型替身）：
  - L1 的 `EndWholeRunAsync` 抛错时，触发点未被调用，登记表保持两人；
  - L4 的 `TryEndPartyWipeAsync` 抛错时，触发点未被调用，登记表保持两人；
  - 两条对照：单元成功时各触发一次，原因、run、快照与成员事实正确。对照用来证明替身确实接入了容器。
  - 变异自检：把 L1、L4 的触发调用临时移到单元之前，4 个测试全部失败；已还原。

Checks（控制器补上豁免条目后重跑）：
1. `dotnet build Server/86JP.Server.slnx -c Release`：0 警告，0 错误。
2. 表征测试过滤：Application 40 个全部通过（连同新测试共 44 个）；`git diff --stat` 中三个表征测试文件无改动。
3. `Category=Unit`：全部「已通过!」——Pvf 37、HttpApi 1、Infrastructure 23、Networking 28、Host 25、Protocol 1144、Application 1420。另加了 `CommandHandlerArchitectureTests` 的 `IDungeonDepartureTrigger` 豁免条目，该条目由控制器添加。
4. `git grep -n "ParticipantDeparted\|ClearAsync\|\.Cancel(" -- Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler*.cs Server/src/Dfo.Server.Protocol/Game/DungeonReturnTimerCommands.cs`：无任何命中（退出码 1）。
5. 三项守护：21 个中 3 个失败，失败身份与 `verification/baseline.md` 完全相同：未分类成员 8 条（`EntryService` 2、`PartyService` 6），NOT LISTED 1 条（`CeraShopRuleService.cs:123`），普查违规 14 个（名单相同）。

失败边角差异（按 Plan 逐项列出）：
- (a) L1、L2 的卡牌取消从单元之前移到单元返回之后。单元抛错（回滚）时不再取消卡牌。只在失败边角出现，因为单元成功时，取消仍发生在本命令的同一作业内，而且早于任何帧与投影交付。卡牌取消只影响尚未到期的翻牌展示；同一命令在单元之后才可能产生可观察的展示。
- (b) 某一收尾失败时，其余收尾仍会执行，编排方在全部执行后再抛出。现状是顺序执行，前一步抛错时后续步骤直接跳过。成功路径上没有收尾失败，所以差异只在失败边角出现。另外，L1～L4 现状中收尾的相对顺序是「卡牌 → 登记表 → Buff」（L1、L2）或「卡牌与登记表交替 → Buff」（L4），新顺序是「Buff → 卡牌 → 登记表」。卡牌取消不产生帧；Buff 在 PartyReturn、GiveUp、PartyLeave 下不读冻结受众，在 ReturnTimer 下读到的是移除前的受众（与现状读 `frozen` 等价）；登记表移除也不产生帧。因此成功路径上的帧序与收尾对象不变，40 个表征测试全部通过可以佐证。
- (c) L1 中「已结束但不在回城成员内」的角色（不在世，或当前视图、位置读取失败，而 `EndWholeRunAsync` 仍释放了他们）：会多出一次卡牌取消（TASK-03 评审 S1）；若其冻结会话仍在世，还会多出一次 Buff 清除。只在失败边角出现，因为成功路径上回城成员必然覆盖结束集合：成员都在世，视图与位置都能读到时，全员都在 `returning` 中。至于会话不在世的情况，Buff 参与者本就跳过，卡牌展示也无处投递。登记表移除不受影响：现状也对整个结束集合移除。
- 另一个同类边角，一并列出：现状 L1 的 Buff 清除位于「发起者仍在 `returning` 中」检查之后；新机制在该检查之前就清除已结束成员的 Buff。发起者本身是 `currentRun` 的参与者，`EndWholeRunAsync` 结束整个 run 时必然也释放发起者，所以「其他人结束而发起者未结束」在成功路径上不可达。

Remaining：
- 合同要求独立的 Result review。
- L5～L10、`IDungeonRunProjectionDomainService`、`IDungeonRunParticipantDepartureSink`、`DungeonBuffProjection.ClearAsync` 按计划保留，未改动。


### 返工轮次 2（回应 Result Review 必改点）

- 修正：在 `DungeonReturnFailureIsolationTests.cs`（两处）、`WorldMaintenanceFailureIsolationTests.cs`、`AltarProjectionFailureTests.cs` 的测试容器中，给自建的 `DungeonRunDeliveryRegistry` 实例加上具体类型注册。这样接口与具体类型指向同一实例，参与者移除登记时落在测试观察的那个实例上。断言未改。生产容器原本就以具体类型为准，再把接口转发过去，行为不受影响。
- 补充检查：
  - Release 构建 0 警告；
  - 在 `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf` 下跑 Application 与 Protocol 两个测试项目的全量测试，失败分别为 25 个和 27 个；失败身份与 `verification/baseline-failures.txt` 比对（`comm -23`），没有新增失败。

## 控制器处置

- 决定：task-rework（合同修订 2）。
- 理由：
  - 阻塞点只是架构守护的豁免表缺少新契约。被替换掉的 `IDungeonCardPresentationControl` 原本就靠同一张表的豁免注入；新触发点同样是窄端口，只交出离开事实，不提供事务、发件箱或调度。所以加这一条豁免与该守护的意图一致，不放宽可注入能力的种类。
  - `TowerReturnCommands.cs` 是 L4 处理器的 partial 文件，按「仅限构造参数变化」的同一口径纳入。
  - 这两项都不改变 Spec 边界或共享契约。
- 返工轮次 2 的补充授权（同为 task-rework）：Result Review 必改 1 涉及的 4 处测试容器注册（`DungeonReturnFailureIsolationTests.cs` 两处、`WorldMaintenanceFailureIsolationTests.cs`、`AltarProjectionFailureTests.cs`）纳入本单元边界，只允许增加具体类型注册，不允许改断言。
- 执行：控制器补上豁免条目（文本采用 Blocker 中已验证的那条），然后重跑 Required checks。原 Blocker 已解决，完成后把它转为 Result。

## 执行轮次 1 的阻塞（已解决）


- Outcome: blocked（迁移已完成并留在工作区未提交；只剩一项需控制器授权的越界改动）
- 阻塞点：`Category=Unit` 中 `CommandHandlerArchitectureTests.ProductionCommandHandlers_OnlyTakeDomainShapes` 失败，违规为：
  - `GamePartyTransitionCommandHandler(IDungeonDepartureTrigger departures)`
  - `TowerReturnCommandHandler(IDungeonDepartureTrigger departures)`
- 原因：该测试只允许命令处理器注入 Abstractions 中以 `DomainService`／`DomainStore` 结尾的接口，其余类型必须登记在测试内手工维护的 `Exempt` 表中并写明理由。Plan「层次与位置」有意把触发点命名为 `IDungeonDepartureTrigger`（「名称不带 DomainService，表明它不是领域服务」），而 Plan 与本单元合同都没有安排这条豁免。被替换掉的 `IDungeonCardPresentationControl` 正是靠同一张表的豁免注入的；spec-001 的 `ICommandSessionDeparture` 也是由其 Plan 明确安排后登记的。
- 为什么停下：`Server/tests/Dfo.Server.Application.Tests/Commands/CommandHandlerArchitectureTests.cs` 不在 Owned boundary 内，且修改 `Exempt` 表等于放宽一条既有架构规则的可接受范围，不属于「测试支撑或驱动」。按合同，这类改动需要控制器决定。这不是成功路径行为差异：表征测试 40 个全部通过，测试文件无 diff。
- 已验证的解法（探查后已还原，未留在工作区）：在 `Exempt` 表中加一条
  `[typeof(Dfo.Server.Abstractions.World.IDungeonDepartureTrigger)] = "仅在域离场单元返回后交出副本离开事实，由协议参与者执行既有登记表移除、Buff 清除与翻牌取消；不提供事务、发件箱或任意调度。",`
  加入后 Application `Category=Unit` 1420 个全部通过。TASK-05（L5～L9）的处理器也会注入同一契约，同样依赖这一条。
- 备选方案：把契约改名为 `…DomainService`。这与 Plan 的命名决定冲突，不建议采用。


## Result Review

### Independent Quick Review — 轮次 1

```yaml
kind: rks-review
verdict: changes_required
```

- 评审对象：合同修订 2；执行轮次 2（控制器处置后的 Result）；改动为 HEAD `c2dd9ab6c` 之上的未提交 diff（4 个生产文件、`ProtocolAlgorithmFixture.cs`、`LeaveDungeonTests.cs`、`CommandHandlerArchitectureTests.cs` 一行豁免）及新文件 `DungeonDepartureTriggerRollbackTests.cs`。
- 依据：reviewing-work 的 Task Unit 与 Code 准则；plan.md「层次与位置」「各路径的调用方式」；spec.md 现状收尾矩阵 L1～L4、RQ-002、RQ-008；`verification/baseline.md` 与 `baseline-failures.txt`；对照 `git show HEAD:` 原代码逐行推演。
- 复核运行：`--filter 'FullyQualifiedName~DungeonDeparture|FullyQualifiedName~DungeonReturnFailureIsolationTests'`，结果 59 个通过、2 个失败；另跑 Application.Tests 与 Protocol.Tests 全量（不加过滤）。

#### 必改

1. **既有测试回归：`DungeonReturnFailureIsolationTests.A_failed_ordinary_return_member_does_not_block_the_next_member_or_next_run_and_the_next_tick_does_not_replay(cleared: False/True)` 现在失败**。断言在第 103 行：`Assert.Empty(registry.Find(run))` 失败，登记表里仍有两名成员。这两个用例不在 `baseline-failures.txt` 中；该类没有 `Category=Unit` 标记，所以 Result 的 Required checks 没有覆盖到它。
   - 原因：这个测试只把自建的 `registry` 注册成 `IDungeonRunProjectionDomainService`。L4 处理器从这个实例读取冻结受众；而三个参与者依赖的是具体类型 `DungeonRunDeliveryRegistry`，容器解析出的是生产注册里另一个新建的单例。结果登记表移除落到了另一个实例上，Buff 参与者的受众检查也读的是那个空实例。生产环境中接口经工厂映射到同一个具体单例，所以生产行为不变。这是测试装配分叉，不属于成功路径行为差异，但它违反了合同「不改其他既有测试的断言，也不得让既有测试失败」和 Spec 的全量基线门槛（失败身份必须是基线的子集）。
   - 最小修正：不改断言，只改装配。在 `DungeonReturnFailureIsolationTests` 两处（第 52、145 行）把自建实例同时注册为具体类型，例如加 `services.AddSingleton(registry);`，或改为只注册具体类型，由生产工厂映射接口。同样的分叉模式还出现在 `WorldMaintenanceFailureIsolationTests.cs:61` 和 `Protocol.Tests/Game/Altar/AltarProjectionFailureTests.cs:100`。它们目前虽然通过，但可能掩盖登记表与 Buff 收尾，应一并修正。这些文件不在 Owned boundary 内，需控制器按「受构造／依赖变化影响的测试支撑」口径授权（修订 3），或明确这一处置。
   - 补充检查：Required checks 增加 Application.Tests、Protocol.Tests 的全量运行，并与 `baseline-failures.txt` 比对失败身份；至少要覆盖所有经生产容器驱动 L1～L4 的非 Unit 测试。本次评审环境缺 PVF，全量中其余多出的失败都是 `Script.pvf was not found` 一类，或与本改动无关的模块（技能成长、消耗品、心情等），无法归因到本单元。执行方应在含 PVF 的基线环境中复跑确认。

#### 已确认无问题（重点 1～5）

- **重点 1：L1～L4 成功路径复现**
  - L1：成员为 `returning`（`Ended` = 在结束集合中），加上结束集合中不在回城成员内的角色，会话取冻结会话或空。登记表移除对 `Ended` 成员执行，正好等于原「结束集合全员」。Buff 只对 `Ended`、有会话且在世的成员执行，成功路径上等于原「RemoveAll 后的 returning」。卡牌对全部回城成员取消，与原来一致。调用位于 `!runEnded` 之前；释放集合为空时只取消卡牌，与 Spec 边角说明一致。Buff 帧仍早于 XO-2 同伴帧与发起者应答，且两者之间没有其他帧登记。协调器用的是同一个单例 `IGameCommandOutbox`，以 `new(frames, [])` 登记，与原 `ClearAsync` 相同。
  - L2：卡牌不论 `Ended` 都取消；登记表与 Buff 只在 `Ended` 时执行；仍在组队投影之前，与原来一致。
  - L3：`Ended=true`，原因 `PartyLeave` 不取消卡牌，与原矩阵「不执行」一致。
  - L4：登记表与卡牌对全部冻结会话执行，Buff 只对 `Released` 的成员执行，快照为 `ended`，返回值不变。Buff 参与者另做的冻结受众检查读的是移除前的登记表；单元期间登记表不会变化，所以与原先直接用 `frozen` 等价。
- **重点 2：失败边角分类正确**
  - (a) 我另外核对了卡牌计时器的竞态：如果翻牌计时恰好在单元 await 期间到期、命令已入队，新顺序下取消发生在入队之后。但 `GameCardCommandHandler` 处理 `DungeonCardLayoutCommand`／`DungeonCardAutoFlipCommand` 时先检查 `PendingCancellation.IsCancellationRequested`，因此成功路径上不可观察。
  - (b) 正确。
  - (c) 断线时会话离开流程已释放该角色，因此成功路径上的成员都在 `returning` 中；只有视图或位置读取失败、账号不符等失败分支才会出现这种角色。
  - 「发起者检查前后」：发起者是 `currentRun` 的参与者，整个 run 结束时必然一并释放，不可达。
  - 未发现遗漏的成功路径差异。
- **重点 3：测试支撑**：`ProtocolAlgorithmFixture` 优先取组件实际拿到的实参，`Default<IDungeonRunProjectionDomainService>` 本身就是具体登记表，所以经 `Create` 构造的驱动能共享同一实例。`LeaveDungeonTests` 只改构造、共用同一 outbox，断言没有改动。三个表征测试文件无 diff。
- **重点 4：回滚测试**：抛错用例断言 `ends == 1`（单元确实执行并抛错）、触发点替身无调用、登记表仍有两人；对照用例证明替身确实接入了容器，并核对原因、快照与成员事实。再加上 Result 记录的变异自检，足以证明「单元抛错不触发」。
- **重点 5：豁免条目**：与被替换的 `IDungeonCardPresentationControl` 豁免同类，都是只交出事实的窄端口，不提供事务、发件箱或调度，理由恰当。`TowerReturnCommands.cs` 的构造参数变化已由修订 2 授权。

#### 建议（可选）

- `ProtocolAlgorithmFixture.Departures`：组件的登记表实参不是 `DungeonRunDeliveryRegistry` 时，现在会静默新建一个登记表，与上面必改 1 是同一类分叉。建议改为直接抛错。另外，卡牌控制取的是 `FirstOrDefault`，而原处理器参数解析用的是 `LastOrDefault`，建议统一。

### Independent Quick Review — 复审（轮次 2）

```yaml
kind: rks-review
verdict: approved
```

- 评审对象：返工轮次 2，即当前工作区（HEAD `c2dd9ab6c` 加未提交 diff），新增改动为 4 处测试容器注册。
- 必改 1 已解决：
  - `DungeonReturnFailureIsolationTests.cs` 两处、`WorldMaintenanceFailureIsolationTests.cs`、`AltarProjectionFailureTests.cs` 各只加了一行 `services.AddSingleton(registry);`。现在具体类型与接口指向同一实例，断言没有改动，生产代码也没有新增改动。
- 独立复跑：
  - Release 构建 0 警告、0 错误。
  - 设 `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，跑 Application、Protocol 全量测试：失败分别为 25 和 27，失败身份逐条与 `verification/baseline-failures.txt` 比对，没有新增。
  - `DungeonReturnFailureIsolationTests`、`WorldMaintenanceFailureIsolationTests`、`AltarProjectionFailureTests`、`DungeonDeparture*` 都不在失败名单中。
- 首轮其余结论（重点 1～5）不受这次返工影响，维持原判。
- 残留（非阻塞）：
  - 文件中「控制器处置」小节仍写着合同修订 2。这 4 个测试文件的越界授权建议由控制器补记到合同里（修订 3 或处置说明）。
  - 首轮的可选建议（fixture 静默新建登记表的问题）仍可选。
