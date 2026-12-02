# TASK-07 — 收缩：删除冒名契约 `IDungeonRunProjectionDomainService` 与残留旧入口

## Task Unit Contract

- Revision: 1
- Outcome and references: 删除 Abstractions 中的 `IDungeonRunProjectionDomainService`。`DungeonRunDeliveryRegistry` 不再实现任何 Abstractions 契约，删除其 `ParticipantDeparted`；Protocol 中原经该契约查找、登记的消费方改为直接注入 `DungeonRunDeliveryRegistry`。删除已无调用方的 `DungeonBuffProjection.ClearAsync`。产出 `git grep` 证据。覆盖 RQ-002（残留调用的证据）、RQ-007、AC-002、AC-006；Plan T-006。
- Owned boundary:
  - 生产代码：
    - 删除 `Server/src/Dfo.Server.Abstractions/Networking/IDungeonRunProjectionDomainService.cs`。
    - `DungeonRunDeliveryRegistry.cs`：去掉接口实现与 `ParticipantDeparted`，名称与命名空间不变。可见性优先改为 `internal`；若有测试程序集无法访问内部类型而编译失败，保留 `public`，并在 Result 中说明原因。
    - `DungeonsRegistration.cs`：删除接口转发登记。
    - Protocol 中全部消费方：仅改构造参数与字段类型。
    - `DungeonBuffProjection.cs`：删除 `ClearAsync`。
  - 测试：
    - 所有引用该接口的测试与测试支撑：改为使用登记表具体类型，或删除接口注册行。
    - `CommandHandlerArchitectureTests` 的 `Exempt` 表：为 `DungeonRunDeliveryRegistry` 加一条豁免并写明理由。先例是已有的 Protocol 具体投影类型豁免，例如 `DungeonTownReturnProjection`。
    - `GameplayWriteEntryTableTests` 中登记表的成员分类：去掉已删除的 `ParticipantDeparted`，其余分类保持不变。
  - 不改任何测试断言的行为含义；表征测试文件不得有 diff。
- Required checks:
  - Release 构建 0 警告；
  - 三组副本表征测试与 `SessionDepartureCharacterizationTests` 通过，且无 diff；
  - `Category=Unit` 全绿；
  - PVF 下 Application、Protocol 两个项目全量测试的失败身份是基线的子集；
  - 三项守护的失败身份不超出基线，且写入口表中登记表的分类仍存在；
  - `python3 -B Tool/ProjectReferences/check.py` 通过；
  - `git grep` 证据（全文贴入 Result）：
    - `git grep -n "IDungeonRunProjectionDomainService\|IDungeonRunParticipantDepartureSink" -- Server` 无命中；
    - `git grep -n "ParticipantDeparted" -- Server` 无命中；
    - `git grep -n "ClearAsync" -- Server/src/Dfo.Server.Protocol/Game/CharacterBuffs` 无命中；
    - `git grep -n "RemoveParticipant(" -- Server/src` 只出现在登记表与登记表参与者中；
    - `git grep -n "DungeonBuffProjection.ClearFrames\|ClearFrames(" -- Server/src` 只出现在 Buff 参与者与投影定义中；
    - `git grep -n "\.Cancel(" -- Server/src/Dfo.Server.Protocol` 中的卡牌取消，只出现在卡牌参与者与非离场场景（`GameCardCommandHandler` 等）；
    - `git grep -n "DepartAsync(new" -- Server/src` 等方式列出触发点的全部调用方，应恰好对应 L1～L10 十处，其中 L5 每个前一 run 一次调用，按调用位置计一处。
- Dependencies: TASK-06
- Result review: not-required — 本单元是纯机械收缩：删除接口、替换类型、删除死代码。错误会直接表现为编译失败或测试失败，Required checks 中的构建、全量测试与 `git grep` 都能暴露；完整结果还会在 Spec 级独立评审中复核。

## Detailed Plan

1. 先用 `git grep` 列出全部引用。
2. 修改生产消费方。各处字段名可以保留，类型改为 `DungeonRunDeliveryRegistry`。
3. 删除接口，修改登记表与注册。
4. 删除 `ClearAsync`。
5. 修改测试与测试支撑：
   - 测试容器中接口与具体类型的成对注册，只保留具体类型那一行；
   - 用位置参数构造的驱动改传登记表实例。
6. 补上架构守护的豁免，并更新写入口表分类。
7. 跑 Required checks，收集 `git grep` 证据。

若任一既有测试必须改断言才能通过，停止并写 Blocker。

## Result

- Outcome: done

