# TASK-06 — 四类占用纳入离开编排（行为变更）

## Task Unit Contract

- Revision: 1
- Outcome and references: 交易、街决斗邀请与对局（探针开关打开时）、光环组队传送邀请、摆摊以离开参与者加通知投影纳入离开编排，对方通知在离开作业中登记；交易跨区／离城当次失效改由交易订阅城镇区域变化承接，`OnlineCharacterRuntimeDomainService` 不再依赖交易；各扫描只保留业务到期职责。覆盖 RQ-008、RQ-009(a)(b)／AC-008、AC-009；Plan T-006。
- Owned boundary: `Application/Trade`、`Application/Pvp`（街决斗两服务）、`Application/Parties/AuraPartyTeleportDomainService.cs`、`Application/PrivateStore`、`Application/World/TownTransitDomainService.cs`、`Application/Characters/OnlineCharacterRuntimeDomainService.cs` 及其注册；Abstractions 中对应接口与新通知类型、城镇区域变化观察者接口；Protocol 的 Trade、StreetAssault、Party（街决斗邀请切片）、GuildContents（光环）、PrivateStore 切片中的投影与注册；受影响测试（含约 55 处 `new OnlineCharacterRuntimeDomainService(..., TestRequired.NoPlayerTrades)` 的构造调整）与新测试；`GameplayWriteEntryTableTests` 中因新增成员需要的分类。
- Required checks: Release 构建零警告；新测试通过；表征测试与 `ReplacedSessionDepartureTests` 通过且断言未改；原有到期、摆摊、决斗补结算相关测试通过；`Category=Unit` 全绿；三项非 Unit 守护失败身份不多于基线（尤其：给 `PrivateStoreDomainService` 等已在写入口表中的类型新增成员必须分类，否则会新增「未分类成员」失败）；引用检查通过。
- Dependencies: TASK-05
- Result review: required — 这是本 Spec 的行为变更单元，涉及五个领域与协议切片；对方通知的受众、时点或街决斗回城对象出错会直接成为客户端可见回归，而测试只能覆盖已构造的情形。

## Detailed Plan

事实依据见各服务现状（交易：`PlayerTradeDomainService` 的 `Invalidate/IsUsable/CanMeet/Close`、扫描 `TradeRegistration.TradeExpiryTask`、投影 `TradeProjection.SendClosureAsync(..., settled: false)`；街决斗邀请：`StreetAssaultInvitationDomainService`（`Close` 经事务提交 `Stage`）、扫描 `StreetAssaultInvitationSlice` 发 `StreetAssaultInvitationClosedMessage` 给邀请方、`ResponsePeerRefusal(0x85,4)` 给被邀方，经 `StreetAssaultParticipantDelivery`；街决斗对局：`StreetAssaultBattleDomainService.Expire/Finish`（提交时 `transit.ReturnToTownAsync`）、扫描 `StreetAssaultBattleCommands`、投影 `StreetAssaultBattleProjection.FinishedAsync`；光环：`AuraPartyTeleportDomainService.IsInvalid/RemoveInvalid/End`、扫描 `AuraPartyTeleportSlice` 发 Cancelled 经 `AuraPartyTeleportDelivery.PublishAsync`；摆摊：`PrivateStoreDomainService` 的 `stalls/visitors`、主动关店 `GamePrivateStoreCommand` 约 146-170 行给访客 `ForceClosed`、给区域 `Closed`（`ToAreaAsync`），退还扫描 `ReturnAbandonedAsync` 按库中托管驱动）。

1. **交易**
   - 新增城镇区域变化观察者接口（Abstractions/World，例如 `ITownAreaChangeObserver.Changed(SelectedSessionIdentity session)`），由 `TownTransitDomainService` 在跨区（`Transferred`）与离城成功的同一调用中通知；交易实现它并在该时刻 `Invalidate(session)`。删除 `OnlineCharacterRuntimeDomainService` 对交易的依赖与三处 `Invalidate`。核对 `runtime.CrossInto/LeaveTown` 是否还有 TownTransit 以外的生产调用方；若有，同样接入观察者，不能漏掉失效时点。
   - 交易离开参与者（GeneralRuntime）：采样 `Find(session)`；离开时 `Close(trade)` 成功则交出 `PlayerTradeClosedNotice(trade)`；投影（Trade 切片，General 段）调用 `TradeProjection.SendClosureAsync(..., settled: false)`，与扫描关闭同一投影。
