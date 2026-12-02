---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# Spec Result: 副本离开经单一触发点

## Delivered

- **单一触发点**：L1～L10 十条副本离场路径只调用 `IDungeonDepartureTrigger.DepartAsync`，交出 `DungeonDeparture`。它包含 run、原因、可选快照，以及成员列表（角色、路径所知的会话、成员事实「已结束」）。
  - 在工作单元中完成域离场的路径，于单元返回后触发；L6 于中止成功后触发；L8 不论离场单元是否执行都触发；L10 在会话离开编排的后继步骤中触发。
  - 契约位于 Abstractions：`World/DungeonDeparture.cs`。
- **编排方与参与者**：编排方、参与者契约与唯一的槽位顺序表 `DungeonDepartureSlots`（Presentation → General → DeliveryAudience）都在 Protocol 的 `Game/Dungeons/Departure/`。
  - 三种共享收尾各由所属切片登记为参与者：Buff 清除在 CharacterBuffs，卡牌取消在 CardReward，登记表移除在 Dungeons。参与者按原因与成员事实声明自己是否适用，保持 Spec 收尾矩阵不变。
  - 编排方在参与者成功后登记其帧。参与者失败时，编排方丢弃该参与者的帧、记录日志并继续执行其余参与者，全部执行完后把失败抛还调用路径（D10）。
  - 新增一种副本离场收尾，只需加一个参与者；示例见 `tasks/TASK-03.md` 的 Result。
- **删除与收缩**：
  - 删除 `IDungeonRunParticipantDepartureSink`。
  - 删除冒名领域契约 `IDungeonRunProjectionDomainService`。`DungeonRunDeliveryRegistry` 回到 Protocol 类型，不实现任何 Abstractions 契约；19 个 Protocol 消费方改为直接注入它。
  - 删除登记表的 `ParticipantDeparted` 与 `DungeonBuffProjection.ClearAsync`。
- **守护**：
  - 参与者禁止注入事务、工作单元与发件箱，配有结构测试、反例与防空扫断言。
  - 源码扫描规定三种收尾只能在参与者中执行（`Only_the_participants_reach_the_shared_finishes`）。
  - 命令处理器守护为 `IDungeonDepartureTrigger`、`DungeonRunDeliveryRegistry` 新增两条具名豁免，并配有反例与许可用例。
- **表征**（方案 0.3）：L1～L10 的收尾矩阵（含「不执行」格与 L1、L4、L5 的成员粒度）在迁移前写入，迁移区间内测试文件零改动。

### 行为变更

本阶段没有有意的行为变更。以下差异只出现在失败边角，或单个客户端无法观察到，交根控制器按根 SC-9 归类：

1. **L1、L2 的卡牌取消时机**：从结束单元之前移到单元返回之后。单元抛错回滚时，不再取消卡牌展示。见 TASK-04 Result (a)。
2. **收尾互相独立**：某一收尾失败时，其余收尾仍执行，失败在全部执行后才抛出。原先顺序执行，前一步失败会跳过后续步骤。多个收尾同时失败时，异常改为一个 `AggregateException`，嵌套形态与原来不同。见 TASK-04 Result (b)。
3. **L1 中「已结束但不在回城成员内」的角色**：成功路径上不存在这种角色；只有当成员不在世，或其当前视图、位置读取失败时才会出现。迁移后，这类角色会多一次卡牌取消；若其冻结会话仍在世，还会多一次 Buff 清除。见 TASK-04 Result (c)。
4. **L1 的 Buff 清除位置**：现在排在「发起者仍在回城成员中」的检查之前。发起者在成功路径上必然随整 run 结束，因此不可达。
5. **跨连接登记顺序**：L5 按前一 run 分组触发，L7 按结束顺序列出成员，所以不同连接之间的 Buff 帧登记先后可能不同。每个连接上的帧序不变，单个客户端观察不到。只有成员来自交错的不同前一 run 时，L5 才会出现这种差异。见 TASK-05 Result。
6. **重复触发**：`PartyReturn`、`GiveUp`、`PartyLeave` 不检查冻结受众。同一次离开若被重复触发，会给在世会话重发一次 Buff 清除帧。现有路径都不会重复触发。
7. **取消令牌**：L6、L10 触发时使用 `CancellationToken.None`。原调用是同步的，同样不会被取消，所以没有可观察差异。

### 测试替换（AC-005）