Changed：
- 删除 `Server/src/Dfo.Server.Abstractions/Networking/IDungeonRunProjectionDomainService.cs`。
- `Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonRunDeliveryRegistry.cs`：类型声明去掉接口实现，删除 `ParticipantDeparted`；名称、命名空间 `Dfo.Server.Protocol.Game.Dungeons`、`Register`／`Find`／`RemoveParticipant` 不变。可见性保留 `public`，原因见「偏离」。
- `Server/src/Dfo.Server.Protocol/Game/Dungeons/DungeonsRegistration.cs`：删除接口到具体登记表的转发登记，以及随之不再使用的 `using Dfo.Server.Abstractions.Networking;`。具体类型 `TryAddSingleton<DungeonRunDeliveryRegistry>()` 保留。
- `Server/src/Dfo.Server.Protocol/Game/CharacterBuffs/DungeonBuffProjection.cs`：删除 `ClearAsync`，以及随之不再使用的 `using Dfo.Server.Abstractions.Sessions;`。`ClearFrames` 等其余成员不变。
- Protocol 消费方 19 个文件，只把构造参数或字段类型从接口换成 `DungeonRunDeliveryRegistry`，参数名与字段名不变：`Altar/AltarDeadlines.cs`、`Altar/GameAltarCommands.cs`、`AltarTransitionProjection.cs`、`AntonRaid/AntonRaidDeadlines.cs`、`CardReward/GameCardCommandHandler.cs`、`CharacterDeath/GameCharacterDeathCommandHandler.cs`、`CharacterDeath/GameUseRevivalCoinCommandHandler.cs`、`DungeonEntry/GameSelectDungeonCommand.cs`、`DungeonReturnTimerCommands.cs`、`DungeonSelection/GameDungeonSelectionCommands.cs`、`Dungeons/DungeonPartyRecipients.cs`、`GameMapLoadingCommandHandler.cs`、`GameMonsterDeathCommandHandler.cs`、`GamePartyTransitionCommandHandler.cs`、`GroundPickup/GameGetItemCommandHandler.cs`、`QuestCompletion/GameFinishQuestCommand.cs`、`StateSynchronization/LostLandCompletionCommands.cs`、`StateSynchronization/LostLandFeverCommands.cs`、`TowerReturnCommands.cs`（均在 `Server/src/Dfo.Server.Protocol/Game/` 下，其中 `AltarTransitionProjection` 是静态方法参数）。这些文件都没有调用过 `ParticipantDeparted`，只用 `Find`／`Register`。
- 测试与测试支撑：
  - `DungeonReturnFailureIsolationTests.cs` 两处、`WorldMaintenanceFailureIsolationTests.cs`、`Protocol.Tests/Game/Altar/AltarProjectionFailureTests.cs`：删除 `services.AddSingleton<IDungeonRunProjectionDomainService>(registry);`，只保留已有的具体类型注册 `services.AddSingleton(registry);`。
  - `Server/tests/Support/ProtocolAlgorithmFixture.cs`：`Default` 中原按接口返回新登记表的分支，改为按具体类型 `DungeonRunDeliveryRegistry` 返回新登记表。`Create` 与 `Departures` 原本就按具体类型共享同一实例，未改。
  - `DungeonRevivalTests.cs`：位置参数构造中 `Default<IDungeonRunProjectionDomainService>()` 换成 `Default<DungeonRunDeliveryRegistry>()`。
  - `LostLandCompletionTests.cs`、`LostLandDropTests.cs`、`LostLandFeverTests.cs`、`PartyCardProtocolCommandFlowTests.cs`：`GetRequiredService<IDungeonRunProjectionDomainService>()` 换成 `GetRequiredService<DungeonRunDeliveryRegistry>()`。生产注册中接口原本就转发到同一个具体单例，所以取到的是同一实例。
  - `Protocol.Tests/Game/DungeonEntry/DungeonSelectionTestDriver.cs`：内部 `Handler` 的构造参数类型换成登记表；外层 `Back` 原本就接收具体类型。
  - `CommandHandlerArchitectureTests.cs`：`Exempt` 表在 `DungeonTownReturnProjection` 之后新增 `DungeonRunDeliveryRegistry` 一条，理由为「Protocol 自有的副本投影受众登记表：冻结 run 开始时的选中会话代次，供投递前比对当前会话；只登记、查找与移除受众，不读写世界、不开启事务。离场移除由离场参与者执行。」
  - `GameplayWriteEntryTableTests.cs`：删除 `DungeonRunDeliveryRegistry.ParticipantDeparted(DungeonRunId, CharacterId)` 一行；`Find` = R、`Register` = W、`RemoveParticipant` = W 不变。
  - 没有改动任何断言。