2. **街决斗邀请**（GeneralDurable，开关关闭时采样返回 null）：采样本会话作为邀请方或被邀方的待处理邀请；离开时 `Close`（经事务提交生效）并交出通知；投影发与扫描相同的两种帧。
3. **街决斗对局**（GeneralDurable，开关关闭时返回 null）：采样本会话所在对局；离开时以 `Disconnected` 原因结束对局（新方法，回城对象排除离开者——离开者在尾步前仍算在世界中，不能被送回城镇或向他人投影其到达）；交出结束通知；投影调用 `FinishedAsync`。
4. **光环传送邀请**（GeneralRuntime）：采样含本会话角色的待处理邀请；离开时以 Cancelled 结束并交出通知；投影经 `AuraPartyTeleportDelivery.PublishAsync`。
5. **摆摊**（GeneralRuntime）：采样本会话精确持有的摊位与在世访客；离开时只在内存中撤下摊位并结束其访问（新方法，托管不动，退还扫描照常按库中托管邮寄退还）；交出通知；投影给访客 `ForceClosed`、给摊位区域 `Closed`（与主动关店相同的两条帧与受众口径）。
6. **扫描**：五个扫描任务都保留（各自承担业务到期或托管退还），逐个在 Result 中说明保留理由；扫描代码中只为发现离开者存在的分支若在离开参与者存在后不可达，可保留为防御并注明，或删除并说明。
7. **测试**（不推进扫描时间即可观察）：四类离开（断线与回选各至少一例）后对方通知已登记、占用已清除；交易跨区、离城当次失效，之后同频道回到原区旧交易仍 `IsUsable == false` 且扫描关闭时对方收到现有关闭通知；街决斗对局离开时只有留下的一方回城；摆摊离开后托管仍在、退还扫描能退还（若无现成测试，补一个）；原有到期测试通过。新通知全部落在 General 段（本人必达段之后），表征测试的 9 段断言不变。

## Result

Outcome: done

### Changed

Abstractions：

- 新增 `World/ITownAreaChangeObserver.cs`（`Changed(SelectedSessionIdentity)`：会话跨区或离城后、同一调用内通知）。
- 新增领域离开通知（均实现 `ISessionDepartureNotice`，不含协议类型）：`Trade/PlayerTradeDepartureNotice`、`Pvp/StreetAssaultDepartureNotices.cs`（`StreetAssaultInvitationDepartureNotice`、`StreetAssaultBattleDepartureNotice`）、`Parties/AuraPartyTeleportDepartureNotice`、`PrivateStore/PrivateStoreDepartureNotice`（摊位视图＋采样到的精确访客）。
- 接口新增成员：`IStreetAssaultInvitationDomainService.Find(session)`；`IStreetAssaultBattleDomainService.Depart(session)`；`IAuraPartyTeleportDomainService.Find(CharacterId, long townVisit)`、`Cancel(invitation)`（组队契约命名空间不得出现会话身份，`PartyBoundaryArchitectureTests` 强制，故按角色＋城镇访问查找）；`IPrivateStoreDomainService.Withdraw(owner)`。

Application：

