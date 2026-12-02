# TASK-05 — 迁移 L5～L9 到副本离开触发点

## Task Unit Contract

- Revision: 1
- Outcome and references: L5（进新本离开旧 run）、L6（入场中止）、L7（回村／回选本）、L8（安图恩成员离场）、L9（守护祭坛截止回城）改为只经 `IDungeonDepartureTrigger` 交出离开，并删除这些路径中对登记表移除、离场 Buff 清除的直接调用。`RollbackEntry` 改为异步，7 个调用点全部 `await`。覆盖 RQ-002，以及 RQ-008 中这几条路径的部分；对应 Plan T-004。
- Owned boundary:
  - 生产代码：
    - `Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonEntryCommandPhases.cs` 及其所属处理器（`GameSelectDungeonCommand.cs` 等 partial，仅限构造参数与 `RollbackEntry` 调用点）；
    - `Game/DungeonSelection/DungeonSelectionCommandPhases.cs` 及 `GameDungeonSelectionCommands.cs`（仅限构造参数）；
    - `Game/AntonRaid/AntonRaidDeadlines.cs`；
    - `Game/GuardianAltar/GuardianAltarDeadlines.cs`。
  - 测试：受构造参数变化影响的测试支撑与驱动，以及测试容器中「接口与具体登记表分叉」的注册修正（同 TASK-04 返工轮次 2 的做法）。只改注册与构造，不改断言。
  - 表征测试文件不得有 diff。
- Required checks:
  - Release 构建 0 警告；
  - 三组表征测试类全部通过，且测试文件无 diff；
  - `Category=Unit` 全绿；
  - PVF 下 Application、Protocol 两个测试项目全量测试的失败身份是 `verification/baseline-failures.txt` 的子集；
  - 三项守护的失败身份不超出基线；
  - `git grep` 显示五条路径不再直接调用 `ParticipantDeparted`、`DungeonBuffProjection.ClearAsync`；
  - 新增 L6 测试：中止未成功（`TryAbortEntry` 返回 false）时不触发；新增 L8 测试：run 已删除时仍触发。若 TASK-02 的表征已覆盖这两点，可在 Result 中引用，不必新增。
- Dependencies: TASK-04
- Result review: required — 共 5 条路径、7 个异步化调用点，涉及入场这条 A21 关键路径。错一处只能靠表征测试与全量测试发现，需要独立复核。

## Detailed Plan

成员事实与调用位置以 Plan「各路径的调用方式」为准，下面只补充执行细节。

- **L5**（`DungeonEntryCommandPhases.cs`，约 129-139 行）：
  - 把 `attachments.Members` 中「前一 run 存在且与新 run 不同」的成员按前一 run 分组。
  - 每组调用一次触发点：原因 `NewRun`，快照为该组的 `previous`，成员 `(character, member.Session, Ended=true)`。
  - 调用位置不变，仍在新 run `Register` 之前。
  - 删除原 Buff 判断与 `ParticipantDeparted`。
  - 现状 Buff 只发给「会话在前一 run 冻结受众中」的成员。迁移后由 Buff 参与者在 `NewRun` 下检查冻结受众，结果相同。
- **L6**（`RollbackEntry`，约 513-526 行）：
  - 改为 `async ValueTask RollbackEntryAsync(...)`。
  - `TryAbortEntry` 成功后调用一次触发点：原因 `EntryAbort`，快照为空，成员为参与者角色，会话为空，`Ended=true`。
  - 7 个调用点全部改为 `await`。若某个调用点所在方法是同步方法，在 Result 中说明处理方式，且不得改变调用顺序。
- **L7**（`DungeonSelectionCommandPhases.cs`，约 95-115 行）：
  - 删除 `attached` 的条件计算、Buff 循环与登记表循环。
  - 单元返回后，若 `ended` 非空，调用一次触发点：原因 `ReturnToSelection`，快照为 `currentRun`；成员为每个已结束角色，会话取 `departureSink.Find(currentRun.RunId)`（即单元前读取的冻结受众）中同角色的会话，取不到则为空，`Ended=true`。
  - 冻结受众必须在单元之前读取：登记表在单元内不会变化，但这样能与现状读取时点一致。
  - 调用位置在回村应答之前，与原 Buff 位置相同。