Why：
- 删除接口后，Abstractions 不再声明 Protocol 自有登记表的契约（RQ-007、AC-006）；离场移除只剩登记表参与者调用 `RemoveParticipant` 这一条路径（RQ-002 的残留证据见下）。
- 处理器构造参数改为具体类型后，不再是 Abstractions 的 domain shape，所以按既有先例（Protocol 具体投影类型）在架构守护中显式豁免。不加这一条，`ProductionCommandHandlers_OnlyTakeDomainShapes` 会失败。
- 测试容器中接口与具体登记表的成对注册（TASK-04 为消除分叉加的那一行）现在只保留具体类型，分叉的可能随接口一起消失。

偏离：
- **登记表保留 `public`**：改为 `internal` 后，Release 构建报 3 个 CS0051，原因是生产代码中的公开消费方的公开构造函数以它为参数：`AltarTimerCommandHandler`（`Altar/AltarDeadlines.cs:17`）、`DungeonPartyRecipients`（`Dungeons/DungeonPartyRecipients.cs:12`）、`GameFinishQuestCommandHandler`（`QuestCompletion/GameFinishQuestCommand.cs:48`）。这不是合同预想的「测试程序集无法访问内部类型」，而是生产代码中的公开消费方；把这三个类型改为 `internal` 超出了「消费方只改构造参数与字段类型」的边界，所以保留 `public`。三个测试项目（Application、Protocol、Host）都有 `InternalsVisibleTo`，测试侧不构成障碍。
- 5 个原来没有 `using Dfo.Server.Protocol.Game.Dungeons;` 的消费方文件各加了一行该 using（`AltarTransitionProjection.cs`、`AntonRaidDeadlines.cs`、`GameSelectDungeonCommand.cs`、`DungeonReturnTimerCommands.cs`、`TowerReturnCommands.cs`），是类型替换所需；另删除了 2 处因本单元改动而不再使用的 using（见 Changed）。

Checks：
1. `dotnet build Server/86JP.Server.slnx -c Release`：0 个警告，0 个错误。
2. 表征过滤（`DungeonDepartureFinishCharacterizationTests|DungeonDepartureCommandFinish|DungeonDepartureProtocolCharacterizationTests|SessionDepartureCharacterizationTests`）：Application「已通过!」51/51。`git diff --quiet` 证明四个表征文件无改动。
3. `Category=Unit`：全部「已通过!」，即 Pvf 37、HttpApi 1、Infrastructure 23、Networking 28、Host 25、Protocol 1144、Application 1420。
4. 在 `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf` 下跑全量：Application 失败 25（通过 7877，跳过 11），Protocol 失败 27（通过 2777）。失败行去掉行尾时长与首部空白、排序去重后共 52 条，与 `verification/baseline-failures.txt` 做 `comm -23`，输出为空。
5. 三项守护：21 个中 3 个失败。未分类成员 8 条（`EntryService` 2 条、`PartyService` 6 条），NOT LISTED 1 条（`CeraShopRuleService.cs:123`），普查违规 14 个，名单与 `verification/baseline.md` 逐一相同。普查中登记表仍是写入口：`Dfo.Server.Protocol.Game.Dungeons.DungeonRunDeliveryRegistry | singleton (type) | entries (...) | write entry |`；写入口表中登记表的三条分类仍在。
6. `python3 -B Tool/ProjectReferences/check.py`：「Checked 13 production projects and 32 direct project references.」，退出码 0。
7. 附加：受影响测试类（`CommandHandlerArchitectureTests`、`DungeonRunDeliveryRegistryTests`、`DungeonDeparture*`、`LostLand*`、`DungeonRevivalTests`、`PartyCardProtocolCommandFlowTests`、`*FailureIsolationTests`、`AltarProjectionFailureTests`、`DungeonSelection*`）全部通过：Application 190（跳过 14），Protocol 91，Infrastructure 8（跳过 3）。

`git grep` 证据（全文）：