- `World/TownTransitDomainService`：注入 `IEnumerable<ITownAreaChangeObserver>`，在 `Cross` 结果为 `Transferred` 时、在 `LeaveTown` 成功离城时通知观察者。核对生产代码：`runtime.CrossInto/LeaveTown` 只有 `TownTransitDomainService` 调用，无其他入口。
- `Characters/OnlineCharacterRuntimeDomainService`：删除 `IPlayerTradeDomainService` 依赖与 `EndExact/CrossInto/LeaveTown` 三处 `Invalidate`。
- `Trade/PlayerTradeDomainService` 实现 `ITownAreaChangeObserver`（`Changed` → `Invalidate`）；新增 `Trade/PlayerTradeDepartureParticipant`（GeneralRuntime：采样 `Find`，离开时 `Close` 成功才交出通知）；新增 `Trade/PlayerTradeRegistration`（原 `ApplicationModule` 两行移入，并把同一实例登记为观察者与参与者）。
- `Pvp/StreetAssaultDepartureParticipants.cs`：邀请参与者（GeneralDurable，开关关闭返回 null；离开时复核仍是同一邀请后 `Close`，经步骤事务提交）、对局参与者（GeneralDurable，开关关闭返回 null；对局双方登记 `Affects`；离开时 `Depart`）。`StreetAssaultBattleDomainService.Depart` 以 `Disconnected` 结束并把离开者从回城请求中排除（`Finish` 新增 `leaving` 参数，已冻结的结束结果沿用）。`StreetAssaultInvitationDomainService.Find` 新增。
- 新增 `Pvp/StreetAssaultProbes`（注册时从配置读取两个探针开关）；两项街决斗服务改为注入它而不是 `IConfiguration`，`PvpRegistration.AddPvp(configuration)`、`ApplicationModule` 相应传参。原因见 Why。
- `Parties/AuraPartyTeleportDepartureParticipant`（GeneralRuntime：按本会话在城镇的访问采样邀请；离开时 `Cancel` 成功才交出通知）；`AuraPartyTeleportDomainService` 新增 `Find/Cancel`。
- `PrivateStore/PrivateStoreDepartureParticipant`（GeneralRuntime：采样本会话精确持有的摊位与在世访客；离开时 `Withdraw`）；`PrivateStoreDomainService.Withdraw` 只在内存中撤摊并 `ForgetVisitsTo`，不碰托管、不需要事务。
- 注册：`PartiesRegistration`、`PvpRegistration`、`PrivateStoreRegistration`、`PlayerTradeRegistration` 各用 `AddSessionDepartureParticipant` 登记。

Protocol（新投影全部 `SessionDepartureNoticeSegments.General`）：

- `Trade/PlayerTradeDepartureNoticeProjection` → `TradeProjection.SendClosureAsync(..., settled: false)`，与扫描关闭同一投影；`TradeRegistration` 登记。
- `Party/StreetAssaultInvitationSlice`：抽出 `StreetAssaultInvitationClosure.PublishAsync`（邀请方 `StreetAssaultInvitationClosedMessage`、被邀方 `ResponsePeerRefusal(0x85,4)`），扫描与新投影 `StreetAssaultInvitationDepartureNoticeProjection` 共用；`PartyRegistration` 不论开关都登记投影。
- `StreetAssault/StreetAssaultBattleCommands`：新增 `StreetAssaultBattleDepartureNoticeProjection` → `StreetAssaultBattleProjection.FinishedAsync`。`StreetAssaultBattleProjection` 改为单例（依赖全为单例，供单例投影持有）。`StreetAssaultTownFlags` 改为注入注册时读出的 `StreetAssaultTownFlagProbes`；`AddStreetAssaultBattleSlice(configuration)`，`ProtocolModule` 相应传参。
- `GuildContents/AuraPartyTeleportSlice`：新增 `AuraPartyTeleportDepartureNoticeProjection` → `AuraPartyTeleportDelivery.PublishAsync(Cancelled)`；`GuildContentsSlice` 登记。
- `PrivateStore/PrivateStoreClosureNotices.cs`：抽出主动关店的两条通知（访客 `ForceClosed`、摊位区域除店主外 `Closed`），`GamePrivateStoreCommandHandler.CloseAsync` 与新投影 `PrivateStoreDepartureNoticeProjection` 共用；`PrivateStoreRegistration` 登记。
- 各扫描任务只补了说明职责的注释，逻辑未改。

测试：

- 新增 `Sessions/Lifecycle/OccupancyDepartureTests.cs`（14 例，`Category=Unit`），见下方清单。
- `PrivateStoreVisitTests`：`EmptyCustody` 改为可放货的 `Custody`，并接入托管所有者与邮箱替身；新增 `A_stall_withdrawn_for_a_leaving_seller_keeps_its_goods_for_the_return_task`。
- `SessionDepartureComposition`：`SessionDepartureDomain` 增加交易、街决斗两服务、光环、摆摊（默认 Absent），`Participants` 加入 5 个新参与者；`Domain()` 映射 harness 的 `Occupancies`；`ComposeDelivery` 额外提供 `Sessions`、`Locations`（交易与摆摊投影需要）。`SessionDepartureDeliveries` 加入 5 个新投影。
- `SessionDepartureHarness`：新增 `Occupancies`（默认全部 Absent）；运行态构造去掉交易参数。表征测试体未改。
- 约 60 处 `new OnlineCharacterRuntimeDomainService(..., TestRequired.NoPlayerTrades)` 去掉最后一个参数，并删除 `TestRequired.NoPlayerTrades`；`ProtocolAlgorithmFixture` 构造城镇过渡服务时传入提供的 `ITownAreaChangeObserver`。
- `TownPresenceNotificationTests.NoStreetAssaultFlags` 改传 `StreetAssaultTownFlagProbes(false, false)`。
- `GameplayWriteEntryTableTests`：登记 `PrivateStoreDomainService.Withdraw(SelectedSessionIdentity)` 为 W（方法内调用 `GameplayWriteAssertion`）。交易、街决斗两服务、光环未在写入口表中，本单元未登记，普查违规集合保持基线原样（未新增）。

