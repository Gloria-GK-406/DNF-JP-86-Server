# TASK-02 — 城镇与社交族判定点表征测试（Application）

## Task Unit Contract

- Revision: 1
- Outcome and references: 新增表征测试，按 Spec baseline 现状锁定 P6～P17、P21 的「拒／不拒 + 拒绝码或失败原因」，并锁定经这些入口可达的不对称：第 1 条（真实队伍：专家商店开店拒、摆摊开店不拒、街决斗邀请拒、决斗房拒、组队传送要求真实队伍）、第 2 条（转职只拒已接受交易、街决斗邀请拒未接受交易）、第 3 条（P6／P21 按会话查专家商店、P7 按角色）、第 4 条（摆摊只被专家商店开店查；转职、街决斗邀请、交易不查摆摊）、第 6 条（转职、街决斗邀请查决斗席；摆摊、专家商店、交易、攻坚招募不查）、第 7 条（攻坚招募成员不被转职、交易、街决斗查）、第 8 条（街决斗邀请不查摆摊、专家商店、攻坚、街决斗对局）。Spec RQ-001、AC-001；Plan T-001。
- Owned boundary: 只新增 `Server/tests/Dfo.Server.Application.Tests/` 下文件名含 `AdmissionCharacterization` 的测试（可与 TASK-01 的文件分开），必要时新增测试夹具辅助。不改生产代码与既有测试体。
- Required checks: 同 TASK-01（新测试在未改的生产代码上通过；Release 0 警告；Application `Category=Unit` 全绿）。
- Dependencies: TASK-01
- Result review: not-required — 同 TASK-01 的理由。

## Detailed Plan

现状依据：`../admission-recheck.md` §2.1 的 P6～P17、P21 行，§4 的不对称证据，§6 的已有覆盖（P13、P14、P16 已有部分覆盖，引用之）。

每个判定点：对其每个冲突活动一例被拒（带码），对上面列出的不对称「不查」一侧一例不被拒。owner 自身互斥（交易双方任意交易互斥 P12、摆摊已开 P6、决斗房已入座 P13、攻坚已是成员 P16、街决斗 `active` P10、街决斗对局 P11）各一例。非活动前提（城镇站位、真实队伍、同频道、决斗频道、大厅就绪）只在与不对称第 1 条相关时覆盖。P8（专家商店来访）只有站位前提、P18 无占用，不写用例，在 Result 中说明。P17 只覆盖真实队伍要求与「不查任何活动」（如队员在交易中仍可准备传送）。

做法同 TASK-01：沿用既有夹具，经 owner 公开写方法构造占用；测试名或注释标明 P 编号与不对称编号；只断言拒绝结果。

## Result

- Outcome: done
- Changed（只新增测试工程内文件，未改生产代码与既有测试体；A 编号＝recheck §4 不对称序号）：
  - `Server/tests/Dfo.Server.Application.Tests/Sessions/TownAdmissionCharacterizationWorld.cs`（夹具：基于 `ShopFixture` 的完整 DI＋SQLite，任意数量角色各占一个账号与连接，站在攻坚城镇 19 区域 0；只替身内容／配置：城镇地图、专职机器定义、决斗监听端口的频道种类、决斗地图、街决斗开关）
  - `…/Sessions/TownAdmissionCharacterizationTests.cs`（P6、P7、P21；类注释引用 P13、P14、P16 已有覆盖，说明 P8、P18 不写用例）
  - `…/Sessions/TownAdmissionCharacterizationTests.Social.cs`（P9～P12、P15～P17、A6）