```text
$ git grep -n "IDungeonRunProjectionDomainService\|IDungeonRunParticipantDepartureSink" -- Server
(exit=1)
$ git grep -n "ParticipantDeparted" -- Server
(exit=1)
$ git grep -n "ClearAsync" -- Server/src/Dfo.Server.Protocol/Game/CharacterBuffs
(exit=1)
$ git grep -n "RemoveParticipant(" -- Server/src
Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonRunDeliveryRegistry.cs:52:    public bool RemoveParticipant(DungeonRunId runId, CharacterId characterId)
Server/src/Dfo.Server.Protocol/Game/Dungeons/DungeonDeliveryDepartureParticipant.cs:25:                registry.RemoveParticipant(departure.Run, member.Character);
(exit=0)
$ git grep -n "DungeonBuffProjection.ClearFrames\|ClearFrames(" -- Server/src
Server/src/Dfo.Server.Protocol/Game/CharacterBuffs/DungeonBuffDepartureParticipant.cs:37:            var frames = DungeonBuffProjection.ClearFrames(run, member.Character);
Server/src/Dfo.Server.Protocol/Game/CharacterBuffs/DungeonBuffProjection.cs:20:    internal static IReadOnlyList<IGameServerMessage> ClearFrames(DungeonRunState run, CharacterId characterId)
(exit=0)
$ git grep -n "\.Cancel(" -- Server/src/Dfo.Server.Protocol
Server/src/Dfo.Server.Protocol/Game/CardReward/DungeonCardDepartureParticipant.cs:25:            cards.Cancel(member.Character, departure.Run);
Server/src/Dfo.Server.Protocol/Game/CardReward/DungeonCardPresentationCoordinator.cs:79:        cancellation?.Cancel();
Server/src/Dfo.Server.Protocol/Game/CardReward/DungeonCardPresentationCoordinator.cs:110:        prior?.Cancel();
Server/src/Dfo.Server.Protocol/Game/CardReward/DungeonCardPresentationCoordinator.cs:205:            this.stopping.Cancel();
Server/src/Dfo.Server.Protocol/Game/CardReward/GameCardCommandHandler.cs:71:            cardPresentation.Cancel(session.CharacterId, runId);
Server/src/Dfo.Server.Protocol/Game/CardReward/GameCardCommandHandler.cs:79:            cardPresentation.Cancel(session.CharacterId, runId);
Server/src/Dfo.Server.Protocol/Game/CardReward/GameCardCommandHandler.cs:172:            cardPresentation.Cancel(session.CharacterId, run.RunId);
Server/src/Dfo.Server.Protocol/Game/GuildContents/GameGuildBuyContentCommand.cs:70:            drafts.Cancel(actor);
Server/src/Dfo.Server.Protocol/Game/GuildCreation/GameGuildCreationCommand.cs:63:                    drafts.Cancel(actor);
Server/src/Dfo.Server.Protocol/Game/GuildCreation/GameGuildCreationCommand.cs:75:                drafts.Cancel(actor);
Server/src/Dfo.Server.Protocol/Game/GuildManagement/GuildRenameSlice.cs:114:        drafts.Cancel(actor);
(exit=0)
$ git grep -n "DepartAsync(new" -- Server/src
Server/src/Dfo.Server.Protocol/Game/AntonRaid/AntonRaidDeadlines.cs:145:        await runDepartures.DepartAsync(new(departure.Run, DungeonDepartureReason.AntonRaidMember, snapshot,
Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonEntryCommandPhases.cs:137:            await dungeonDepartures.DepartAsync(new(previous.RunId, DungeonDepartureReason.NewRun, previous,
Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonEntryCommandPhases.cs:525:        await dungeonDepartures.DepartAsync(new(runId, DungeonDepartureReason.EntryAbort, null,
Server/src/Dfo.Server.Protocol/Game/DungeonReturnTimerCommands.cs:68:        await wipeDepartures.DepartAsync(new(runId, DungeonDepartureReason.ReturnTimer, ended,
Server/src/Dfo.Server.Protocol/Game/DungeonSelection/DungeonSelectionCommandPhases.cs:107:            await dungeonDepartures.DepartAsync(new(currentRun!.RunId, DungeonDepartureReason.ReturnToSelection, currentRun,
Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler.Stages.cs:494:                await dungeonDepartures.DepartAsync(new(departingRun.RunId, DungeonDepartureReason.PartyLeave, departingRun,
Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler.cs:253:                await dungeonDepartures.DepartAsync(new(currentRun.RunId, DungeonDepartureReason.PartyReturn, currentRun,
Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler.cs:413:            await dungeonDepartures.DepartAsync(new(currentRun.RunId, DungeonDepartureReason.GiveUp, currentRun,
Server/src/Dfo.Server.Protocol/Game/GuardianAltar/GuardianAltarDeadlines.cs:36:        await departures.DepartAsync(new(expected.RunId, DungeonDepartureReason.GuardianAltarReturn, null,
(exit=0)
$ git grep -n "DungeonDepartureReason\.[A-Za-z]*," -- Server/src
Server/src/Dfo.Server.Application/World/DungeonRunDepartureParticipant.cs:82:                    new(run.RunId, DungeonDepartureReason.SessionDeparture, run,
Server/src/Dfo.Server.Protocol/Game/AntonRaid/AntonRaidDeadlines.cs:145:        await runDepartures.DepartAsync(new(departure.Run, DungeonDepartureReason.AntonRaidMember, snapshot,
Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonEntryCommandPhases.cs:137:            await dungeonDepartures.DepartAsync(new(previous.RunId, DungeonDepartureReason.NewRun, previous,
Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonEntryCommandPhases.cs:525:        await dungeonDepartures.DepartAsync(new(runId, DungeonDepartureReason.EntryAbort, null,
Server/src/Dfo.Server.Protocol/Game/DungeonReturnTimerCommands.cs:68:        await wipeDepartures.DepartAsync(new(runId, DungeonDepartureReason.ReturnTimer, ended,
Server/src/Dfo.Server.Protocol/Game/DungeonSelection/DungeonSelectionCommandPhases.cs:107:            await dungeonDepartures.DepartAsync(new(currentRun!.RunId, DungeonDepartureReason.ReturnToSelection, currentRun,
Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler.Stages.cs:494:                await dungeonDepartures.DepartAsync(new(departingRun.RunId, DungeonDepartureReason.PartyLeave, departingRun,
Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler.cs:253:                await dungeonDepartures.DepartAsync(new(currentRun.RunId, DungeonDepartureReason.PartyReturn, currentRun,
Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler.cs:413:            await dungeonDepartures.DepartAsync(new(currentRun.RunId, DungeonDepartureReason.GiveUp, currentRun,
Server/src/Dfo.Server.Protocol/Game/GuardianAltar/GuardianAltarDeadlines.cs:36:        await departures.DepartAsync(new(expected.RunId, DungeonDepartureReason.GuardianAltarReturn, null,
(exit=0)
```