- **L8**（`AntonRaidDeadlines.cs`，约 125-152 行）：
  - 在离场单元之前读取快照 `runDeparture.Find(departure.Run)`。
  - 记下单元是否执行并返回 true（`ended`）。
  - 原 `runProjection.ParticipantDeparted` 的位置改为调用触发点：原因 `AntonRaidMember`，快照为单元前读取的那份，成员 `(session.CharacterId, session, Ended=ended)`。
  - 登记表参与者在 `AntonRaidMember` 下不论是否结束都会移除，与现状的无条件移除一致。
- **L9**（`GuardianAltarDeadlines.cs`，约 31-36 行）：单元返回 true 后调用触发点：原因 `GuardianAltarReturn`，快照为空，成员 `(expected.Session.CharacterId, expected.Session, Ended=true)`。随后照旧恢复背包。
- **构造参数**：注入 `IDungeonDepartureTrigger`。`IDungeonRunProjectionDomainService` 若在该处理器中仍被用于 `Find`／`Register`，本单元继续保留，由 TASK-07 统一改为登记表类型。
- **失败边角差异**：沿用 TASK-04 列出的 (b) 一类，即「某一收尾失败时其余收尾仍执行」。若 L5 分组调用改变了跨成员的帧登记顺序，必须说明它只影响不同连接之间的相对顺序，并证明每个连接上的帧序不变；做不到就停止。发现任何成功路径差异，立即写 Blocker。

## Result

- Outcome: done

Changed：
- `Server/src/Dfo.Server.Protocol/Game/DungeonEntry/GameSelectDungeonCommand.cs`：构造函数末尾新增参数 `IDungeonDepartureTrigger dungeonDepartures`，同时加字段。`departureSink`（`IDungeonRunProjectionDomainService`）保留，因为 L5 之后的 `Register` 仍在使用；按计划由 TASK-07 处理。
- `Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonEntryCommandPhases.cs`：
  - L5：删除逐成员的 Buff 判断、`ClearAsync` 与 `ParticipantDeparted`。改为把「前一 run 存在且与新 run 不同」的成员按前一 run 的 `RunId` 分组（`GroupBy` 保持首次出现的顺序与组内顺序），每组调用一次触发点：原因 `NewRun`，快照为该组首个成员的 `previous`，成员为 `(character, member.Session, Ended=true)`。调用位置不变，仍在新 run 的 `Register` 之前。
  - L6：`RollbackEntry` 改为 `private async ValueTask RollbackEntryAsync(...)`。`TryAbortEntry` 成功后调用一次触发点：原因 `EntryAbort`，快照为空，成员为全部参与者角色，会话为空，`Ended=true`。
  - `RollbackEntry` 的 7 个调用点（原第 123、147、249、323、332、341、404 行）全部位于 `EnterOrdinaryAsync`，这本身就是 async 方法，所以全部原地改为 `await RollbackEntryAsync(...).ConfigureAwait(false)`。其中两处在 `catch { ...; throw; }` 中（C# 允许在 catch 中 await），之后仍是 `throw;`。调用顺序与后续拒绝和返回都不变，不需要额外处理同步方法。
  - 触发点的 `CancellationToken` 取 `CancellationToken.None`，已在代码注释中说明理由：中止属于补偿，原先的同步 `ParticipantDeparted` 不会被取消，所以这里也不能因命令被取消而跳过。这一点 Plan 没有规定，属于实现选择，列在下方「偏离」中。
- `Server/src/Dfo.Server.Protocol/Game/DungeonSelection/GameDungeonSelectionCommands.cs`：只改构造参数，末尾新增 `IDungeonDepartureTrigger dungeonDepartures` 及对应字段；`departureSink` 保留，因为 L7 仍用 `Find`。
- `Server/src/Dfo.Server.Protocol/Game/DungeonSelection/DungeonSelectionCommandPhases.cs`（L7）：
  - 删除 `attached` 的条件计算、Buff 循环与登记表循环；
  - 在单元之前读取 `frozen = departureSink.Find(currentRun.RunId)`（`currentRun` 为空时取空表）；
  - 单元返回后若 `ended` 非空，调用一次触发点：原因 `ReturnToSelection`，快照为 `currentRun`，成员为每个已结束角色，会话取 `frozen` 中同角色的会话（取不到为空），`Ended=true`；
  - 调用位置就是原 Buff 循环的位置，在回村应答之前。
