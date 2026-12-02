---
kind: rks-plan
spec:
  path: ./spec.md
mode: task-units
state: ready
---

# Implementation Plan: 活动存储成为在线会话活动的唯一回答者

## Planning Choice

配置了 `attention_review: on-drift`；后续单元的细节依赖前面单元的产出——各 owner 的写入点要在存储形状定下后逐个确定，双读对照暴露的不一致要回到对应 owner 修正，切换与删除只能在全部种类对照通过之后。11 个 owner 跨十余个领域，按单元交接、逐个提交，能在多次上下文压缩后仍守住「准入零变化、唯一写方」的总目标。

## Approach and Shared Decisions

- **位置与可见性**：活动存储是 Application 内部类型（`Application/Activities/CharacterActivityStore.cs`，`internal sealed`），写成员只对 Application 可见；全部 11 个 owner 都在 Application，Protocol 无法写入。登记在 `AddActivities()`，单例。
- **存储形状**（Spec Definitions 的落地）：
  - 按角色键的种类：每个种类一张「角色 → 持有会话（可空）」表；按会话键的种类：每个种类一个持有会话集合。
  - 写成员（名称在 TASK-01 定稿）：按角色键 `Hold(kinds, character, holder?, write)`／`Drop(kinds, character, write)`；按会话键 `Hold(kinds, session, write)`／`Drop(kinds, session, write)`；离开 `EndSession(session)`（只由离开编排调用，立即）。`write` 为 `Staged | Immediate`。传入的 kinds 必须全属同一键别，否则抛错。
  - 按角色键写入时 holder 为空：存储取 `ISelectedSessionDomainService.FindByCharacter(character)` 作为持有会话，仍为空则条目无持有会话。
  - 暂存：首个暂存写入时在当前可写事务登记一个参与者（`CommitCanFail = false`，`SupportsReadOnly = false`），存储以 `ConditionalWeakTable<IDomainTransaction, …>` 找回本事务的暂存，读取时不登记事务；提交应用、回滚丢弃。立即写入直接改已生效状态。
  - 读成员：`Read(session, wanted)`（按会话键种类匹配精确持有会话，按角色键种类匹配 `session.CharacterId` 的条目）、`ReadCharacter(character, wanted)`（只允许按角色键种类）。摆摊种类额外要求持有会话 `IsInWorld`。读成员不做「当前选中」限定，限定留在 `CharacterActivityReading`。
  - 存储依赖：`IDomainTransactionAccessor`、`ISelectedSessionDomainService`，不依赖任何 owner。
- **写方接入原则**：owner 在自己状态的汇聚点写入（暂存参与者的 Set／Put、提交应用、直接改动的私有方法），不在调用方追加；写入方式按「该状态是否随事务回滚」选 Staged／Immediate。每接入一个种类，就把它加入双读对照集合。
- **双读对照**：TASK-01 在 `CharacterActivityReading` 加对照钩子：读取器给出的结果中属于「已接入种类」的部分，与存储对同一键的回答比较，不一致立即抛 `InvalidOperationException`（带种类、键与两边值）。已接入种类集合是 Activities 内部的一个常量，每个写方单元扩充它。钩子在切换单元删除。
- **离开失效**：`SessionDepartureCoordinator.End` 在第一步调用 `EndSession(session)`（与其他尾部步骤同样「各自尝试、失败收集」）。
- **种类 → owner 分组**（O 编号沿盘点 §2.1）：