| P | 测试（`TownAdmissionCharacterizationTests.` 方法名） | 不对称 | 已有覆盖（引用，未重复写） |
|---|---|---|---|
| P6 | `P6_an_expert_store_of_the_session_refuses_a_stall_as_already_open`（`AlreadyOpen`）；`P6_A3_an_expert_store_held_under_another_session_of_the_character_does_not_refuse_a_stall`；`P6_an_open_stall_refuses_a_second_one_as_already_open`（自身互斥）；`P6_A1_a_real_party_does_not_refuse_a_stall` | A1、A3 | — |
| P7 | `P7_A1_a_real_party_refuses_an_expert_store_as_invalid_state`（单人对照 `None`）；`P7_A4_an_open_stall_refuses_an_expert_store_as_invalid_state`；`P7_A3_an_expert_store_of_the_character_refuses_another_as_invalid_state`（本会话／另一会话，含自身互斥） | A1、A3、A4 | — |
| P9 | `P9_a_participation_refuses_a_career_change_as_wrong_place`（对照 `Unadvanced`）；`P9_A2_only_an_accepted_trade_refuses_a_career_change_as_trading`（未接受不拒）；`P9_A4_A7_…_does_not_refuse_a_career_change`（摆摊、专家商店、攻坚招募队长与成员、街决斗邀请双方均 `Unadvanced`） | A2、A4、A7 | — |
| P10 | `P10_a_pending_invitation_on_either_side_refuses_another`（自身互斥）；`P10_A1_a_real_party_on_either_side_refuses_an_invitation`；`P10_A2_any_trade_on_either_side_refuses_an_invitation`（未接受／已接受）；`P10_A4_A7_A8_…_does_not_refuse_an_invitation`；`P10_A8_a_battle_refuses_an_invitation_and_a_trade_only_through_the_fighters_town_standing` | A1、A2、A4、A7、A8 | — |
| P11 | `P11_a_fighter_of_a_battle_cannot_open_another_even_standing_in_town`（经城镇传送回城后仍被对局自身互斥拒绝；对照另一对可开） | — | — |
| P12 | `P12_A2_any_trade_on_either_side_refuses_another`（`CanInviteAsync` false、`Invite` null）；`P12_A4_A7_A8_…_does_not_refuse_a_trade` | A2、A4、A7、A8 | — |
| P13 | 用于 A6 的入座（见下） | A1 | `PvpRoomDomainServiceTests.Creating_is_refused_for_a_bad_map_or_password_a_party_member_or_a_seated_character`、`Entry_is_refused_without_changing_anything_when_full_not_waiting_already_seated_or_in_a_party`、`An_accepted_invitation_enters_the_room` |
| P14 | — | A1 | `PvpRoomDomainServiceTests.Inviting_is_refused_for_a_target_in_a_party_seated_outside_the_lobby_or_blacklisted` |
| P15 | `P15_A1_a_real_party_or_a_seat_refuses_the_matchmaking_queue_as_unavailable_in_lobby`（对照停在 `ChannelUnavailable`） | A1 | — |
| P16 | `P16_a_member_of_a_raid_recruitment_cannot_apply_to_another`（队长、成员均被 `CheckApplicantTarget`／`Request` 拒）；`P16_A1_a_real_party_does_not_refuse_a_raid_recruitment_and_is_left_on_joining` | A1 | 频道、容量、留席重入 `AntonRaidRecruitmentTests` |
| P17 | `P17_A1_the_party_teleport_requires_a_real_party_and_asks_no_activity`（单人与非队长 `PartyLeaderRequired`；队长摆摊、队员专家商店＋已接受交易时结果与无活动队伍相同，均为 `DestinationUnavailable`） | A1 | — |
| P21 | `P21_A3_only_the_sessions_own_expert_store_refuses_machine_maintenance`（分解机、附魔店各一；本会话商店 `InvalidState`，另一会话商店 `None`） | A3 | — |
| A6 | `P9_P10_A6_a_seat_refuses_a_career_change_and_an_assault_invitation_but_not_a_stall_an_expert_store_a_trade_or_a_raid`（同一入座事务内）；`A6_a_committed_seat_takes_its_holder_out_of_town_so_every_point_refuses_it_through_the_standing`（提交后） | A6 | — |

- Why：
  - 占用只经 owner 公开写方法构造（摆摊 `OpenAsync`、专家商店 `OpenAsync`／`TryOpen`、交易 `Invite`／`Accept`、街决斗邀请与对局、决斗房 `CreateAsync`、攻坚 `Create`／`Request`／`Respond`、组队 `RequestInvite`／`AcceptInvite`、副本占位 `TryClaim`）；服务全部取自 DI。用 SQLite，按 server-ci-release.md 不标 `Category=Unit`。
  - A3「另一会话的专家商店」只能用 `TryOpen` 构造（它不校验会话），与 TASK-01 相同。
  - A6：决斗房提交时把入座者移出城镇，因此提交后的入座对「不查入座」的判定方不可观察——它们都被城镇站位挡住（第二个 A6 用例锁定这一可观察结果）。唯一能区分「查入座」与「不查」的状态是入座事务提交前：入座已暂存可见（`FindSeated` 读暂存），角色仍在城镇。第一个 A6 用例在同一事务里先给出未入座时的对照，再入座比较。
  - A8 街决斗对局：对局提交即把双方移出城镇，街决斗邀请与交易都经站位被挡住，邀请本身不查对局这一点在提交后的状态下不可单独观察；用例锁定可观察结果并在注释中说明。
  - P11 自身互斥：同理，提交后的对局双方不在城镇；用城镇 owner 的公开写 `ReturnToTownAsync` 把一方送回城镇后再开对局，此时拒绝只能来自对局自身。
  - P17 的对照答案为 `DestinationUnavailable`（测试城镇没有传送目的地），它在队伍与同处检查之后，足以说明活动不影响前面的判定。
- Checks：
  - `dotnet build Server/86JP.Server.slnx -c Release`：0 警告、0 错误。
  - `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --no-build --filter 'FullyQualifiedName~AdmissionCharacterization'`：75 通过（TASK-01 的 46＋本单元 29）、0 失败、0 跳过。
  - `dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --no-build --filter 'Category=Unit'`：1536 通过、0 失败。
  - 带 PVF 的 Application.Tests 全量（`--no-build`）：8078 通过、25 失败、11 跳过；25 个失败与 `verification/baseline-failures.txt` 中 Application.Tests 的 25 条逐条一致，没有新增失败。
- Remaining：
  - P8 专家商店来访只查来访者与店主的城镇站位，P18 不查占用，按计划不写用例。
  - P15 `CancelAsync`（撮合房内取消）与 `WaitingCountsAsync`（计数跳过真实队伍／入座的票）：需要支持撮合的频道并完成配对才能造出撮合房，成本高未覆盖；入队 `CanQueue` 已锁定。
  - P16 `Create` 的 `Of(leader) is { CanEdit: false }`（已开打的攻坚队长再建招募）：需要完成攻坚开打（门票、入场），成本高未覆盖；留席成员按角色占位（`CanJoin` 的 `memberships.ContainsKey` 含留席）也未单测。
  - P17 光环组队传送 `OpenAsync`：真实队伍要求与无光环时同样返回 null，需佩戴有效光环才能给出可区分的对照，成本高未覆盖；公会组队传送已锁定同一口径。
  - P12 接受侧 `CanAcceptAsync`／`Accept` 只经 `IsUsable`（站位、同频道）判定，不查其他占用，未单独写用例。
  - P10 已发出邀请在条件不再满足时由每秒扫描 `RemoveInvalid` 关闭，属惰性释放（A10），不在本单元范围。