- `Server/src/Dfo.Server.Protocol/Game/AntonRaid/AntonRaidDeadlines.cs`（L8）：
  - 构造参数末尾新增 `IDungeonDepartureTrigger runDepartures`；`runProjection` 保留，因为 `ReturnAntonRaidRunCommand` 仍用它的 `Find`。
  - 单元前把原来的 `runDeparture.Find(departure.Run)` 存为 `snapshot`。读取次数与时点不变，安图恩判断改为读 `snapshot`。
  - 记录单元返回值 `ended`；未执行单元时为 false。
  - 原 `ParticipantDeparted` 的位置改为调用触发点：原因 `AntonRaidMember`，快照为 `snapshot`，成员 `(session.CharacterId, session, ended)`。
- `Server/src/Dfo.Server.Protocol/Game/GuardianAltar/GuardianAltarDeadlines.cs`（L9）：`registry` 仅用于 `ParticipantDeparted`，因此替换为 `IDungeonDepartureTrigger departures`。单元返回 true 后调用触发点：原因 `GuardianAltarReturn`，快照为空，成员 `(expected.Session.CharacterId, expected.Session, Ended=true)`；之后照旧恢复背包。
- 测试支撑（只改构造，不改断言）：
  - `Server/tests/Dfo.Server.Protocol.Tests/Game/DungeonEntry/EntryHandlerDriver.cs`：原来内联的 `new EntryOutbox(sender)` 提为字段 `outbox`，供处理器和 `ProtocolAlgorithmFixture.Departures(registry, sessions, outbox)` 共用；后者作为处理器构造的最后一个实参。
  - `Server/tests/Dfo.Server.Protocol.Tests/Game/DungeonEntry/DungeonSelectionTestDriver.cs`：同样把 `new Outbox(sender)` 提为字段，并以命名实参 `dungeonDepartures: ProtocolAlgorithmFixture.Departures(registry, sessions, outbox)` 传入。
  - 原因：这两个驱动用位置实参直接 `new` 处理器，不经 `ProtocolAlgorithmFixture.Create`，必须手动补上真实编排方与参与者，并与处理器共用同一个登记表、会话目录和发件箱。
  - 其他构造途径不需要改：
    - `DungeonOwnerRoutingWorld` 经 `ProtocolAlgorithmFixture.Create` 构造，TASK-04 已能自动提供真实编排方；
    - `DungeonEntryRouteDriver` 经生产容器的 `ActivatorUtilities` 构造；
    - 安图恩与守护祭坛处理器只经生产容器解析。
  - 本单元没有遇到「接口与具体登记表分叉」，所以没有新增任何测试容器注册。`CommandHandlerArchitectureTests` 沿用 TASK-04 的豁免条目，未改。
- 新增测试：无。合同要求的两点已被 TASK-02 的表征覆盖，按合同直接引用：
  - L6「中止未成功（`TryAbortEntry` 返回 false）时不触发」：`DungeonDepartureCommandFinishCharacterizationTests.L6_an_aborted_entry_removes_every_participant_from_the_new_run_and_neither_clears_nor_cancels(aborted: false)`。这个用例让入场修订号前进，使中止被拒，然后断言新 run 仍存在、登记表仍是两人、无帧、无卡牌取消。
  - L8「run 已删除时仍触发」：`L8_departing_a_deleted_run_still_removes_the_member`，先删除 run，再断言登记表被清空；另有 `L8_departing_a_run_that_is_no_anton_raid_skips_the_unit_but_still_removes_the_member_without_clearing_its_buff` 覆盖未执行单元的分支。

