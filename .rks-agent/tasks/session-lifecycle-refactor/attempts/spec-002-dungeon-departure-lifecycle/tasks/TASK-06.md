# TASK-06 — L10 改调触发点，删除 `IDungeonRunParticipantDepartureSink`

## Task Unit Contract

- Revision: 1
- Outcome and references: 会话离开编排中的副本参与者（L10，`Server/src/Dfo.Server.Application/World/DungeonRunDepartureParticipant.cs`）改为在 run 结束提交后的后继步骤里调用 `IDungeonDepartureTrigger`，随后照旧完成安图恩成员离场。删除 `IDungeonRunParticipantDepartureSink` 接口、它的 DI 登记，以及登记表对它的实现。直接替身或断言该接口的测试改为使用触发点替身，并保持等价断言。覆盖 RQ-006、RQ-007（sink 部分）、AC-005；对应 Plan T-005。
- Owned boundary:
  - 生产代码：
    - `DungeonRunDepartureParticipant.cs`；
    - 删除 `Server/src/Dfo.Server.Abstractions/World/IDungeonRunParticipantDepartureSink.cs`；
    - `Game/Dungeons/DungeonsRegistration.cs`：删除 sink 登记；
    - `Game/DungeonEntry/DungeonRunDeliveryRegistry.cs`：只去掉 sink 接口实现，`ParticipantDeparted` 方法若仍被 `IDungeonRunProjectionDomainService` 需要则保留，留给 TASK-07 处理。
  - 测试：
    - `SelectCharacterReturnTests.cs`、`SessionDepartureComposition.cs`、`SessionDepartureParticipantTests.cs`、`SessionGenerationOwnershipTests.cs`、`DungeonRunDeliveryRegistryTests.cs` 中涉及 sink 的替身、组合与断言；
    - 生产容器以外直接组装会话离开的测试支撑。
  - 不改 `SessionDepartureCharacterizationTests` 及 TASK-01、TASK-02 的表征测试文件。
- Required checks:
  - Release 构建 0 警告；
  - 三组副本表征测试与 `SessionDepartureCharacterizationTests` 全部通过，且这些文件无 diff；
  - `Category=Unit` 全绿；
  - PVF 下 Application、Protocol 两个项目全量测试的失败身份是 `verification/baseline-failures.txt` 的子集；
  - 三项守护的失败身份不超出基线；
  - `git grep IDungeonRunParticipantDepartureSink -- Server` 无命中；
  - `python3 -B Tool/ProjectReferences/check.py` 通过。
- Dependencies: TASK-05
- Result review: required — 改动跨 Application 与会话离开测试组合，且要逐条替换替身断言（AC-005 要求等价）。替换不等价时，测试本身发现不了。

## Detailed Plan

- **参与者**：构造依赖把 `IEnumerable<IDungeonRunParticipantDepartureSink>` 换成 `IDungeonDepartureTrigger`。
  - `Departed` 步骤先调用 `await departures.DepartAsync(new(run, DungeonDepartureReason.SessionDeparture, snapshot, [new(character, session, Ended: true)]), CancellationToken.None)`。
  - 快照取采样时得到的 `DungeonRunState`：在 `CaptureAsync` 中把 run 传入 `End`／`Departed`。
  - 触发点抛错时，像现在对 sink 一样收集失败，然后继续完成安图恩离场，最后统一抛出，失败语义不变。
  - 先后位置保持不变：run 结束之后、`CompleteMemberDeparture` 之前。
  - 更新类注释（remarks）中关于 sink 的描述。
  - 注意：这一步运行在会话编排为该槽位开启的持久步骤边界内（见 `SessionDepartureCoordinator`），触发点编排方不开启事务，因此是兼容的；参与者禁止开启事务的标记依然有效。