| 种类 | O | owner | 键别 | 预期写入方式 |
|---|---|---|---|---|
| OrdinaryDungeon／IllusionTowerDungeon／BossTowerDungeon | O1 | `DungeonParticipationDomainService` | 角色 | 暂存（TryClaim／Release）；立即（ReleaseCommitted） |
| IllusionTowerSeat | O2 | `IllusionTowerDomainService` | 角色 | 暂存（Changes.Add／Put） |
| BossTowerSeat | O3 | `BossTowerDomainService` | 角色 | 暂存 |
| OrdinaryRun | O4 | `DungeonRunStore` | 角色 | 立即（Publish／Release／Remove）；队伍成员派生见 TASK-03 |
| DuelSeat／PracticeDuelSeat | O5 | `PvpRoomDomainService` | 角色 | 暂存（Changes 的房间暂存） |
| TradeUnaccepted／TradeAccepted | O7 | `PlayerTradeDomainService` | 会话 | 待查（Invite／Accept／Close） |
| StreetAssaultInvitation | O8 | `StreetAssaultInvitationDomainService` | 会话 | 待查 |
| StreetAssaultBattle | O9 | `StreetAssaultBattleDomainService` | 会话 | 待查 |
| PrivateStall | O10 | `PrivateStoreDomainService` | 角色（持有会话在世） | 立即（Open）；关闭待查 |
| ExpertStoreOfSession／ExpertStoreOfCharacter | O11 | `ExpertStoreDomainService` | 会话／角色 | 立即（TryOpen、`Remove`） |
| RaidRecruitment | O12 | `AntonRaidDomainService` | 会话 | 待查 |

不入存储：O6（决斗大厅 ready，前提）、O13～O17（不是任何判定方询问的活动）。

## Work and Dependencies

| 包 | 结果 | 覆盖 | 依赖 | 为什么单独成包 |
|---|---|---|---|---|
| T-001 | 活动存储、写入口登记（W／R）、离开编排尾步失效、双读对照钩子（空集合）、存储单元测试与离开失效测试 | RQ-001、RQ-004、RQ-006（机制） | — | 其余单元的落点；不改任何 owner，行为零变化 |
| T-002 | 事务暂存族写方：副本占位（O1）、两塔座位（O2、O3）、决斗席（O5）接入并纳入对照 | RQ-002、RQ-003 | T-001 | 同一种「暂存参与者」接入方式，同一批副本／决斗测试把关 |
| T-003 | 普通 run（O4）接入：发布、释放、移除；队伍成员派生的路径分析与处置 | RQ-002、RQ-003 | T-001、T-002（占位与 run 的先后在入场中互相印证） | 派生口径最复杂，需独立分析与可能的时序差异记录 |
| T-004 | 按会话键族写方：交易（O7）、街决斗邀请（O8）与对局（O9）、攻坚招募（O12）；释放统一（不对称第 10 条）测试 | RQ-002、RQ-003、RQ-008 | T-001 | 同为会话键、同受扫描与离开两路释放 |
| T-005 | 商店族写方：摆摊（O10）、专家商店（O11） | RQ-002、RQ-003 | T-001 | 派生口径（在世、两种键）集中在此 |
| T-006 | 双读对照检查点：全部 16 种在对照集合中，跑 Unit、三项守护、全量含 PVF，归因并修正不一致，记录结果 | RQ-006 | T-002～T-005 | Spec 要求的独立对照提交，须早于切换 |
| T-007 | 切换：查询、准入、按角色入口、组队准入只读存储；删除读取器、对照钩子与窄入口（可删时）；判定方 DI 收敛；替身测试改写；守护 (a)(b) | RQ-005、RQ-009、RQ-010 | T-006 | 删除与守护只能在对照通过之后 |
| T-008 | 平行索引论证与删除、派生口径／离开失效／释放统一测试补齐、失效文档语句最小修正、spec-result 素材表 | RQ-003、RQ-007、RQ-012 | T-007 | 论证需看到切换后各查询成员的剩余调用方 |

每个单元提交前：`Category=Unit` 全绿（双读对照在 Unit 中生效即为把关），Release 0 警告；涉及副本、塔、决斗的单元另跑对应的带 PVF 测试类。

## Verification

- 每个单元按其 Task 合同的检查通过后提交；T-006 的提交就是 AC-006 的对照提交。
- 完整结果评审（reviewing-work，新起独立评审者）核对：写入点／释放点表与代码一致、写入方式与 owner 回滚语义一致、派生口径、离开失效、表征测试零改动、守护有效。
- 新鲜验证按 [verification/baseline.md](verification/baseline.md) 的判定口径执行，写 `verification/completion-evidence.md`。

## Next Planning Boundary

下一个单元是 TASK-01（T-001）。T-002～T-005 互不依赖，可按顺序规划；各单元「待查」的写入方式在其 Task 规划时读 owner 代码确定。T-007 的窄入口去留、T-008 的论证结论依赖 T-006 的对照结果。