Why：
- 成功路径逐条对照（参与者规则见 `DungeonBuffDepartureParticipant`、`DungeonDeliveryDepartureParticipant`、`DungeonCardDepartureParticipant`）：
  - L5
    - Buff：参与者在 `NewRun` 下要求成员 `Ended`、有会话、会话在 `registry.Find(previous.RunId)` 中且在世。这正是原来的 `Find(previous).Contains(member.Session)` 加上 `ClearAsync` 内部的在世判断。帧取自 `ClearFrames(previous, character)`，与原 `ClearAsync(…, member.Session, previous)` 用的是同一个纯函数和同一角色。
    - 快照：同组成员的 `previous` 都来自 `previousRuns` 这一轮同步读取（`ToDictionary` 中没有 await），只在 `Participant` 视图上不同。`ClearFrames` 只读 run 级事实（`Layout.Mode`、`Layout.GiantDragonCardsAtEntry`、`ModeState`），已核对 `DungeonRunStore.ViewFor`，这几项都取自聚合本身。所以用组内首个成员的快照，帧相同。
    - 登记表：对 `Ended` 成员（即全部）执行 `RemoveParticipant`，与原来相同。
    - 卡牌：`NewRun` 不在适用范围内，与原来一样不执行。
  - L6：登记表参与者对全部参与者（`Ended=true`）移除，与原来循环调用 `ParticipantDeparted` 相同。Buff 与卡牌不适用 `EntryAbort`，快照为空，与原来一样不执行。`TryAbortEntry` 返回 false 时直接返回、不触发，与原来相同。
  - L7
    - Buff：参与者在 `ReturnToSelection` 下要求会话在冻结受众中且在世。会话本来就取自冻结受众，所以对象仍是「冻结受众中的已结束者」。原来的前置条件（公会 Buff 副本或有巨龙卡）与 `ClearFrames` 返回非空等价（Spec「L7 Buff 的前置条件」）；不满足时参与者不会交出帧，`Context.Send` 也会丢弃空帧。
    - 登记表：对全部已结束角色移除，与原来相同。
    - 卡牌：不适用。
    - 冻结受众现在不论 run 形态都在单元前读取一次。`Find` 是纯读，读取时点不变。
  - L8：登记表参与者在 `AntonRaidMember` 下不看 `Ended`、全部移除，与原来的无条件移除相同。Buff 与卡牌不适用。单元抛错时不触发，原来抛错时同样走不到 `ParticipantDeparted`。
  - L9：只执行登记表移除（`Ended=true`），之后恢复背包，顺序与原来相同。
- 帧序：
  - 在 L5～L9 中，只有 L5 和 L7 可能产生帧（Buff 清除）。每次触发内部的顺序都是先 Buff（Presentation）后登记表（DeliveryAudience）。Buff 检查读到的是移除前的受众，与原来逐成员「先 Buff 后移除」的结果一致：移除甲不会影响乙的会话是否在受众中。
  - L5 分组只改变不同连接之间的相对登记顺序。每个入场成员只有自己一个会话和连接，在这一步最多收到一批 Buff 帧；分组前后，这一批都在本连接上该命令此前登记的帧之后、新 run 的 `Register` 与入场批次之前。所以每个连接上的帧序不变。只有当不同成员来自交错的不同前一 run 时，跨连接的顺序才会变化，例如从「甲（X）、乙（Y）、丙（X）」变为「甲、丙、乙」。
  - L7 的成员顺序从冻结受众顺序改为 `ended` 的顺序，同样只影响跨连接顺序：每个已结束角色在自己的连接上最多收到一批帧，位置仍在回村应答之前。

Checks：
1. `dotnet build Server/86JP.Server.slnx -c Release`：0 个警告，0 个错误。
2. 表征测试过滤（`DungeonDepartureFinishCharacterizationTests|DungeonDepartureCommandFinish|DungeonDepartureProtocolCharacterizationTests`）：Application 40 个全部通过；`git diff --stat` 中三个表征测试文件无输出，即无改动。
3. `Category=Unit`：全部「已通过!」——Pvf 37、HttpApi 1、Infrastructure 23、Networking 28、Host 25、Protocol 1144、Application 1420。
4. 在 `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf` 下跑全量测试：Application 失败 25（通过 7877，跳过 11），Protocol 失败 27（通过 2777）。失败行去掉时长、排序去重后共 52 条；与 `verification/baseline-failures.txt`（78 条）做 `comm -23`，输出为空，没有新增失败。
5. 三项守护：21 个中 3 个失败，失败身份与 `verification/baseline.md` 相同：
   - 未分类成员 8 条：`EntryService` 2 条，`PartyService` 6 条；
   - NOT LISTED 1 条：`CeraShopRuleService.cs:123`；
   - 普查违规 14 个，名单相同。