- **结构守护**：`SessionDepartureStructureTests` 会检查会话离开参与者的注入。`IDungeonDepartureTrigger` 不属于 `Boundaries`，按理应通过；不通过时要说明原因。
- **测试替换**：逐条把 sink 替身换成记录型触发点替身，断言保持等价：
  - 先后位置相同（日志序列中原 `"sink"` 的位置，现在是触发点的记录）；
  - run 与角色相同，另加原因 `SessionDeparture`；
  - 不触发的条件相同，例如顶替后旧会话不触发、run 未结束不触发。

  `SessionDepartureComposition` 中的 `RunSinks` 改为提供一个触发点（默认空实现或记录替身）。`DungeonRunDeliveryRegistryTests.cs:66` 原来经 sink 接口调用；这条断言针对的是登记表移除行为，改为直接调用 `RemoveParticipant`，或经 `IDungeonRunProjectionDomainService.ParticipantDeparted` 调用，断言保持不变。每一处替换都在 Result 中逐条列出：文件、用例、原断言、新断言、为什么等价。
- **测试容器分叉**：若某个测试容器把接口与具体登记表注册成两个实例，按 TASK-04 返工轮次 2 的做法补上具体类型注册。

## Result

- Outcome: done

Changed：
- `Server/src/Dfo.Server.Application/World/DungeonRunDepartureParticipant.cs`（L10）：
  - 构造依赖 `IEnumerable<IDungeonRunParticipantDepartureSink> sinks` 换成 `IDungeonDepartureTrigger departures`。
  - `CaptureAsync` 把采样得到的 `DungeonRunState run` 与离开会话 `session` 传给 `Departed`（经 `End`）。`End` 改从 `departed.Session.CharacterId`、`departed.Run.RunId` 取参数，调用 `EndAsync` 的实参不变。
  - `Departed.DepartAsync` 改为 async：先调用 `departures.DepartAsync(new(run.RunId, SessionDeparture, run, [new(session.CharacterId, session, Ended: true)]), CancellationToken.None)`。抛错时收集失败，继续执行 `raids.CompleteMemberDeparture`，最后 `SessionDepartureSinks.Throw(failures)` 统一抛出，与原 sink 循环的失败语义相同。先后位置不变：仍是 `EndAsync` 返回 true 后经 `context.Then` 排入的后继步骤，在 `CompleteMemberDeparture` 之前。
  - 触发点的 token 用 `CancellationToken.None`，代码注释说明理由：run 已为该角色结束，收尾不能因取消而跳过；原 sink 调用是同步的，同样不可取消。
  - 类注释（remarks）中关于 sinks 的描述改为「交给副本离场触发点，快照为采样时的 run，然后完成安图恩离场」。
  - 删除不再使用的 `using Dfo.Server.Data.Characters`。
- 删除 `Server/src/Dfo.Server.Abstractions/World/IDungeonRunParticipantDepartureSink.cs`。
- `Server/src/Dfo.Server.Protocol/Game/Dungeons/DungeonsRegistration.cs`：删除 `IDungeonRunParticipantDepartureSink` 的 DI 登记。
- `Server/src/Dfo.Server.Protocol/Game/DungeonEntry/DungeonRunDeliveryRegistry.cs`：类型声明只去掉 sink 接口。`ParticipantDeparted` 仍是 `IDungeonRunProjectionDomainService` 的成员，保留给 TASK-07。
- 测试支撑 `SessionDepartureComposition.cs`：
  - `SessionDepartureDomain.RunSinks`（`IReadOnlyList<IDungeonRunParticipantDepartureSink>`，默认 `[]`）改为 `RunDepartures`（`IDungeonDepartureTrigger`，默认 `new RecordingDungeonDepartures()`）；组合处把它传给参与者。
  - 新增 `RecordingDungeonDepartures : IDungeonDepartureTrigger`：按序记录 `Departures`，什么收尾都不做；可选回调 `departed` 用于把交出动作写入用例日志。默认实例与原来的空 sink 列表等价，都不产生任何收尾效果。
- 测试中的替身替换：见下方清单。

替身替换逐条清单：