### Why

- **交易当次失效**：失效事实属于交易，时点属于城镇过渡。由过渡服务在移动的同一调用中通知观察者，交易自己置失效标记，不依赖惰性的 `CanMeet`。所以回到原区后 `CanMeet` 虽然成立，旧交易仍不可用。运行态服务因此不再依赖交易。
- **离开参与者的事务槽**：街决斗邀请与对局的改动都经事务提交（`Stage`），用 GeneralDurable；交易、光环、摆摊只改内存，用 GeneralRuntime。通知只在本步结算后交付，并在 General 段，排在原 9 段之后。
- **街决斗回城对象**：离开步骤执行时离开者仍在世界中。原 `ReturnToTownAsync([双方])` 只跳过不在世的会话，会把离开者送回城镇并投影其到达，所以 `Depart` 显式排除离开者。若回城失败，沿用原重试路径：扫描下一次 `Expire` 时离开者已不在世，自然被跳过。
- **摆摊**：撤摊只动内存。托管和退还仍只由退还扫描按库中托管负责，离开不再成为第二个退还者。
- **探针改为注册时读取的值**：编排方现在经参与者依赖街决斗两服务，经投影依赖 `StreetAssaultTownFlags`。若仍从 DI 注入 `IConfiguration`，所有组合生产模块但未登记 `IConfiguration` 的测试夹具都会解析失败（新增约 11 个非 Unit 失败）。曾试过可选 `IConfiguration?` 参数，但违反 `RequiredDependencyArchitectureTests`（禁止可选服务），已放弃。改为模块注册时读出开关值，与 `ProtocolModule` 原本在注册时读同一开关的做法一致，生产行为不变。
- **光环查找按角色＋访问**：`PartyBoundaryArchitectureTests` 禁止组队公开契约出现会话身份。参与者先用 `ITownAreaDomainService` 确认城镇成员属于本会话，再用其 `VisitId` 查找。

### Checks

- `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 个警告，0 个错误。
- `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'`（`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）：全部通过（Application 1374、Protocol 1089、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1）。
- `OccupancyDepartureTests` 14/14；`PrivateStoreVisitTests` 9/9；`SessionDepartureCharacterizationTests`、`ReplacedSessionDepartureTests`、`SessionDepartureEntryFailureTests` 通过，三个文件 `git diff` 为空。
- 变异检查（已还原）：让 `Depart` 不排除离开者，对局两例失败（离开者被送回城镇）；让城镇过渡不通知观察者，交易跨区／离城两例失败。
- 三项非 Unit 守护：21 个中 3 个失败，与 `verification/baseline.md` 逐条一致。未分类成员同样 8 个；原始期限仅 `CeraShopRuleService.cs:123`；违规持有者同样 14 个（含交易、街决斗两服务、光环、`StreetAssaultResultNotices`、`StreetAssaultTownFlags`，均为基线既有）。
- `python -B Tool/ProjectReferences/check.py`：Checked 13 production projects and 32 direct project references，通过。
- `git grep -n "IPlayerTradeDomainService\|trades\." -- Server/src/Dfo.Server.Application/Characters/OnlineCharacterRuntimeDomainService.cs`：无输出。
- 全量测试对照（含非 Unit）：在 HEAD `a3d3bed0e` 的 `git archive` 副本与本工作区各跑一次 `dotnet test Server/86JP.Server.slnx -c Release`。
  - HEAD 失败 83 例，本工作区失败为其子集。
  - 当时唯一新增的是 `RequiredDependencyArchitectureTests.No_production_constructor_takes_an_optional_service`，由可选 `IConfiguration` 方案引起。改为注册时读取开关后，该测试与受影响的各组已重跑通过。
  - 另有 6 例 HEAD 失败转为通过：`CommandRegistrationTests` 2 例、`TownPeerProtocolCommandFlowTests` 2 例，原因都是缺 `IConfiguration`；另 2 例 Host／Networking 偶发项。
  - `PartyCommandHandlerTests`、`PvpRoomInviteTests` 仍失败，错误与 HEAD 相同：测试夹具无法创建 `StreetAssaultBattleProjection`。
