---
kind: rks-spec
contract:
  path: ./TaskContract.md
  revision: 2
state: ready
---

# Specification: 副本离开经单一触发点

## Why and Outcome

角色离开普通副本 run 有 10 条路径（L1～L10，编号同 `../../inventory-dungeon-admission-outbox.md` §1.2）。今天每条路径在域离场之后，各自直接追加三种共享收尾：

- 投递登记表移除（`DungeonRunDeliveryRegistry`）；
- 副本 Buff 清除（`DungeonBuffProjection.ClearAsync`）；
- 卡牌展示取消（`IDungeonCardPresentationControl.Cancel`）。

三种收尾的对象成员、条件与时机各不相同。L10 还经 `IDungeonRunParticipantDepartureSink` 这个只为它存在的接缝调用登记表；登记表同时冒充 Abstractions 中的领域契约 `IDungeonRunProjectionDomainService`。

完成后，10 条路径都只做一件事：在域离场已成立的时点调用**副本离开触发点**，交出 run、成员与原因。三种共享收尾是各自协议切片登记的**副本离开参与者**，自己按原因与成员事实声明是否适用。新增一种副本离场收尾只加一个参与者；新增一种离场路径只调用触发点。客户端看到的帧、各路径的收尾对象与路径专属收尾都不变。本阶段零有意行为变更。

## Definitions

- **副本离开（departure）**：一次触发携带的不可变值，内容如下：
  - run ID；
  - 离开原因；
  - run 快照（触发时路径持有的 run 状态，可为空，例如 run 已删除）；
  - 成员列表。每个成员含角色 ID、路径所知的会话标识（入场中止等尚未冻结会话的路径为空），以及成员事实「已结束」：本次域离场是否确实把该角色从 run 中释放。
- **离开原因**：一个原因对应一条路径——`PartyReturn`（L1 EPLP 离开）、`GiveUp`（L2）、`PartyLeave`（L3）、`ReturnTimer`（L4 通关／全灭回城计时）、`NewRun`（L5 进新本离开旧 run）、`EntryAbort`（L6）、`ReturnToSelection`（L7）、`AntonRaidMember`（L8）、`GuardianAltarReturn`（L9）、`SessionDeparture`（L10）。名称可在实现中调整，但必须一一对应，不为区分同一路径内的成员而另造原因。
- **触发点**：唯一执行副本离开的入口。Application 与 Protocol 的离场路径都能调用它。
- **副本离开参与者**：某个协议切片登记的收尾。它声明自己的槽位，以及在哪些原因、哪些成员上执行；它看不到也拿不到事务、工作单元与发件箱；要发的帧交给编排方，由编排方登记。
- **离开槽位顺序表**：一处集中定义的参与者先后顺序。只给有依赖的槽位排序，例如 Buff 清除要先读冻结受众，所以必须在登记表移除之前；无依赖的参与者进通用槽。
- **冻结受众**：登记表中该 run 在入场时冻结的会话集合。

## Scope

包含 TaskContract Scope In 全部各项。不包含 TaskContract Scope Out 各项。尤其以下几点保持现状：

- 任何路径的收尾矩阵不补齐；
- 路径专属收尾不动；
- 塔、决斗房的离场 sink 不动；
- 非离场场景的卡牌取消不动；
- D-04 其他实例不动。

## 现状收尾矩阵（被保护的行为）

「已结束」指本次域离场释放了该角色。Buff 清除只在会话在世，且 run 为带公会 Buff 的公会副本或该角色入场时有生效巨龙卡时才发帧（`ClearAsync` 内部条件）。

| 路径 | 登记表移除 | Buff 清除（帧位置） | 卡牌取消 |
|---|---|---|---|
| L1 EPLP 离开 | 结束单元释放的每个角色 | 回城成员中已结束者，且发起者在其中；在同伴决定帧（XO-2）与发起者应答之前 | 每个回城成员，不论是否结束（现于结束单元之前） |
| L2 放弃 | 放弃者，已结束时 | 放弃者，已结束时；在组队投影与放弃应答之前 | 放弃者，不论是否结束（现于单元之前） |
| L3 副本中离队 | 离队者，离队后已不在 run 时 | 同左条件；在组队投影之前 | 不执行 |
| L4 回城计时（普通分支） | run 结束时，冻结受众全部会话 | 冻结受众中属于结束参与者的会话 | run 结束时，冻结受众全部会话 |
| L5 进新本 | 前一 run 与新 run 不同的每个入场成员 | 其会话属于前一 run 冻结受众者；在新 run 登记之前 | 不执行 |
| L6 入场中止 | 中止成功时，全部参与者 | 不执行 | 不执行 |
| L7 回村／回选本 | 每个已结束角色 | 冻结受众中已结束者；在回村应答之前 | 不执行 |
| L8 安图恩成员离场 | 该成员，无论 run 是否仍在、离场单元是否执行 | 不执行 | 不执行 |
| L9 守护祭坛截止回城 | 该成员，离场单元成功时 | 不执行 | 不执行 |
| L10 会话离开 | 离开者，run 结束提交后 | 不执行 | 不执行 |

