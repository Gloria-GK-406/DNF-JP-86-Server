---
kind: rks-task-contract
revision: 2
state: ready
parent: ../../TaskContract.md
contributes_to: [SC-3]
depends_on: []
---

# TaskContract: 副本离开生命周期（子 Spec spec-002）

## Context

### Source Request

根契约（`../../TaskContract.md`，revision 2，独立评审 approved）引用的用户原话（2026-12-02）：「ok，没问题可以进行方案设计了。让astra审核一下……完成后直接起任务契约完成任务吧。记得在任务契约里加最后同步更新架构文档和设计。全部完成后自己走pr合并。后续行为除非发生重大偏差，我都全权授权你执行。事后告诉我需要注意的事项就行。」

Multi Spec 根控制器（`../../multi-spec-map.md`）给本子 Spec 的有界结果：`refactoring-plan.md` 阶段 0.3（副本离场表征测试）加阶段 2 全部步骤 2.1～2.4。贡献根 SC-3；同时保持根 SC-1 中与副本有关的部分（会话离开编排里的副本参与者）在改为调用副本离开触发点后仍满足。

### Current Situation

现状细节见 `../../inventory-dungeon-admission-outbox.md` §1（行号取自 e147abefe，执行时以当前代码为准）。要点：

- 角色离开普通副本 run 有 10 条路径（L1 EPLP 离开、L2 放弃、L3 副本中离队、L4 通关／全灭回城计时、L5 进新本离开旧 run、L6 入场中止、L7 回村／回选本、L8 安图恩成员离场、L9 守护祭坛截止、L10 选中会话离开）。L1～L9 在 Protocol 各命令中、L10 在会话离开编排的副本参与者中，各自在域离场之后直接追加共享收尾。
- 共享收尾有三种：投递登记表移除（`ParticipantDeparted`，10 条都有）、副本 Buff 清除（`DungeonBuffProjection.ClearAsync`，仅 L1、L2、L3、L4、L5、L7，且条件与对象各不相同）、卡牌展示取消（`IDungeonCardPresentationControl.Cancel`，仅 L1、L2、L4）。调用时机与条件也不一致：L6 在无事务的直接中止成功后；L8 不论 run 是否实际结束都移除登记；L4 对全部冻结会话移除登记与取消卡牌、只对实际结束者清 Buff；L1 的卡牌取消在工作单元之前。
- spec-001（seal `399f4f9b0`）已把 L10 迁入会话离开编排：`DungeonRunDepartureParticipant`（Application）先在一个步骤里结束 run，提交后在后继步骤里逐个调用 `IDungeonRunParticipantDepartureSink`，并完成安图恩成员离场。该 sink 接口只服务于这一条路径，唯一实现是 `DungeonRunDeliveryRegistry`。
- `DungeonRunDeliveryRegistry` 位于 Protocol，同时实现 `IDungeonRunParticipantDepartureSink` 与 Abstractions 中的 `IDungeonRunProjectionDomainService`（D-04 所指冒名领域契约：只有 Protocol 实现与使用，Protocol 中约 20 个命令与投影经它查找、登记、移除 run 的冻结会话）。
- 已有表征 `DungeonDepartureProtocolCharacterizationTests` 只覆盖部分路径的帧序与 run／队伍／登记表状态，不覆盖 Buff 清除与卡牌取消的逐路径矩阵。

本子 Spec 基于任务分支当前提交（spec-001 封存后，b821cca0a 或根控制器给定的 Spec baseline）。

## Goal

角色离开普通副本 run 的 10 条路径都经同一个副本离开触发点交出「哪个 run、哪个冻结会话离开、因何离开」；投递登记表移除、副本 Buff 清除、卡牌展示取消这三种共享收尾由各自所属的协议切片作为参与者登记，按离开原因声明是否适用，保持每条路径现有的收尾矩阵与帧顺序；新增一种副本离场收尾只需加一个参与者，新增一种离场路径只需调用触发点。旧的直接调用与 `IDungeonRunParticipantDepartureSink` 删除，`DungeonRunDeliveryRegistry` 回到协议内部，不再冒充领域契约。

## Scope

### In

