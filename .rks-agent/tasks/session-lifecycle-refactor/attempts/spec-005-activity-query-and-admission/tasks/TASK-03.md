# TASK-03 — 协议层判定点表征测试（Protocol）

## Task Unit Contract

- Revision: 1
- Outcome and references: 新增表征测试，经协议命令入口按 Spec baseline 现状锁定 Q1、Q3～Q8、Q11～Q15 的「拒／不拒 + 回包码或失败原因」，以及第 6 条（组队查决斗席）、第 7 条（攻坚招募成员只在组队协议判定）、第 9 条（判定所在层，锁可观察后果）在协议入口上的后果。Spec RQ-001、AC-001；Plan T-002。
- Owned boundary: 只新增 `Server/tests/Dfo.Server.Protocol.Tests/` 下文件名含 `AdmissionCharacterization` 的测试，必要时新增测试夹具辅助。不改生产代码与既有测试体。
- Required checks: 新测试在未改的生产代码上通过；Release 0 警告；Protocol.Tests `Category=Unit` 全绿。
- Dependencies: TASK-02
- Result review: not-required — 同 TASK-01 的理由。

## Detailed Plan

现状依据：`../admission-recheck.md` §2.2、§6（Q1、Q3～Q6、Q8、Q12、Q13、Q15 已有部分覆盖，引用之）。

- Q1／Q5：邀请方或被邀方入座 → `Refused`（0x13）；Q3／Q5：任一方攻坚招募成员 → `RaidRecruiting`，双方都是成员时转招募小队邀请（不拒）；Q4／Q5：双方在城镇且一方有普通 run → `NotStandingInTown`（沿用 `PartyCommandHandlerTests.RunningParty` 夹具的 `FixedPresence`）；断言先后：入座先于站位与招募判定（同时满足时回 0x13）。
- Q6：招募成员改队伍设置 → `RaidRecruiting`；Q7：招募成员离队／踢人／转队长 → `RaidRecruiting`；Q8：踢人时任一候选有占位 → `NotStandingInTown`。
- Q11：占位中恢复疲劳 → 返回码 4；Q12：占位中公会志愿登记／移除／租用／取消 → 0x22；Q13：占位中整理仓库 → 无结果，整理携带物品不受影响；Q14：占位中选账号助战 → `AccountStrikerSelectRefusal`；Q15：练习房入座使用堆叠物品 → `PlaceNotAllowed`，普通决斗房入座不因此拒绝。
- 第 6 条锁定：入座者被组队拒绝（Q1），但入座本身不阻止 Q11～Q14（若构造可行，选一例）。

做法：沿用 Protocol.Tests 现有协议流夹具；测试名或注释标明 Q 编号与不对称编号；只断言回包码或领域结果，不断言帧序。

## Result

- Outcome: done
- Changed（只新增测试工程内文件，未改生产代码与既有测试体；A 编号＝recheck §4 不对称序号）：
  - `Server/tests/Dfo.Server.Protocol.Tests/Game/Admission/ProtocolAdmissionCharacterizationServer.cs`（夹具：Application／Infrastructure／Persistence／Networking／Protocol 全模块＋SQLite＋`RecordedOutbound`；请求按客户端字节体经已注册解码器解码，再交 `INetworkMessageDispatcher`，与客户端帧走同一入口；只读发送方及其他连接收到的消息与 owner 公开查询。替身只有内容／配置：攻坚城镇 19 地图、攻坚规则、决斗地图、决斗监听端口的频道种类；另手工接两处选角流程未跑到的接缝：`BindInventory` 按入场方式绑定背包与两种仓库，`GuildVolunteerContent` 提供公会志愿内容并沿用 `AccountStrikerSkillInfoFlowTests` 的完整角色入场载荷）
  - `…/Game/Admission/PartyAdmissionCharacterizationTests.cs`（Q1、Q3～Q8 及判定先后）
  - `…/Game/Admission/PlayerCommandAdmissionCharacterizationTests.cs`（Q11～Q15 及 A6／A7 对照）