1. `SessionDepartureParticipantTests.cs`（`Run` 夹具）
   - 替身：原来是 `[new RunSink(Log)]`，被调用时写日志 `"sink"`；现在是 `new RecordingDungeonDepartures(_ => Log.Add("depart"))`，经 `Run.Departures` 暴露。`RunSink` 类已删除。
   - 用例 `A_raid_run_departure_queues_the_member_ends_its_part_then_tells_the_sinks_and_the_raid`，改名为 `..._then_triggers_its_departure_and_tells_the_raid`：
     - 原断言：`["queue", "end", "sink", "complete"]`。
     - 新断言：`["queue", "end", "depart", "complete"]`，另加 `run.AssertDeparted()`，即恰好一次交出，run 为 `state.RunId`、原因为 `SessionDeparture`、快照与采样的 `state` 是同一对象、成员为 `(Leaver.CharacterId, Leaver, Ended: true)`。
     - 等价理由：日志中 `"depart"` 处在原 `"sink"` 的同一位置，即结束之后、安图恩完成之前，先后位置相同。新增断言只是加强：原替身不检查 run 与角色，现在检查同一 run 与同一角色，并加上原因。
   - 用例 `A_raid_queue_that_fails_still_ends_the_run`：
     - 原断言：`["end", "sink", "complete"]`，失败中只有一个内部异常，即排队失败。
     - 新断言：`["end", "depart", "complete"]`，失败断言不变，另加 `run.AssertDeparted()`。
     - 等价理由同上：排队失败后仍触发，位置不变。
   - 用例 `A_run_that_did_not_end_for_the_character_tells_nobody`：
     - 原断言：`["end"]`。
     - 新断言：`["end"]`，另加 `Assert.Empty(run.Departures.Departures)`。
     - 等价理由：不触发的条件相同，run 未结束时不交出；新增断言直接证明没有交出。
   - 用例 `A_session_no_longer_selected_samples_no_run`：未改，替身只在构造中替换。
2. `SelectCharacterReturnTests.cs`，用例 `Return_releases_production_state_preserves_login_and_allows_selection_again`
   - 替身：原来是 `RecordingDungeonDeparture : IDungeonRunParticipantDepartureSink`，记录 `(runId, characterId)`，经 `RunSinks = [departure]` 传入；现在是共享的 `RecordingDungeonDepartures`，经 `RunDepartures = departure` 传入。原私有替身类已删除。
   - 原断言 1：`Assert.Equal([(started.RunId, selected.CharacterId)], departure.Calls)`。
   - 新断言 1：`Assert.Equal([(started.RunId, selected.CharacterId)], Departed(departure))`。
   - 原断言 2：`[(started.RunId, selected), (started.RunId, member)]` 等于 `departure.Calls`。
   - 新断言 2：同一序列等于 `Departed(departure)`。
   - `Departed` 把每次交出投影为 `(Run, 唯一成员.Character)`，同时断言原因为 `SessionDeparture`、快照的 `RunId` 等于 `Run`、成员唯一且 `Ended`、成员会话是该角色的会话。
   - 等价理由：比较的仍是相同的 (run, 角色) 序列与次数；新增的原因、成员形态检查是加强。
3. `SessionGenerationOwnershipTests.cs`，用例 `Cleanup_StaleSessionDoesNotProjectOrRemoveReplacementPresence`
   - 替身：原来是 `RecordingDepartureSink`，经 `Cleanup(..., departures: [departure])` 传入；现在是 `RecordingDungeonDepartures`，经 `departures: departure` 传入。`Cleanup` 参数类型改为 `IDungeonDepartureTrigger?`，默认 `new RecordingDungeonDepartures()`，与原来的空列表等价。原私有替身类已删除。
   - 原断言：`Assert.Empty(departure.Calls)`。
   - 新断言：`Assert.Empty(departure.Departures)`。
   - 等价理由：不触发的条件相同，即旧会话在被顶替后不交出顶替者的 run。其余断言（顶替者的 run 仍在等）未改。
4. `DungeonRunDeliveryRegistryTests.cs`，用例 `Participant_departure_sink_removes_only_the_named_run_participant`，改名为 `Removing_a_participant_removes_only_the_named_run_participant`
   - 原调用：`((IDungeonRunParticipantDepartureSink)registry).ParticipantDeparted(runId, leader)`。
   - 新调用：`registry.RemoveParticipant(runId, leader)`。
   - 断言不变：`Assert.Equal([member], registry.Find(runId))`。
   - 等价理由：原 `ParticipantDeparted` 的实现只是写入口断言加上 `RemoveParticipant`；这条用例针对的是登记表的移除行为。选用 `RemoveParticipant`，而不是经 `IDungeonRunProjectionDomainService.ParticipantDeparted`，是因为后者在 TASK-07 会删除，免得下一单元再改。