6. `git grep -n "ParticipantDeparted\|ClearAsync" -- Server/src/Dfo.Server.Protocol/Game/DungeonEntry Server/src/Dfo.Server.Protocol/Game/DungeonSelection Server/src/Dfo.Server.Protocol/Game/AntonRaid Server/src/Dfo.Server.Protocol/Game/GuardianAltar` 的输出如下：
   ```
   Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonRunDeliveryRegistry.cs:69:    public void ParticipantDeparted(DungeonRunId runId, CharacterId characterId)
   Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonRunDeliveryRegistry.cs:71:        GameplayWriteAssertion.Writing(nameof(DungeonRunDeliveryRegistry) + "." + nameof(ParticipantDeparted));
   ```
   两处命中都是登记表自身的定义，按计划由 TASK-07 删除，不是离场调用。五条路径中已没有 `ParticipantDeparted` 或 `ClearAsync` 的调用。触发点调用方：L1～L4 共 5 处（L1、L2、L3 加上 L4 计时器），本单元新增 L5、L6、L7、L8、L9 共 5 处；L10 留待 TASK-06。

失败边角差异（只在失败边角出现）：
- (b) 沿用 TASK-04 的分类：某一收尾失败时，其余收尾仍执行，编排方全部执行后再抛出。L5～L9 中实际只有 L5 和 L7 有两种收尾（Buff 和登记表）：原来 Buff 登记抛错时，该成员及后续成员的登记表移除会被跳过；现在仍会执行。L6、L8、L9 只有登记表一种收尾，不存在这一差异。成功路径上没有收尾失败。
- L5 分组：原来是「逐成员 Buff → 移除」交错执行，一个成员的 Buff 失败会中断后续所有成员。现在按组执行，一组失败不影响下一组的触发。这属于 (b) 的同类情况：只有失败时才可观察。成功路径上的帧序分析见 Why。
- L6 在 `catch` 中触发：如果触发本身抛错，会取代原异常。原来同步的 `ParticipantDeparted` 在 catch 中抛错时也会取代原异常，而且 `EntryAbort` 下只运行登记表移除，所以这不是新增差异，只在失败边角出现。
- 未发现任何成功路径差异。

偏离：
- L6 触发点使用 `CancellationToken.None`，而不是命令的 token。Plan 对此没有规定，理由见 Changed 与代码注释。在 `EntryAbort` 下，参与者不读 token，编排方也不登记帧，所以这个选择没有可观察差异；它只是防止将来新增的参与者因取消而跳过补偿。如果控制器认为应传命令 token，只需改这一处。
- 合同要求的 L6、L8 新测试没有新增，改为引用 TASK-02 的既有表征，这是合同允许的做法。

Remaining：
- 合同要求独立的 Result review。
- L10（`DungeonRunDepartureParticipant`）、`IDungeonRunParticipantDepartureSink`、`IDungeonRunProjectionDomainService`、`DungeonBuffProjection.ClearAsync` 按计划保留未动，分别由 TASK-06 和 TASK-07 处理。入场与选本处理器中的 `departureSink` 以及安图恩处理器中的 `runProjection` 仍用于 `Find` 或 `Register`，等 TASK-07 改为登记表类型。

## Result Review

### Independent Quick Review — 第 1 轮

```yaml
kind: rks-review
verdict: approved
```

- 评审对象：TASK-05 Result 第 1 轮（合同 Revision 1，无修订）；所有权改动为 HEAD `9ca380fc1` 之上的未提交 diff，共 8 个文件：6 个生产文件，2 个测试驱动。
- 适用标准：Task Unit 快速评审 + Code（限本单元的局部范围）。依据：plan.md「各路径的调用方式」、spec.md 收尾矩阵 L5～L9、RQ-002、RQ-008；机制为 `Dungeons/Departure/` 下的编排方与三个参与者。
- 复核检查：`dotnet test Dfo.Server.Application.Tests -c Release --filter DungeonDeparture` 57/57 通过；`dotnet test Dfo.Server.Protocol.Tests -c Release --filter DungeonEntry|DungeonSelection` 165 通过、1 跳过、0 失败。`git status` 只显示合同所列文件，表征测试文件无 diff。全量测试、守护测试与 Unit 结果引用 Result，未重跑。