| Q | 测试（类名.方法名） | 断言（拒绝／对照） | 不对称 | 已有覆盖（引用，未重复写） |
|---|---|---|---|---|
| Q1 | `PartyAdmissionCharacterizationTests.Q1_A6_a_seat_on_either_side_refuses_a_party_invitation`（邀请方／被邀方入座、无入座对照） | 拒绝 → `RequestPeerRefusal(0x13)` 且被邀方无消息；对照 → 邀请方无回包、被邀方收到邀请 | A6 | `PvpRoomInviteTests.A_party_invitation_from_or_to_a_seated_character_is_refused`；Networking `PvpDuelWireTests` |
| Q1 先后 | `Q1_the_seat_is_judged_before_the_town_standing_and_the_run` | 入座（已离城）且有 run → 0x13；同样离城（`LeaveTown`）有 run 无入座 → 0x08 | A9 | — |
| Q3 | `Q3_A7_a_raid_recruitment_member_on_either_side_refuses_a_party_invitation`（邀请方／被邀方／双方成员、无招募对照） | 0x13；双方成员转小队邀请，招募阶段小队邀请自身也回 0x13 | A7 | `PartyCommandHandlerTests.RunningParty` 中 Q3 用例在基线即失败（夹具构造 `StreetAssaultBattleProjection` 抛错） |
| Q3 先后 | `Q3_the_raid_recruitment_is_judged_before_the_run` | 招募成员且在城有 run → 0x13；仅 run → 0x08 | A9 | — |
| Q4 | `Q4_A5_a_run_on_either_side_refuses_a_party_invitation_as_not_in_town`（任一方 run、无 run 对照）；`Q4_A5_a_participation_without_a_run_does_not_refuse_a_party_invitation` | run → `RequestPeerRefusal(0x08)`（`NotStandingInTown`）；只有裸占位、无 run → 不拒 | A5 | RunningParty 中 Q4 用例基线失败 |
| Q5 | `Q5_A6_a_seat_on_either_side_refuses_accepting_a_party_invitation`、`Q5_A7_a_raid_recruitment_member_on_either_side_refuses_accepting_a_party_invitation`、`Q5_A5_a_run_on_either_side_refuses_accepting_a_party_invitation`（各含无占用对照） | 待处理邀请经组队 owner 预先建立；拒绝 → `ResponsePeerRefusal(0x13)`、双方仍无真实队伍、run 名单不变；对照 → 组成队伍 | A5、A6、A7 | `PvpRoomInviteTests.Accepting_a_party_invitation_while_either_side_is_seated_is_refused` 基线失败 |
| Q6 | `Q6_A7_a_raid_recruitment_member_cannot_set_party_information` | 成员 → `SetPartyInfoRefusal(0x13)`、无队伍；对照 → 建队 | A7 | RunningParty 中 Q6 用例基线失败 |
| Q7 | `Q7_A7_a_raid_recruitment_member_cannot_leave_remove_or_hand_over_a_party`（离队／踢人／转队长 × 成员／非成员） | 成员 → `LeavePartyRefusal`／`RemovePartyMemberRefusal`／`ChangePartyLeaderRefusal`(0x13)、队伍与队长不变；对照 → 离队、移除、换队长成功 | A7 | — |
| Q8 | `Q8_A5_a_participation_of_any_candidate_refuses_removing_a_member`（调用者／目标／其他在线队员持裸占位、无占位对照） | `RemovePartyMemberRefusal(0x13)`、三人队伍不变；对照 → 目标被移除 | A5 | 塔座位 `DungeonOwnerRoutingCharacterizationTests.Party.Removing_a_member_seated_in_a_tower_is_refused_before_any_tower_work`；`PartyCommandHandlerTests.Removing_a_member_in_a_run_is_refused_and_leaves_party_and_run_whole` |
| Q11 | `PlayerCommandAdmissionCharacterizationTests.Q11_A5_a_participation_refuses_weakness_recovery_with_code_4` | 裸占位 → 返回码 4；释放后同一请求 → 18（已满） | A5 | 塔座位 Application `WeaknessGoldRecoveryTests.Tower_member_cannot_buy_weakness_recovery` |
| Q12 | `Q12_A5_a_participation_refuses_every_guild_volunteer_mutation_with_0x22` | 登记／租用／取消／移除各自：裸占位 → `[0, 0x22]`；释放后同一请求成功（首字节 1） | A5 | 塔占位（替身登记表）`AccountStrikerSkillInfoFlowTests.Tower_occupancy_blocks_guild_volunteer_mutations` |
| Q13 | `Q13_A5_a_participation_refuses_sorting_a_cargo_but_not_the_bag`（个人仓库、账号仓库） | 裸占位 → `SortItemResponse(list, false, 1)`，同时整理背包成功；释放后仓库整理成功 | A5 | 塔座位 Application `WarehouseStorageTests.Tower_members_cannot_move_sort_or_change_cargo_but_can_sort_carried_items` |
| Q14 | `Q14_A5_a_participation_refuses_selecting_an_account_striker` | 裸占位 → `AccountStrikerSelectRefusal`；释放后同一请求（清空选择）→ `SupportCharacterStateMessage` | A5 | — |
| Q15 | `Q15_only_a_practice_room_seat_refuses_using_a_stackable_item`（练习房、普通决斗房） | 练习房入座 → 错误码 19（`PlaceNotAllowed`）；普通房入座与城内角色同为空槽的静默码 2 | A6 | Networking `PvpDuelWireTests.Practice_room_is_private_and_can_be_left_without_recording_a_match` |
| 第 6、7 条 | `A6_A7_a_seat_or_a_raid_recruitment_refuses_a_party_but_not_recovery_sort_or_striker`（入座、攻坚招募成员） | 组队邀请被拒 0x13（Q1／Q3），同一角色恢复疲劳 18、整理仓库成功、选助战成功，与无占用相同 | A6、A7 | — |