证据解读：
- 接口、sink、`ParticipantDeparted`、Buff 目录下的 `ClearAsync` 均无命中。
- `RemoveParticipant(` 只出现在登记表定义与登记表参与者中。
- `ClearFrames(` 只出现在 Buff 参与者与投影定义中。
- `.Cancel(` 中的卡牌取消（`IDungeonCardPresentationControl.Cancel(角色, run)`）只出现在卡牌参与者（`DungeonCardDepartureParticipant.cs:25`）与 `GameCardCommandHandler`（翻牌命令本身的非离场取消）中；`DungeonCardPresentationCoordinator` 中是 `CancellationTokenSource.Cancel()`，公会三处是 `drafts.Cancel`，都不是卡牌取消。
- `DepartAsync(new` 命中 9 处，均在 Protocol。L10 在 Application 中把 `new(` 写在下一行，所以另用原因枚举检索补齐，共 10 处，与 L1～L10 一一对应：L1 `PartyReturn`（`GamePartyTransitionCommandHandler.cs:253`）、L2 `GiveUp`（`:413`）、L3 `PartyLeave`（`GamePartyTransitionCommandHandler.Stages.cs:494`）、L4 `ReturnTimer`（`DungeonReturnTimerCommands.cs:68`）、L5 `NewRun`（`DungeonEntryCommandPhases.cs:137`，位于按前一 run 分组的 `foreach` 内，每个前一 run 调用一次，按调用位置计一处）、L6 `EntryAbort`（`DungeonEntryCommandPhases.cs:525`）、L7 `ReturnToSelection`（`DungeonSelectionCommandPhases.cs:107`）、L8 `AntonRaidMember`（`AntonRaidDeadlines.cs:145`）、L9 `GuardianAltarReturn`（`GuardianAltarDeadlines.cs:36`）、L10 `SessionDeparture`（`DungeonRunDepartureParticipant.cs:81-82`）。`git grep -n "\.DepartAsync(" -- Server/src` 的其余命中是会话离开编排、PvP 房间、协调器内部的参与者调用等其他 `DepartAsync`，不是本触发点。

Remaining：
- 合同 Result review 为 not-required；完整结果交由 Spec 级独立评审复核。
- `DungeonRunDeliveryRegistry` 文件位于 `DungeonEntry/` 目录而命名空间是 `Dungeons`，这是既有错位，合同要求名称与命名空间不变，未处理。
- `Server/` 以外的两处历史验证产物仍提到已删接口路径（见 TASK-06 Remaining），不在 AC-006 的 `Server/` 检查范围内，未改动。
