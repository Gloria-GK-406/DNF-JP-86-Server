```yaml
kind: rks-verification
decision: pass
target: befe9392a（Spec baseline 5b9820af8）
date: 2026-12-02
environment: macOS，.NET SDK 10，PVF_ARCHIVE_PATH=~/Downloads/Script.pvf
```

# 完成验证：spec-001 会话离开生命周期

**待证结论**：在 befe9392a 上，子 TaskContract（revision 2）SC-1～SC-9 全部成立；完整变更已经独立评审（`reviews/change-review.md`，Round 2 approved）。

## 本次新鲜检查（均在 befe9392a 上运行）

| 检查 | 命令 | 结果 |
|---|---|---|
| 构建 | `dotnet build Server/86JP.Server.slnx -c Release --no-incremental` | 0 警告 0 错误 |
| Unit（含结构守护） | `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` | 退出码 0；Application 1374、Protocol 1089、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1，全部通过 |
| 三项非 Unit 守护 | `--filter 'FullyQualifiedName~GameplayWriteEntryTableTests\|FullyQualifiedName~GameplayStateCensusTests\|FullyQualifiedName~ItemLifetimeSourceTests'` | 3 个失败，与 `baseline.md` 相同：未分类成员同 8 个；原始期限仍只 `CeraShopRuleService.cs:123`；普查违规持有者清单与基线逐行 `diff` 一致（无新增） |
| 引用检查 | `python -B Tool/ProjectReferences/check.py` | 通过（TASK-07 与完整评审各运行一次，之后只改文档） |
| 全量测试对照 | 同一命令不带过滤，分别在 befe9392a 与 5b9820af8 的 `git archive` 副本上运行 | 基线失败 81 例，HEAD 失败 79 例；HEAD 比基线多 3 例、少 5 例，见下 |

全量对照中 HEAD 独有的 3 例：`LauncherHttpHostStartupTests.GmComponentHasItsOwnListenerAndDoesNotExposeLauncherRoutes(launcher: False, game: True)`（断言主机启动状态）、`IllusionTowerStageFrameIntegrationTests.Raw_tower_start_and_death_pickup_frames_reach_registered_decoders_and_real_run(dungeonId: 11000)`（`TaskCanceledException`）、`PvpDuelWireTests.Ordinary_duel_can_cancel_its_queue_and_then_pair_two_waiting_players`（帧集合）。三者在 HEAD 上单独复跑两轮均全部通过（Networking 3/3、Host `LauncherHttpHostStartupTests` 21/21），属于全量并行负载下的时序不稳定；基线全量中同类主机启动用例 `HttpWithoutGame_AllowsRegistrationButDoesNotIssueGameTickets` 也以同样方式失败、在 HEAD 上通过。HEAD 修好的另 4 例（`CommandRegistrationTests` 2 例、`TownPeerProtocolCommandFlowTests` 2 例）源于 TASK-06 改为注册时读取街决斗探针开关。与离开相关的非 Unit 录制比对用例（`PartyCharacterizationTests.A_disconnect_in_town_announces_the_departure_to_the_other_player`、`SelectCharacterCompensationCharacterizationTests` 4 例、`SelectCharacterSuccessCharacterizationTests`、`SelectCharacterProductionStateTests`、`SelectCharacterAcceptedTranscriptTests`）在基线上以相同错误消息失败（例如两边都是「transcript differs at significant line 17 (expected 231 lines, observed 237)」），不是回归。原始输出为本地诊断指针：scratchpad `final/full.log`、`final/base-full.log`。

## 逐条结论