- Why：
  - 从协议入口驱动：每个请求按客户端字节体构造，经注册解码器与网络分发器到达 CMD handler，断言只看回包消息（拒绝码）与 owner 公开查询（队伍成员、队长、run、入座、站位）。handler 与服务全部取自容器，判定点从 Protocol 移入 Application 后测试不必改构造参数，也不引用 `PartyRunAdmission` 等将删除的内部类型。
  - 现有 `PartyCommandHandlerTests` 手工夹具在基线即因 `ProtocolAlgorithmFixture.Default<StreetAssaultBattleProjection>()` 无法构造而失败（基线失败清单 56～67、74～75 行），所以本单元不复用它，而用全模块组合重新覆盖 Q3～Q6。
  - 占用只经 owner 公开写构造：裸占位 `TryClaim`（无 run、无塔座位，用来锁「只问 F」）；run 用真实 run 存储 `BeginParty`（同时认领 Ordinary 占位，且不移出城镇——离城是城镇迁移的后续步骤，所以 Q4 在此可达，注释说明游戏中 Q2 先以同码拒绝）；入座 `CreateAsync` 并提交（提交即离城）；攻坚 `Create`／`Request`／`Respond`；队伍与待处理邀请经 `IPartyService`；无占用离城用 `ITownTransitDomainService.LeaveTown`。
  - Q7 的「招募成员身处真实队伍」只能经组队 owner 写构造（协议路径会被 Q3 拒绝），这是让 Q7 单独起作用的唯一状态，测试注释已说明。
  - 应答侧各原因在线上都映射为 0x13，看不出由哪个判定拒绝；判定先后（入座先于站位与 run、招募先于 run）在邀请侧锁定，那里站位与 run 回 0x08。
  - 新测试使用 SQLite，按 server-ci-release.md 不标 `Category=Unit`；不读 PVF（无 `PVF_ARCHIVE_PATH` 时同样 45 例全过），因此 Release 云端无档案时照常执行。
- Checks：
  - `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告、0 错误。
  - `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf dotnet test Server/tests/Dfo.Server.Protocol.Tests -c Release --no-build --filter 'FullyQualifiedName~AdmissionCharacterization'`：45 通过、0 失败、0 跳过；不设 `PVF_ARCHIVE_PATH` 同样 45 通过。
  - `dotnet test Server/tests/Dfo.Server.Protocol.Tests -c Release --no-build --filter 'Category=Unit'`：1149 通过、0 失败。
  - 带 PVF 的 Protocol.Tests 全量（`--no-build`）：2827 通过、27 失败、0 跳过；27 个失败与 `verification/baseline-failures.txt` 中 Protocol.Tests 的 27 条逐条一致，没有新增失败。
- Remaining：
  - Q3／Q5「双方都是招募成员转小队邀请／应答」：小队邀请只在攻坚开打后（`Attacking`／`Break`）放行，招募阶段它自身也回 0x13，与单方成员不可区分；要观察转向需完成攻坚开打（门票、入场），成本高未覆盖，用例只锁定招募阶段的 0x13。
  - Q3／Q5 的 `IsPreparing` 分支（小队准备中转 `PrepareSquad`）与 Q6 的 `IsPreparing`／`IsLeased` 放行：同样需要攻坚进入准备阶段，未覆盖。
  - 入座与招募的先后：两者在邀请侧都回 0x13，线上不可区分，未单独写用例；应答侧所有原因都回 0x13，先后只在邀请侧锁定。
  - Q12 的 `:40`「使用须在 run 中」是前提不是冲突，未写用例（已有 `AccountStrikerSkillInfoFlowTests.Guild_volunteer_rental_debits_once_survives_a_session_and_is_invalidated_on_withdrawal` 覆盖）。
  - 第 9 条（判定所在层）只能锁可观察后果：上述全部用例从协议入口断言，与判定所在层无关；Q1 组队 type 0 路径在写单元外判定这一点外部不可观察，未覆盖。
  - Q2、Q9、Q10、Q16～Q19 不在本单元范围。