可达性说明：

- **L1 的两种边角**：
  - 「结束单元释放了别人却没释放发起者」：发起者的 run 来自本命令内 `runs.Find(发起者)`，整 run 结束会释放全部未释放成员；同命令内先行的守护祭坛放弃、祭坛结算都不释放 run 成员。所以这种情况在单一执行器线程中不可达。
  - 「释放集合为空」：同理不可达。若出现，现状是卡牌已取消、其余跳过。
  - 处理：迁移后两者都按上表行为保持，靠「已结束」成员事实区分，不靠路径分支。
- **L7 Buff 的前置条件**：现状只在公会 Buff 副本或有巨龙卡时才读冻结受众，这一条件与 `ClearAsync` 的内部条件等价。

## Requirements

| ID | Requirement |
|---|---|
| RQ-001 | 迁移开始前，以表征测试固定上表每条路径每个格子的现状，包括「不执行」格，以及 L1、L4、L5 的成员粒度：L1 卡牌对全部回城成员、登记移除只对已结束者；L4 登记与卡牌对全部冻结会话、Buff 只对结束参与者；L5 Buff 只对前一 run 冻结受众中的会话。表征同时断言 Buff 帧在该路径帧序中的位置，以及相邻的路径专属结果（回城、组队投影、生命周期记录），只在已有测试未覆盖处补充。迁移期间表征测试只允许机械引用调整。 |
| RQ-002 | 存在唯一的副本离开触发点。L1～L10 都只经它交出离开（run ID、成员、原因、可选快照），不再直接调用登记表移除、离场用的 Buff 清除或离场用的卡牌取消。在工作单元中完成域离场的路径，于该单元返回（已提交）之后触发；单元抛错（回滚）时不触发。L6 于直接中止成功后触发。L8 在未执行离场单元时仍按现状触发。 |
| RQ-003 | 三种共享收尾各是一个由所属协议切片登记的参与者，并按原因与成员事实声明适用范围，使上表在迁移后保持不变。参与者在快照为空时完成自己的收尾，或按上表不执行。离开槽位顺序表在一处集中定义；参与者必须登记到表中的槽位，未知槽位在构建时被拒绝。编排方与触发点的构造依赖中没有任何具体收尾功能。 |
| RQ-004 | 副本离开参与者类型（含其嵌套动作类型）不得注入工作单元、事务作用域或访问器、发件箱（含命令发件箱、投影、出站排序）。结构测试强制这一点，并以违规反例证明会被拒绝。参与者要发出的帧交给编排方，编排方在该参与者成功后按交出顺序登记到对应会话的连接。 |
| RQ-005 | 失败语义（D10）：一个参与者抛错，不阻止其余参与者执行；失败参与者交出的帧不登记；每个失败都被记录；全部参与者执行后，触发点把失败抛还调用路径（单个原样抛出，多个合并抛出），调用路径沿用现有失败处理。已提交的域离场不回滚、不重做。参与者重复执行安全：对已移除的成员再次移除、对不在世的会话清 Buff、对无展示的角色取消卡牌，都是无副作用的空操作。 |
| RQ-006 | L10：会话离开编排中的副本参与者在 run 结束提交后的后继步骤里调用触发点（原因 `SessionDeparture`，快照取采样时的 run），随后照旧完成安图恩成员离场，不再依赖 `IDungeonRunParticipantDepartureSink`。断线、回选、选角顶替三条入口的会话离开效果、通知顺序与安图恩处理不变。 |
| RQ-007 | `IDungeonRunParticipantDepartureSink` 与 Abstractions 中的 `IDungeonRunProjectionDomainService` 已删除。`DungeonRunDeliveryRegistry` 仍声明在 Protocol 程序集，不实现任何 Abstractions 契约；Protocol 中原经该契约查找、登记的消费方改为直接使用登记表类型。登记表仍按写入口分类登记。 |
| RQ-008 | 本阶段无有意可观察行为变更。成功路径（含非失败分支）上的帧、受众、收尾对象与路径专属结果与表征一致。触发时机统一后只在失败边角出现的差异，逐项列在 spec-result 中并说明理由，交根控制器按根 SC-9 归类。已知候选有： (a) L1、L2 的卡牌取消由单元之前移到单元提交之后，单元抛错时不再取消； (b) 一个收尾失败时，其余收尾仍执行； (c) L1 中已结束但不在回城成员内的角色（例如其当前视图加载失败），若会话在世，会补发 Buff 清除。凡发现成功路径上的差异，停止并回报根控制器。 |
| RQ-009 | 构建 0 警告；`Category=Unit`（含结构守护）全部通过；`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests` 的失败身份是 Spec baseline 上记录集合的子集；带 PVF 的测试（`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）不出现 baseline 同组以外的失败；`python -B Tool/ProjectReferences/check.py` 通过。 |

## Acceptance Criteria

| ID | Covers | Criterion |
|---|---|---|
| AC-001 | RQ-001 | 表征测试清单逐格对应上表 30 个格子，加 L1、L4、L5 的成员粒度分支。这些测试在「Spec baseline + 表征测试」的提交上通过，在完成提交上仍通过；该测试文件在迁移提交区间的 `git diff` 只含机械引用调整（`using`、类型名）。不可达或无法经入口构造的格子（如 L1 的两种边角）在测试旁注明，并以更低一层的驱动或参与者测试覆盖其迁移后的规则。 |
| AC-002 | RQ-002 | `git grep` 显示：触发点的调用方恰为 L1～L10 十处；`RemoveParticipant`／Buff `ClearAsync`／卡牌 `Cancel` 的剩余调用点只在参与者内部和非离场场景（`GameCardCommandHandler` 等）。测试证明：结束单元抛错时触发点未被调用；L8 在 run 已删除时仍移除登记。 |
| AC-003 | RQ-003, RQ-005 | 编排方测试覆盖以下情形： (1) 槽位顺序：Buff 参与者先于登记表参与者，并读到移除前的冻结受众； (2) 未知槽位被拒绝； (3) 快照为空时 Buff 不执行、登记移除照常； (4) 失败注入：一个参与者抛错时其余仍执行、其帧未登记、失败被抛还调用方、编排方未回滚任何已提交状态； (5) 重复触发为空操作。结构测试断言编排方构造依赖中无具体收尾功能。结果中给出「新增一种副本 Buff 清除」的改动闭包示例：只含一个参与者及其登记。 |
| AC-004 | RQ-004 | 结构测试枚举全部副本离开参与者及其动作类型，拒绝构造参数含 RQ-004 所列类型；违规反例被拒绝；扫描能找到测试自己的合规参与者，证明不是空扫描。 |
| AC-005 | RQ-006 | spec-001 的 `SessionDepartureCharacterizationTests` 测试体不变并通过。直接替身或断言被删接口的测试（`SessionDepartureParticipantTests`、`SessionGenerationOwnershipTests`、`SelectCharacterReturnTests` 等）只把 sink 替身换成触发点替身，并保持等价断言：相同的先后位置（run 结束之后、安图恩成员离场完成之前）、相同的 run 与角色、相同的不触发条件。每处替换在 spec-result 中逐条列出。L10 的 AC-001 表征通过。 |
| AC-006 | RQ-007 | `git grep` 证明两个接口在 `Server/` 下无引用；`DungeonRunDeliveryRegistry` 的类型声明不含 Abstractions 接口；`GameplayWriteEntryTableTests` 中登记表的分类保持。 |
| AC-007 | RQ-008 | spec-result 设「行为变更」小节：结论为无有意行为变更，并逐项列出 RQ-008 所述失败边角差异（实际出现的）及理由；另设「注意事项」小节交根 SC-12（含 L6／L8／L9／L10 是否补 Buff 清除待用户裁定）。 |
| AC-008 | RQ-009 | 完成提交与 Spec baseline 上的构建、Unit、三项守护、PVF 组、引用检查输出及失败身份对照，记录在 `verification/completion-evidence.md`（基线记录在 `verification/baseline.md`）。 |

## Constraints

- TaskContract Constraints 全部适用。
- 触发点必须同时能被 Application（L10）与 Protocol（L1～L9）调用，且不引入 Application 对 Protocol 的项目引用。
- 表征测试的观测点必须在迁移前后都存在：登记表经 `DungeonRunDeliveryRegistry` 读取，卡牌取消经 `IDungeonCardPresentationControl` 观察，Buff 经出站帧观察。