- Networking 集成（`PVF_ARCHIVE_PATH`）：`PlayerTradeWireTests`、`PartyEstablishmentWireTests`（含街决斗探针开启）、`GuildPartyTeleportWireTests` 共 15 例通过。

### 有意行为变更与对应测试

1. **RQ-009(a) 摆摊店主断线／回选**：来访者收到 `ForceClosed`（0x50），摊位区域除店主外收到 `Closed`（0x4F），帧与受众口径与主动关店相同，托管不动。
   - 测试：`OccupancyDepartureTests.A_stall_comes_down_with_its_seller_and_its_visitors_and_area_are_told`（断线、回选），`PrivateStoreVisitTests.A_stall_withdrawn_for_a_leaving_seller_keeps_its_goods_for_the_return_task`。
   - **需 A21 实机确认**：客户端在店主断线／回选时能正确处理这两条通知。
2. **RQ-009(b) 交易、街决斗、光环邀请的对方通知**：由约 1 秒扫描改为离开作业中即时登记，位于 XO-5 离开顺序组的 General 段（本人必达段与原 9 段之后，BestEffort）。
   - 交易：`A_trade_closes_with_the_side_that_left_and_the_other_side_is_told_in_the_departure`（断线、回选）、`An_accepted_trade_is_handed_over_closed_for_its_other_side`。
   - 街决斗邀请：`A_street_assault_invitation_is_withdrawn_with_either_side_and_the_other_is_told`（断线＋邀请方离开、回选＋被邀方离开）。
   - 街决斗对局：`A_street_assault_ends_with_the_fighter_who_left_and_only_the_other_goes_back_to_town`（断线、回选）。
   - 光环：`An_aura_teleport_waiting_on_the_leaver_is_cancelled_and_the_party_is_told`（断线＋成员离开、回选＋队长离开）。
   - 开关关闭：`With_the_probes_off_no_street_assault_is_sampled`。
   - 上述用例都断言帧在离开顺序组内、排在同区离场通知之后，且为 BestEffort。
3. 交易跨区／离城当次失效、同频道回原区后仍不可用、扫描关闭时对方收到现有关闭通知：`A_trade_ends_when_a_side_moves_and_stays_ended_when_it_comes_back`（跨区、离城）。这是失效时点的结构迁移，可观察结果与原「惰性判定」在回原区之前一致；回原区之后旧交易不可用，属本单元合同要求。

表征测试、到期时限、探针开关语义、托管退还、决斗补结算均未改。

### 各扫描任务保留／删除理由

五个扫描任务全部保留，扫描逻辑未改：

| 扫描 | 保留理由 | 发现离开者的分支 |
|---|---|---|
| `player-trade.expiry`（`TradeExpiryTask`） | 承担未接受邀请 1 分钟到期，以及关闭跨区／离城失效的交易并通知对方 | `IsUsable` 中 `CanMeet` 的「不在世」部分仅在离开参与者失败时可达，作为防御保留（注释已说明） |
| `street-assault.invitation-expiry` | 承担 30 秒时限，以及跨区、入队、入座、进入交易导致的失效 | 「不在世」判定作为离开步骤失败时的防御保留 |
| `street-assault.battle-expiry` | 承担加载 45 秒、战斗 3 分钟时限，以及回城失败后的 1 秒重试 | `Expire` 的 `Disconnected` 原因在离开失败或重试路径上仍可达，保留 |
| `aura-party-teleport.expiry` | 承担 10 秒时限、队伍变化与成员移动失效，以及冷却清理 | 成员已在城镇外（访问已变）时的取消由它承担，离开参与者只处理仍站在本次访问上的邀请 |
| `private-store.return` | 承担托管退还（持久资产保护，含重启后） | `ReturnAbandonedAsync` 中「摊位仍在内存且店主不在世」分支在撤摊后仅在离开失败时可达，保留为防御 |

### 剩余事项