5. `SessionDepartureComposition.cs`：
   - `RunSinks` 改为 `RunDepartures`。原默认值 `[]` 不产生任何收尾；新默认值是只记录的触发点替身，同样不产生收尾。
   - `SessionDepartureHarness` 的 `Domain()` 原来就没有设置 `RunSinks`，现在也不设置 `RunDepartures`，所以经该 harness 的用例（包括 `SessionDepartureCharacterizationTests`）在登记表上的效果不变。

Why：
- 结构守护：`SessionDepartureStructureTests` 通过。`IDungeonDepartureTrigger` 不在禁止注入的 `Boundaries` 中，与计划预期一致。
- 测试容器分叉：本单元没有遇到。原 sink 的登记就是取具体 `DungeonRunDeliveryRegistry`，现在登记表参与者用的也是同一个具体类型，所以不需要新增测试容器注册。
- 事务兼容：`Departed` 运行在会话编排为 `DungeonRun` 槽位开启的持久步骤内。编排方不开启事务，`SessionDeparture` 原因下只有登记表参与者执行（Buff、卡牌的适用原因不含它），所以不登记帧，与原来同步的 sink 移除效果相同。L10 表征 `L10_disconnecting_removes_only_the_leaver_and_neither_clears_a_buff_nor_cancels_a_card` 通过。

Checks：
1. `dotnet build Server/86JP.Server.slnx -c Release`：0 个警告，0 个错误。
2. 表征过滤（三组副本表征加 `SessionDepartureCharacterizationTests`）：Application 51 个全部通过。`git diff --quiet` 证明四个表征文件无改动。另跑了相关测试类（`SelectCharacterLifecycleTests`、`SessionDepartureParticipantTests`、`SessionGenerationOwnershipTests`、`SessionDepartureStructure`、`SessionDepartureComposition`、`DungeonDeparture*`、`CommandHandlerArchitecture`），201 个全部通过；Protocol 的 `DungeonRunDeliveryRegistryTests|DungeonDeparture` 58 个全部通过。
3. `Category=Unit`：全部「已通过!」，即 Pvf 37、HttpApi 1、Infrastructure 23、Networking 28、Host 25、Protocol 1144、Application 1420。
4. 在 `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf` 下跑全量测试：Application 失败 25（通过 7877，跳过 11），Protocol 失败 27（通过 2777）。失败行去掉时长、去掉首部空白、排序去重后共 52 条，与 `verification/baseline-failures.txt` 做 `comm -23`，输出为空。
5. 三项守护：21 个中 3 个失败。未分类成员 8 条（`EntryService` 2 条，`PartyService` 6 条），NOT LISTED 1 条（`CeraShopRuleService.cs:123`），普查违规 14 个，名单与 `verification/baseline.md` 逐一相同。
6. `git grep -n IDungeonRunParticipantDepartureSink -- Server` 无命中（退出码 1）。`python3 -B Tool/ProjectReferences/check.py`：「Checked 13 production projects and 32 direct project references.」，退出码 0。

偏离：
- 触发点 token 用 `CancellationToken.None`，计划未规定，理由见 Changed。`SessionDeparture` 原因下参与者不读 token，所以没有可观察差异。
- 两个测试用例改名，因为名称中的「sink」已不存在：`SessionDepartureParticipantTests` 的安图恩用例，以及 `DungeonRunDeliveryRegistryTests` 的移除用例。
- 失败边角：触发点内部某一收尾失败时，编排方会继续执行其余收尾后再抛出。`SessionDeparture` 原因下只有登记表一种收尾，所以与原 sink 循环没有差异；触发点抛错后，安图恩完成仍会执行，与原来相同。未发现成功路径差异。

Remaining：
- 合同要求独立的 Result review。
- `IDungeonRunProjectionDomainService`、登记表的 `ParticipantDeparted`、`DungeonBuffProjection.ClearAsync` 按计划保留，留给 TASK-07。
- `Server/` 以外仍有两处历史验证产物提到已删接口的路径：`Document/tasks/equipment-upgrade-tickets/verification/source-fingerprint.json`、`Document/tasks/item-effects-unification/verification/TASK-011-caller-scan.txt`。它们属于其他任务的存档，不在本单元范围内，也不在 AC-006 的 `Server/` 检查范围内，未改动。