- 表征测试（方案 0.3）：L1～L10 每条路径在现状下的共享收尾矩阵——登记表移除（对哪些成员）、Buff 清除（对哪些成员、何种 run 下发帧、帧在该路径帧序中的位置）、卡牌取消（对哪些成员），以及与之相邻的路径专属可观察结果（回城、组队投影、生命周期记录）；在迁移前的 Spec baseline 上通过。
- 副本离开触发点、离开原因、参与者契约与编排方（方案 2.1）：触发点携带 run ID、离开成员的冻结会话标识与原因，run 快照按需提供、run 已删除时为空；在工作单元中完成域离场的路径于该单元提交后触发，无事务的直接中止（L6）于中止成功后触发。
- 三种共享收尾成为参与者，各由所属切片登记，按原因声明适用范围（方案 2.1）。
- L1～L9 改为调用触发点并删除各自对三种共享收尾的直接调用（方案 2.2）。
- 会话离开编排中的副本参与者（L10）改为调用触发点（方案 2.3）。
- 删除 `IDungeonRunParticipantDepartureSink` 与路径中残留的直接调用；`DungeonRunDeliveryRegistry` 不再实现 `IDungeonRunProjectionDomainService`，该 Abstractions 契约删除，Protocol 消费方直接使用声明在 Protocol 程序集内的登记表类型（方案 2.4；「协议内部」指不经 Abstractions 契约暴露，C# 可见性由 Spec 决定）。
- 因上述删除而失效的现行文档语句可同步修正。

### Out

- 补齐或改变任何路径的收尾矩阵，包括 L6／L8／L9／L10 是否补 Buff 清除、L3／L5～L10 是否补卡牌取消（行为变更，保持现状）。
- 路径专属收尾的迁移：回城投影、组队投影、守护祭坛背包恢复、祭坛结算、重试意图、选本意图消费、安图恩 `EnableClear` 与成员离场完成等仍留在各路径。
- 域内离场语义：副本占位释放、生命周期记录（`DungeonParticipantLeft`）、`EndRun`／`Release` 的事务归属不变。
- 幻影塔、魔塔的离场路径与其离场 sink、决斗房离场 sink（不经投递登记表，不属 10 条路径）。
- 卡牌展示在非离场场景的取消（`GameCardCommandHandler` 三处）。
- D-04 其他冒名契约实例及 D-03～D-05 协议功能群共享层。
- 会话进入生命周期、同频道、角色活动状态、幽灵发现（根方案阶段 3～6）；架构文档与基线的完整同步（阶段 7）。
- 推送、PR、Codex 审核闭环与合并（由根控制器在全部子 Spec 封存后执行）；版本号。

## Root Intent Coverage

| Intent ID | Source anchor and material intent | Disposition | Contract location or distinct active owner / authority | Rationale and evidence |
|---|---|---|---|---|
| RI-1 | 根 RI-1（D10）与根 SC-3：副本离开经单一触发点，共享收尾以参与者登记，各路径现有收尾矩阵不变 | in_scope | Scope In 2～5；SC-2～SC-4 | 根控制器把方案阶段 2 指派给本子 Spec |
| RI-2 | 根 Scope In 第 2 项：`DungeonRunDeliveryRegistry` 从冒名领域契约移回协议内部（D-04 的这一个实例） | in_scope | Scope In 6；SC-5 | 根契约明确纳入，因触发点直接依赖它 |
| RI-3 | 根方案 0.3：先以表征测试固定 L1～L10 收尾矩阵 | in_scope | Scope In 1；SC-1 | 根控制器指派；spec-001 合同把 0.3 留给阶段 2 子 Spec |
| RI-4 | 根 SC-1 中副本部分：会话离开编排的副本参与者在改为调用触发点后，会话离开的效果、通知与「参与者不碰事务」仍成立 | in_scope | SC-4 | 根控制器要求本子 Spec 保持 SC-1 的副本部分 |
| RI-5 | 根 Constraints 与根 RI-2（D9／D10，D10 原文把「副本离开」列入生命周期登记）：参与者不能开启或参与事务、工作单元与发件箱；参与者可重复执行；逐参与者独立，失败记录不补偿 | in_scope | Constraints 1～3；SC-3 | 根契约约束与用户决定，适用于副本离开参与者 |
| RI-6 | 根 Constraints：A21 帧序、受众与必达性不变；结构迁移与行为变更分开；迁移完成后删除旧路径 | in_scope | Constraints 4～6；SC-1、SC-6 | 根契约约束 |
| RI-7 | 根 Scope Out 第 2 项：L6／L8／L9／L10 副本离场不补 Buff 清除，保持现状 | in_scope | Scope Out 第 1 项；SC-3（按原因适用范围保持现状矩阵） | 保持现状是本子 Spec 必须守住的边界 |
| RI-8 | 根 SC-12：把「L6／L8／L9／L10 是否补 Buff 清除」等注意事项事后告诉用户 | preserved_upstream | 父契约 `../../TaskContract.md` SC-12，由根控制器汇总 | 本子 Spec 在 spec-result 中列出供汇总的事项（SC-6） |
| RI-9 | 根 Scope Out 第 4 项：D-04 其他实例、D-03～D-05 协议功能群共享层不处理 | authorized_change | 根契约 Scope Out 第 4 项、根 RI-12 | 用户只批准针对问题 2 的方案；D6 推迟 |
| RI-10 | 根 RI-1：会话进入生命周期；根 RI-3～RI-5：活动状态、同频道、幽灵发现 | preserved_upstream | 父契约 SC-4、SC-5、SC-6、SC-7、SC-8，由根控制器后续子 Spec 承接 | 根方案阶段 3～6 |
| RI-11 | 根 RI-6：同步更新架构文档与设计 | preserved_upstream | 父契约 SC-10，根方案阶段 7 | 本子 Spec 只修正被自身删除的类型或规则语句（Scope In 7） |
| RI-12 | 根 RI-7：全部经 PR 合并 | preserved_upstream | 父契约 SC-11，由根控制器在封存后执行（`../../multi-spec-map.md` Overall Direction） | 子 Spec 不推送、不提 PR |