- 光环：离开者已不在本次城镇访问上（例如已进入副本）时，邀请此前已因移动失效，仍由扫描取消，不由离开即时通知。
- 被删规则在现行文档中的陈述（运行态服务负责交易失效等），按计划留给 T-007 修正。

## Review Round 1

Independent Quick Review（独立评审者，未参与实现）。

- 对象：TASK-06 合同 Revision 1、Result（执行第 1 轮）；改动为基准 HEAD `a3d3bed0e` 上的未提交改动（`git diff HEAD` 61 个文件＋14 个新文件）。
- 范围与准则：Task Unit 快速评审＋Code 准则，局部范围；治理来源为 spec RQ-008/RQ-009、AC-008/AC-009，子合同 Constraints，inventory-session §5。

```yaml
kind: rks-review
verdict: approved
```

### 核对结论

1. 交易：`runtime.CrossInto/LeaveTown` 的生产调用方只有 `TownTransitDomainService`；`locations.Transfer/Depart` 也只经由运行态服务调用。因此观察者通知覆盖了全部区域变更路径，包括地下城、选图、街决斗开局、决斗房离城。通知条件与原运行态服务一致（`Transferred`／离城成功），失效标记在移动的同一调用中设置。`CanMeet` 只比较频道，所以同频道回原区后仍靠 `Invalidated` 保持不可用，测试覆盖跨区与离城两种情形。运行态服务已无交易依赖。离开时的关闭与扫描关闭共用 `Close` 和 `SendClosureAsync(settled:false)`。
2. 街决斗：`Depart` 把离开者排除在回城请求之外。回城在 GeneralDurable 步骤提交时执行；协调器只在提交成功后保留通知，回城失败时 `Restored` 为假，不投影，交给扫描重试。邀请关闭先经 `Stage`，提交后才交付通知。开关关闭时采样返回 null，扫描注册仍受原开关控制。生产宿主在注册时从 `context.Configuration` 读取开关；原实现由单例在构造时读一次，所以生产行为不变。`StreetAssaultBattleProjection` 改单例后无字段状态，依赖全为单例，并且 `ValidateScopes` 已开启。
3. 光环与摆摊：两者沿用原有的发帧入口，帧与受众同扫描或主动关店一致：光环取消经 `AuraPartyTeleportDelivery`，摆摊关店经 `PrivateStoreClosureNotices`。`Closed` 帧载荷原先取 `session.WireUserId`，现在取 `store.Owner.WireUserId`，两者是同一身份。`Withdraw` 只动内存，退还扫描按库中托管驱动；新增测试证明撤摊后托管仍在、扫描能邮寄退还。
4. 新投影都声明在 General 段。`SessionDepartureCharacterizationTests`、`ReplacedSessionDepartureTests`、`SessionDepartureEntryFailureTests` 三个文件对 HEAD 无差异。逐项比对扫描路径后，未发现 SC-7 之外的可观察变化：交易、邀请、光环、对局的帧与原因与扫描路径相同，只是时点提前。
5. 守护：`Withdraw` 已分类为 W。复跑三项非 Unit 守护，21 个中 3 个失败：未分类成员 8 个，违规持有者 14 个，原始期限检查仍是唯一既有失败，与 `verification/baseline.md` 一致。参与者构造参数只有领域服务或查询，没有工作单元、事务或发件箱。
6. 五个扫描都仍承担时限、移动失效、重试或托管退还职责，保留理由成立。只为发现离开者而存在的分支已注明作为防御保留。

### 复核证据

- `dotnet build Server/86JP.Server.slnx -c Release`：0 警告 0 错误。
- `Category=Unit`：全绿（Application 1374、Protocol 1089、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1）。
- 三项非 Unit 守护失败身份与基线一致；`Tool/ProjectReferences/check.py` 通过。
- 交易、组队街决斗、光环传送的线上测试，以及 PrivateStore、StreetAssault 相关测试（`PVF_ARCHIVE_PATH`）：Networking 15、Application 9、Protocol 5、Persistence 2，全部通过。

### 非阻断说明

- `Depart` 对已冻结结果、等待回城重试的对局也会重新排一次只送对方的回城。有 `Restored` 门控，不会重复投影；这样处理是合理的，记录供知悉。
- 店主在退还扫描前重登并重开摊位时，旧托管会与新摊位并存。这是既有行为：原实现中 `OpenAsync` 同样覆盖不在世的旧摊位，并非本单元引入。