逐项结论：

1. **L5**：
   - 过滤条件（前一 run 存在且与新 run 不同）与原实现一致；分组键为前一 run 的 `RunId`；成员全部为 `Ended=true`。
   - Buff 参与者在 `NewRun` 下检查 `registry.Find(previous.RunId)` 是否包含该会话，并检查会话是否在世。这等价于原来的 `Find(previous).Contains(member.Session)` 加上 `ClearAsync` 内部的在世判断。原实现交错执行「Buff → 移除」，但移除甲不会影响乙是否在受众中，所以在执行前读一次受众，结果相同。
   - 用组内首个成员的快照是安全的：`ClearFrames` 只读 `Layout.Mode`、`Layout.GiantDragonCardsAtEntry` 和 `ModeState`。核对 `DungeonRunStore.Model.ViewFor`，这三项都取自聚合本身，与成员视图无关；`previousRuns` 在单元前同步一次读出。
   - 调用位置仍在新 run 的 `Register` 之前。
   - 同一 run 内的帧序不变。只有当成员分别来自交错的不同前一 run 时，跨连接的登记顺序才会变化。登记表强制一个连接只对应一个会话，每个成员在这一步最多收到一批帧，所以每个连接上的帧序不变。
2. **L6**：
   - 7 个调用点都在 async 方法 `EnterOrdinaryAsync` 中，原地加 `await`；两处在 `catch` 中，之后仍是 `throw;`。调用顺序及之后的拒绝、返回均未变。
   - `TryAbortEntry` 返回 false 时不触发。成员会话为空、`Ended=true`、快照为空，只会执行登记表移除。
   - 使用 `CancellationToken.None` 合理：原来的同步移除不可取消；`EntryAbort` 不产生帧，所以没有可观察差异。
3. **L7**：
   - 冻结受众在单元前读取，会话取自冻结受众中同一角色的会话；Buff 参与者在单元后再检查一次受众。生产环境中 `IDungeonRunProjectionDomainService` 与 `DungeonRunDeliveryRegistry` 是同一个单例。单元内 Application 层只能经 L10 会话离场汇点触及登记表，而 L10 不在此路径上，所以两次读取一致。
   - 原前置条件（公会 Buff，或入场时有巨龙卡）与 `ClearFrames` 返回非空等价。
   - 成员顺序从冻结受众顺序改为 `ended` 顺序，只影响跨连接的登记顺序；每个连接上，帧仍在回村应答之前。`ended` 为空时不触发，与原来什么都不做一致。
4. **L8**：
   - 单元前读取快照，读取次数和时点与原来相同。`ended` 取单元的返回值，未执行单元时为 false。
   - 登记表参与者在 `AntonRaidMember` 下不论是否结束都移除，与原来的无条件移除一致。
   - 触发点仍在原位置，在恢复判断之前。传入命令 token 不产生影响：该原因下没有帧，参与者也不读 token。
5. **L9**：单元成功后触发，只执行登记表移除，之后恢复背包，顺序不变。
6. **失败边角**：
   - (b) 类：某一收尾失败时其余收尾仍执行；L5 按组执行时，一组失败不影响下一组。
   - L6 在 catch 中抛错会取代原异常，原来同样如此。
   - 以上分类正确，均只在失败时可观察。未发现成功路径差异。
7. **测试驱动**：
   - 两个驱动只把内联的发件箱提为字段，并补上 `Departures(registry, sessions, outbox)` 实参，没有改断言。
   - 两个驱动传入的 `registry` 在运行时都是 `DungeonRunDeliveryRegistry`，所以 `Departures` 用的就是处理器那一个登记表，不会另建。

必改点：无。

建议（可选，不阻塞）：
- L5 的表征只覆盖了单个前一 run。如果希望把「交错的前一 run 只改变跨连接顺序」固定为回归保护，可以加一个只断言每个连接上帧序的用例。L7 的表征没有覆盖巨龙卡这一形态，等价性目前依靠代码核对。两者都不是合同要求。
