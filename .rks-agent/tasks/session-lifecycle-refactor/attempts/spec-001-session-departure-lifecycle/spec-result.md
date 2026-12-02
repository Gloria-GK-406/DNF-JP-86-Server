---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# Spec Result: 选中会话离开经单一编排

## Delivered

- 断线、回选（含改名卡回选）、选角顶替旧会话、选中失败后的新会话、选角补偿，全部经同一离开编排 `ICommandSessionDeparture` → `SessionDepartureCoordinator`。旧清理单体、旧通知计划、两条旧交付入口、加入外层事务的分支（含决斗提交后登记分支）与命令层清理旁路已删除。
- 离开参与者按所属领域登记（`AddSessionDepartureParticipant`），槽位顺序与事务策略集中在 `SessionDepartureSlots`；编排方逐步开启并提交事务，参与者执行与采样期间禁止开事务，在已有事务内调用编排方直接失败；失败步只回滚自身、丢弃自己的通知、不补偿。
- 领域离开通知加协议切片投影（`AddSessionDepartureNoticeProjection`），通知段顺序集中在 `SessionDepartureNoticeSegments`；唯一交付入口在一个 XO-5 顺序组内按段登记，原 9 段的顺序、受众与必达性不变。
- 交易、街决斗邀请与对局、光环组队传送邀请、摆摊纳入离开编排；交易由城镇过渡在跨区或离城当次通知失效，`OnlineCharacterRuntimeDomainService` 不再依赖交易。
- 表征测试（`SessionDepartureCharacterizationTests`）经三条入口固定离开效果与帧，自 TASK-01 起测试体未改。

### 有意行为变更（RQ-009）

1. **摆摊店主断线／回选**：来访者收到 `ForceClosed`（0x50），摊位区域除店主外收到 `Closed`（0x4F），与主动关店相同；摊位只在内存撤下，托管仍由退还任务按库中托管邮寄退还。测试：`OccupancyDepartureTests.A_stall_comes_down_with_its_seller_and_its_visitors_and_area_are_told`、`PrivateStoreVisitTests.A_stall_withdrawn_for_a_leaving_seller_keeps_its_goods_for_the_return_task`。
2. **交易、街决斗、光环邀请的对方通知**：由约 1 秒扫描改为离开作业中即时登记，位于离开顺序组的 General 段（原 9 段之后，BestEffort）。测试：`OccupancyDepartureTests` 中交易（断线、回选、已接受交易）、街决斗邀请（双方各一）、街决斗对局（只有留下的一方回城）、光环（成员与队长）、探针关闭用例。
3. **顶替时旧会话离开独立提交**：旧会话离开在新会话准备事务之外完成并先交付通知，新会话准备失败不再回滚旧会话的持久效果（D10 的直接结果，对根 SC-9「进入失败语义（D9）」的部分贡献）。测试：`ReplacedSessionDepartureTests`（跨连接、同连接；两例在旧实现上失败）。

随这三项与 D10 产生、只在失败边角可见的差异（均经快速评审与完整评审归入 D10 或 RQ-009(c)）：顶替时离开后连接代次复核失败会关闭已离开的旧连接；选中单元提交失败现在同样清理新会话并关闭（旧行为未核实）；某离开步骤提交失败时不再把已回滚的塔／副本离场交给 sink；商店、队伍步骤中途抛错时不再交付其部分通知。

### 交给根控制器的注意事项（根 SC-12）

- 需 A21 实机确认：摆摊店主断线／回选时，来访者与同区玩家的客户端能正确处理 0x50 与 0x4F。
- 需 A21 实机确认（低风险）：交易、街决斗、光环的对方关闭／取消帧提前约 1 秒到达，帧内容不变。
- 光环：离开者已不在本次城镇访问上（例如已进入副本）时，邀请此前已因移动失效，仍由扫描取消。
- 五个扫描任务全部保留，各自承担业务到期或托管退还；其中发现「不在世」的分支只在离开参与者失败时可达，作为防御保留（D12 幽灵发现之后可再评估）。
- 街决斗探针开关改为模块注册时读取（与 `ProtocolModule` 原有做法一致），生产行为不变。
- 非阻断剩余风险（`reviews/change-review.md` R1～R7）：`DomainTransactionScope` 中参与者禁开事务标记的命名可在阶段 7 中性化；新增 `ITownAreaChangeObserver` 与既有同步事件分发并列，阶段 7 评估是否统一；新增参与者需同步测试组合 `SessionDepartureComposition`；同连接顶替失败分支缺入口级测试；`Document/ArchitectureBaseline.md` C12 行仍列旧类型（阶段 7）。
- 主干上原本失败的 `GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests` 失败身份未变；交易、街决斗两服务、光环仍是基线既有的普查违规。

## Verification

- `verification/completion-evidence.md`（decision: pass，befe9392a）；基线记录 `verification/baseline.md`；完整变更评审 `reviews/change-review.md`（Round 2 approved）；各单元结果与快速评审在 `tasks/TASK-01.md`～`TASK-07.md`。

## Repository Result

- Changed paths: `Server/src`（Abstractions `Sessions/Lifecycle` 与各领域离开通知、Application `Sessions/Lifecycle`、`Commands`、各领域参与者、交易／街决斗／光环／摆摊／城镇过渡、三个入口）、`Server/tests`、`Document/EventsAndNotifications.md`、`Document/PvpDuel.md`、`Document/AntonRaidDesign.md`、`protocol/game/client-to-server/0x01A5.md`、`protocol/game/server-to-client/NOTI-0x0009.md`、`NOTI-0x0112.md`、`NOTI-0x016E.md`，以及本 attempt 目录。
- Spec baseline: `5b9820af8dfdb426adebcb8e9b95fce4b8814eff`
- Rollback: not applicable
- Parent rollback required: no