| SC | 结论 | 决定性证据 |
|---|---|---|
| SC-1 表征测试 | 成立 | `SessionDepartureCharacterizationTests`（11 例，TASK-01 提交 08f4bc65e）在 08f4bc65e 上通过（TASK-01 Result 与两轮快速评审），在 befe9392a 上随 Unit 通过；`git diff 08f4bc65e..befe9392a` 对该文件为空（完整评审核对）。顶替先离场后到达、9 段顺序／受众／必达性、首段失败跳过后续均在其中。没有任何断言为 SC-7 调整 |
| SC-2 单一离开编排、顶替独立完成 | 成立 | `git grep "departure.DepartAsync("` 只有：`OnlineUserConnectionObserver.cs:112`（断线）、`GameReturnToSelectionCommand.cs:176`（回选与改名卡回选共用 `CompleteAsync`）、`GameSelectCharacterCommand.cs:689`（旧会话）、`:751`（选中失败后新会话）、`:848`（补偿）。`ReplacedSessionDepartureTests`（2 例）证明新会话准备失败后旧会话位置持久化已提交，且两例在旧实现上失败 |
| SC-3 参与者不碰事务、独立提交、失败处理 | 成立 | `SessionDepartureStructureTests`（禁用注入谓词与违规反例、未登记槽位拒绝）；`SessionDepartureCoordinatorTests`（单参与者失败只回滚自身、参与者内开事务失败、活动事务内调用失败且无改动、失败步通知丢弃、`Then`／`Failed` 语义）；`SessionDepartureEntryFailureTests`（回选关闭、顶替拒绝并关闭、断线记录失败并释放在线连接）；决斗四种结算结局测试；旧测试移植与删除清单见 TASK-05 Result（快速评审与完整评审均确认未弱化） |
| SC-4 改动闭包与集中顺序表 | 成立 | 顺序表各一处定义：`SessionDepartureSlots.Ordered`、`SessionDepartureNoticeSegments.Ordered`。「最近队友离线通知」闭包：`Abstractions/Relations/RelationDepartureNotices.cs`、`Application/Relations/FriendDepartureParticipant.cs` 与 `RelationsRegistration.cs` 一行、`Protocol/Game/UnitedFriend/RelationDepartureNoticeProjections.cs` 与 `UnitedFriendRegistration.cs` 一行。编排方构造依赖只有参与者集合、事务作用域、选中目录、运行态、容器、交付入口、日志；交付入口只依赖投影集合与顺序组 |
| SC-5 重复离开 | 成立 | TASK-04 参与者级重复执行测试；TASK-05 `SessionDepartureEntryFailureTests` 与移植后的 `SerialDisconnectTests` 覆盖完整离开后再离开、失败后再离开、后继会话不受影响 |
| SC-6 四类占用 | 成立 | `OccupancyDepartureTests`（14 例，不推进扫描即观察到对方通知与占用清除；交易跨区、离城当次失效且回原区仍不可用；街决斗对局只有留下的一方回城；探针关闭无行为）；`PrivateStoreVisitTests.A_stall_withdrawn_for_a_leaving_seller_keeps_its_goods_for_the_return_task`；`OnlineCharacterRuntimeDomainService` 中 `IPlayerTradeDomainService|trades.` 无匹配；Networking 集成 `PlayerTradeWireTests`、`PartyEstablishmentWireTests`、`GuildPartyTeleportWireTests` 在 TASK-06 时通过；五个扫描任务的保留理由见 TASK-06 Result |
| SC-7 行为变更范围 | 成立 | 三项有意变更与测试见 `spec-result.md`；其余失败边角差异逐项归入 D10 或 RQ-009(c)（TASK-03、TASK-04、TASK-06 Result 与对应评审） |
| SC-8 旧路径删除 | 成立 | `git grep` 对 `SelectedSessionCleanupService`、`ISelectedSessionCleanupDomainService`、`ICommandSelectedSessionCleanup`、`SelectedSessionCleanupNotificationPlan`、`SelectedSessionCleanupFailure`、`ICleanupNotificationDelivery`、`CleanupNotificationStages`、`SettleStepAsync`、`TrackCleanup` 在 `Server/` 下 0 处；会话离开与决斗代码中 `RegisterAfterCommit` 0 处；`CommandHandlerArchitectureTests` 中离开相关豁免只剩 `ICommandSessionDeparture` |
| SC-9 测试与守护 | 成立 | 见上表：Unit 全绿，三项守护失败身份为基线子集（相同），引用检查通过 |