## Constraints

- 副本离开参与者不能注入、开启或参与事务、工作单元与发件箱；它们要发出的帧由编排方登记（D10，用户决定）。
- 参与者重复执行必须安全，并且在 run 快照为空（run 已删除）时也能完成自己的收尾。
- 失败语义（D10）：一个参与者失败不阻止其余参与者执行，失败被记录，不补偿、不重做；全部参与者执行完后，触发点把失败交还调用路径（抛出），调用路径沿用其现有失败处理（L10 即会话离开编排对该步骤的现有失败处理）。
- 每条路径的共享收尾矩阵（执行哪些收尾、对哪些成员——包括 L1、L4、L5 中按成员区分的对象集合、Buff 帧在该路径帧序中的位置与受众）、路径专属收尾与 A21 帧序保持不变；本阶段预期零行为变更。若统一触发时机使某条路径在失败边角上与现状不同（例如 L1 卡牌取消由单元前移到提交后），只在不改变成功路径可观察结果时允许，并须在结果中逐项列出与理由；凡改变成功路径可观察行为的情形，停止并回报根控制器。触发点可以携带完成矩阵所需的成员级事实，不以虚设的离开原因区分同一路径内的成员。
- 已提交的域离场不因收尾失败而回滚或重做。
- 表征测试先于迁移写入并在 Spec baseline 上通过；迁移过程中不修改表征测试的断言，只允许因类型删除或改名而做的机械引用调整（`using`、类型名）。
- 遵守现有分层与项目引用规则：Application 不依赖 Protocol（L10 位于 Application，调用触发点不得因此引入反向依赖）。
- 本阶段只在任务分支上提交：不切换分支、不推送、不建 PR、不 rebase／amend／reset；不改版本号；不修改根地图。

## Success Conditions