`SessionDepartureParticipantTests`、`SessionGenerationOwnershipTests`、`SelectCharacterReturnTests`、`DungeonRunDeliveryRegistryTests` 与测试组合 `SessionDepartureComposition` 中，sink 替身已换成触发点替身。替换前后的断言逐条等价：先后位置相同，都在 run 结束之后、安图恩离场完成之前；run 与角色相同；不触发的条件相同。部分用例另外增加了原因、快照、成员的断言。逐条清单见 `tasks/TASK-06.md` 的 Result；TASK-06 Result Review 与完整评审均已核对。

其余测试只调整了构造与注册，没有改断言：
- 测试支撑 `ProtocolAlgorithmFixture` 会自动提供真实编排方与三个参与者；
- 4 处测试容器给登记表补上了具体类型注册；
- 两个驱动补了构造参数；
- 若干测试把接口类型换成了具体登记表类型。

### 交给根控制器的注意事项（根 SC-12）

- **待用户裁定**（均保持现状，属于行为变更）：
  - L6、L8、L9、L10 的副本离场是否要补 Buff 清除。
  - L3、L5～L10 的副本离场是否要补卡牌展示取消。
- **待查**：安图恩与守护祭坛的 run 上，会不会带入场生效的巨龙卡。如果会，这两条路径离场时不清 Buff，客户端可能残留 Buff 图标。
- **测试覆盖缺口**：
  - 巨龙卡的离场清除只有参与者层测试。入口层表征只用了公会 Buff 副本，因为巨龙卡需要先通关一次巨龙副本才能合法取得。
  - L10 缺少「触发点抛错后，安图恩离场仍完成，失败交还会话离开编排」的替身用例。原 sink 循环同样没有这个用例（完整评审 N5）。
- **以后扩展时要注意**：若有参与者在 `SessionDeparture` 原因下交出帧，需要确认会话离开步骤内登记发件箱是否兼容。目前该原因只执行登记表移除，不产生帧。
- **可见性**：`DungeonRunDeliveryRegistry` 仍为 `public`。原因是有 3 个公开的生产类型在公开构造函数中以它为参数：`AltarTimerCommandHandler`、`DungeonPartyRecipients`、`GameFinishQuestCommandHandler`。Spec 只要求它不经 Abstractions 暴露，这一点已满足。
- **阶段 7 需同步的内容**：
  - 基线新增组件「副本离开生命周期」，即触发点、编排方与三个参与者；
  - 删除基线及文档中对两个已删接口的描述；
  - `Document/DungeonRunKinds.md` 中的副本离开规则；
  - 记录命令处理器守护的两条新豁免。
  - 现行文档中没有提及被删类型的条款，本阶段没有改文档。
- **非阻断建议**（完整评审 N3～N6）：
  - Buff 参与者按原因区分是否检查冻结受众，可以改为由路径给出成员事实；
  - `ProtocolAlgorithmFixture.Departures` 手工列出参与者，且缺少登记表时会静默新建一个；
  - 回滚测试只覆盖了 L1、L4；
  - 结构测试的反例中还缺 `IOutboundOrdering`。
- **测试稳定性**：`Networking.Tests.Integration.PvpDuelWireTests` 有帧到达时序上的不稳定。完成验证中的一次全量运行里，`A_whole_battle_settles_once…` 失败，单独复跑 3 次均通过；同类的基线失败用例也时过时败。本 Spec 没有触及决斗代码。

## Verification

- `verification/completion-evidence.md`（decision: pass，d0b573b12）
- 基线记录：`verification/baseline.md` 与 `verification/baseline-failures.txt`
- 完整结果评审：`reviews/change-review.md`（第 2 轮 approved）
- 各单元的结果与快速评审：`tasks/TASK-01.md`～`TASK-07.md`

## Repository Result

- Changed paths：
  - Abstractions：新增 `World/DungeonDeparture.cs`；删除 `World/IDungeonRunParticipantDepartureSink.cs` 与 `Networking/IDungeonRunProjectionDomainService.cs`。
  - Protocol：新增 `Game/Dungeons/Departure/` 与三个参与者；修改 L1～L9 各路径、登记表、Buff 投影、注册，以及 19 个登记表消费方。
  - Application：修改 `World/DungeonRunDepartureParticipant.cs`。
  - `Server/tests`：新增表征、编排方、参与者、结构与回滚测试；调整测试支撑、驱动与注册。
  - 本 attempt 目录。
- Spec baseline: `fb41285c0aa49f2475964177df79688bf016b20f`
- Rollback: not applicable
- Parent rollback required: no