## Result Review

### Independent Quick Review R1

```yaml
kind: rks-review
verdict: approved
```

- 评审对象：TASK-06 合同 Revision 1、执行 Result（首轮），基于 HEAD `863fd8ac8` 的未提交工作区改动（9 个文件：L10 参与者、删除的 sink 接口、`DungeonsRegistration.cs`、`DungeonRunDeliveryRegistry.cs` 与 5 个测试文件）。
- 依据：spec.md RQ-006、RQ-007（sink 部分）、AC-005；TaskContract SC-4 与 D10 失败语义；reviewing-work 的 Task Unit 与 Code 准则（仅限局部范围）。
- 独立核对：
  1. **L10 参与者**：`Departed` 仍由 `End` 在 `EndAsync` 返回 true 后经 `context.Then` 排入，触发点调用位于 `raids.CompleteMemberDeparture` 之前，先后位置不变。参数为采样时的 `DungeonRunState`（`run.RunId`、`SessionDeparture`、快照同一对象、成员 `(session.CharacterId, session, Ended: true)`），与 RQ-006 一致。触发点抛错被收集，安图恩完成照常执行，最后 `SessionDepartureSinks.Throw` 统一抛出，与原 sink 循环语义相同。`SessionDeparture` 原因下，Buff（`AppliesTo` 不含该原因）、卡牌参与者直接返回，只有登记表参与者执行 `RemoveParticipant(Ended 成员)`，不产生帧，不触发 outbox 登记；编排方不开启事务，与会话编排的持久步骤边界兼容。原 sink 实现是「写入口断言 + `RemoveParticipant`」，现路径落到同一 `RemoveParticipant` 写入口，登记表分类不受影响。
  2. **测试替换**：逐条对照 Result 清单与 diff，均成立。`SessionDepartureParticipantTests` 中 `"depart"` 占原 `"sink"` 的同一位置，并新增单次交出、同一 run、同一快照对象、同一角色与原因断言；未结束用例新增「无交出」断言。`SelectCharacterReturnTests` 比较相同的 (run, 角色) 序列与次数，另加原因与成员形态检查。`SessionGenerationOwnershipTests` 保持「顶替后旧会话不交出」。`DungeonRunDeliveryRegistryTests` 改调 `RemoveParticipant`，断言不变，原 `ParticipantDeparted` 本就委托该方法。两个改名用例只去掉「sink」字样，无断言弱化。组合默认值由空 sink 列表改为只记录的触发点，同样无收尾效果。
  3. **残留与表征**：`git grep IDungeonRunParticipantDepartureSink`（全仓）无命中；`RunSinks`、旧替身类无残留。`SessionDepartureCharacterizationTests` 与 `DungeonDeparture*CharacterizationTests` 三个表征文件不在 diff 中。
  4. **越界**：改动全部落在合同 Owned boundary 内；`ParticipantDeparted`、`IDungeonRunProjectionDomainService` 按计划留给 TASK-07。
- 复跑：Release 下 Application 过滤（`SessionDeparture|SelectCharacterReturnTests|SelectCharacterLifecycleTests|SessionGenerationOwnershipTests|DungeonDeparture`）191 个全部通过；Protocol 过滤（`DungeonRunDeliveryRegistryTests|DungeonDeparture`）58 个全部通过。构建 0 警告、Unit 全量、PVF 失败身份子集、三项守护、引用检查采信 Result 记录，未重跑。
- 必改点：无。
- 建议（可选，不阻塞）：
  - 若后续有收尾参与者对 `SessionDeparture` 交出帧，`DungeonDepartureCoordinator` 会在会话离开步骤内调用 `outbox.RegisterExplicitAsync`；当前没有这种情况，届时需另行确认该步骤内登记发件箱的兼容性，可在 spec-result「注意事项」中记一句。
  - 触发点同时有多个收尾失败时，会以一个 `AggregateException` 进入 `failures`，与原 sink 循环「每个失败各占一项」的嵌套形态不同；`SessionDeparture` 下只有登记表一种收尾，不可观察，可并入 RQ-008 失败边角清单 (b)。