| ID | Observable condition | Required evidence |
|---|---|---|
| SC-1 | 表征测试覆盖 L1～L10 每条路径：登记表移除的对象成员、Buff 清除的对象成员与发帧条件（公会 Buff 副本、巨龙卡、两者皆无）及 Buff 帧在该路径帧序中的位置、卡牌取消的对象成员，以及相邻的路径专属结果；矩阵中「不执行」的格子同样被断言，并显式覆盖成员粒度的分支：L1 结束成员为空（卡牌已对全部回城成员取消）与发起者未结束、L4 登记移除与卡牌取消对全部冻结会话而 Buff 只对实际结束者、L5 只对属于旧 run 冻结集合的会话清 Buff。测试在迁移开始前的提交上通过，完成后断言未改且仍通过 | 新增或补齐的测试清单及其覆盖的矩阵格；迁移前提交与完成提交各一次运行结果；表征测试文件在迁移提交区间内的 `git diff` 只含机械引用调整 |
| SC-2 | L1～L10 都经同一个副本离开触发点交出 run ID、冻结会话标识与离开原因；在工作单元中完成域离场的路径于该单元提交后触发，L6 于直接中止成功后触发，L8 在 run 已删除或已不是安图恩、未执行离场单元时仍按现状触发；路径代码中不再直接调用登记表移除、离场用的 Buff 清除或离场用的卡牌取消 | `git grep` 列出触发点的全部调用方（恰为 10 条路径）与三种收尾的剩余调用点（只在参与者及非离场场景中）；测试证明单元回滚时不触发 |
| SC-3 | 三种共享收尾各是一个由所属切片登记的参与者，按离开原因声明适用范围，使 SC-1 的矩阵保持不变；参与者在 run 快照为空时完成收尾（如 L8 的 run 已删除）；一个参与者抛错时其余参与者仍执行、失败交还调用路径、已提交的域离场不变；结构测试拒绝副本离开参与者注入工作单元、事务作用域／访问器或发件箱，并以违规参与者反例证明会被拒绝；编排方与触发点不依赖任何具体收尾功能 | 结构测试及其反例；无快照用例；失败注入测试；以「新增一种副本 Buff 清除」或等价示例说明改动闭包只含一个参与者及其登记；编排方构造依赖中无具体功能服务 |
| SC-4 | 会话离开编排中的副本参与者在 run 结束提交后调用触发点（原因区分会话离开），不再依赖 `IDungeonRunParticipantDepartureSink`；断线、回选、选角顶替三条入口的会话离开效果、通知顺序与安图恩成员离场处理不变 | spec-001 的 `SessionDepartureCharacterizationTests` 测试体不变并通过；直接替身或断言被删接口的测试（如 `SessionDepartureParticipantTests`、`SessionGenerationOwnershipTests`、`SelectCharacterReturnTests` 中的 sink 替身）只把 sink 替身换成触发点替身，保持等价断言——相同的先后位置（run 结束之后、安图恩成员离场完成之前）、相同的 run 与角色、相同的不触发条件（如顶替后旧会话不触发），每处替换在 spec-result 中逐条列出；L10 的 SC-1 表征通过 |
| SC-5 | `IDungeonRunParticipantDepartureSink` 与 Abstractions 中的 `IDungeonRunProjectionDomainService` 已删除；`DungeonRunDeliveryRegistry` 不实现任何 Abstractions 契约，Protocol 内部消费方使用协议内部类型；登记表仍登记为写入口 | `git grep` 证明两个接口无引用；登记表类型声明；`GameplayWriteEntryTableTests` 中登记表的分类保持 |
| SC-6 | 本阶段无有意行为变更：除 SC-1 表征外，既有副本离场、卡牌、Buff、安图恩、守护祭坛、会话离开相关测试保持原断言通过；失败边角上的差异（若有）在 spec-result 中逐项列出及理由，交根控制器按根 SC-9 归类，并列出交给根 SC-12 的注意事项 | 测试运行结果；spec-result 的行为变更与注意事项小节 |
| SC-7 | 完成提交上：Release 构建 0 警告 0 错误；`Category=Unit`（含结构守护）全部通过；`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests` 的失败身份是 Spec baseline 上记录集合的子集；带 PVF 的测试（`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）不出现 baseline 同组以外的失败；`Tool/ProjectReferences/check.py` 通过 | Spec baseline 与完成提交上的构建、测试与检查输出及失败身份对照 |

## Authorization

| Capability | Evidence | Authorized scope |
|---|---|---|
| task | 根契约授权原文：「ok，没问题可以进行方案设计了。让astra审核一下……完成后直接起任务契约完成任务吧。记得在任务契约里加最后同步更新架构文档和设计。全部完成后自己走pr合并。后续行为除非发生重大偏差，我都全权授权你执行。事后告诉我需要注意的事项就行。」 | 根契约 Scope In 的全部实现、验证、文档更新、推送、创建 PR、Codex 审核闭环、合并与清理；本子合同的创建与执行在该范围内。重大偏差（目标或范围改变、持久化数据风险）需回到用户 |

## Assumptions

- macOS 上存在与环境或 PVF 版本相关的既有测试失败（spec-001 `verification/baseline.md` 所列）；以 Spec baseline 上同组失败身份作对照判定无回归。
- 安图恩、守护祭坛 run 上是否可能带巨龙卡、客户端是否会残留 Buff 属于待查事实；本子 Spec 不改变这些路径的 Buff 行为，只记录为注意事项。

## External References

- [refactoring-plan.md](../../refactoring-plan.md) — 总原则、阶段 0.3 与阶段 2（2.1～2.4）的目标结构与步骤
- [inventory-dungeon-admission-outbox.md](../../inventory-dungeon-admission-outbox.md) — §1.1～1.3 十条路径、收尾矩阵与不一致之处；§1.4 离场 sink
- [spec-001 spec-result.md](../spec-001-session-departure-lifecycle/spec-result.md) — 已建成的会话离开编排与参与者约定
- [TaskContract.md](../../TaskContract.md) — 父契约（revision 2）
