---
kind: rks-plan
spec:
  path: ./spec.md
mode: task-units
state: ready
---

# Implementation Plan: 角色活动只读查询与集中准入表

## Planning Choice

配置了 `attention_review: on-drift`，且后续单元的细节依赖前面单元的产出：表征测试要先摸清各判定方的测试夹具，活动查询的窄查询形状要等依赖环实测后才能定，判定方迁移要用到前两者。四十余个判定点跨十余个领域与两层，按单元交接、逐个提交，能在多次上下文压缩后仍守住「零行为变更、保留不对称」的总目标。

## Approach and Shared Decisions

- **现状依据**：[admission-recheck.md](admission-recheck.md)（Spec baseline 上的重核）。各单元以其 §2 的 P／Q 条件为准；实施中发现的新差异写进本单元 Result，并在 spec-result 汇总。
- **命名与位置**：
  - Abstractions `Activities/`：活动种类（`[Flags]` 枚举，每个种类一位）、动作枚举、`ICharacterActivityQuery`（`Of(SelectedSessionIdentity)` 返回种类集合）、按动作查冲突的入口（返回排在最前的冲突种类或空）。
  - Application `Activities/`：每种活动一个只读读取器（依赖它的 owner 查询方法，是该种类读法的唯一位置）、组合读取器的完整查询、准入表（静态只读数据，行带来源 P／Q 注释）、`ActivitiesRegistration.AddActivities()`。
- **会话限定**：查询先判当前会话（`ISelectedSessionDomainService.Find(s.AccountId) == s`），否则返回空集；判定后各读取器按自己的 owner 键读取（按角色的 owner 用 `s.CharacterId`）。
- **事务语义**：读取器在调用方所在的执行上下文中同步调用原 owner 查询，因此事务暂存的可见性与原判定方一致。魔塔座位只用 `IsInTower(CharacterId)`，不调用有登记副作用的 `Find(session)`。
- **依赖环**：判定方本身是占用 owner 或被 owner 依赖时（已知候选：P1 副本准入被魔塔依赖；P2～P4 两塔；P6 摆摊；P10 街决斗邀请），改用只组合所需读取器的窄查询（Abstractions 中具名接口，Application 中组合同一批读取器）。哪些判定方需要窄查询、需要几个窄接口，由 TASK-03 依实测依赖图确定并写进其 Result。
- **准入表形状**：每行 = 动作 → 按先后排列的冲突种类。判定方在原检查位置调用，拿到冲突种类后映射为原拒绝码；原逻辑在两个占用检查之间夹着非活动前提且两侧拒绝码不同时，拆成两行，各在原位置调用。
- **协议层判定下沉**：Q1、Q3～Q8 组队相关判定集中到 Application 队伍侧的一个准入服务（不放进 `PartyService` 本体，避免队伍服务依赖 run 的环）；Q11～Q15 若有同一时点已被调用的领域服务则移入，否则 Protocol 改调 Activities 的按动作查冲突入口。Protocol 只做拒绝码映射。
- **测试位置**：表征测试按被测入口放在 Application.Tests 与 Protocol.Tests 现有功能目录旁或 `Activities/` 下，文件名含 `AdmissionCharacterization`，测试名或注释标明 P／Q 编号与不对称编号；只断言「拒／不拒 + 回码」，不断言帧细节（控制器意见 5）。

## Work and Dependencies

| 包 | 结果 | 覆盖 | 依赖 | 为什么单独成包 |
|---|---|---|---|---|
| T-001 | Application 判定点表征测试：P1～P17、P19～P28（含 P22 七处、P27 十处中各至少有代表，不同条件的入场引擎各至少一例），以及经 Application 入口可达的不对称锁定 | RQ-001 | — | 需摸清各领域测试夹具；必须先于迁移提交 |
| T-002 | Protocol 判定点表征测试：Q1、Q3～Q8、Q11～Q15，以及组队与决斗席、攻坚招募相关不对称锁定 | RQ-001 | — | 夹具在 Protocol.Tests；与 T-001 可分别提交 |
| T-003 | `Activities` 领域：种类、读取器、完整查询、准入表（全部行，按 recheck 填写）、查冲突入口、窄查询（按实测依赖环）、登记与单元测试 | RQ-002、RQ-003、RQ-008 | T-001、T-002（只为保证表征测试先提交） | 迁移的落点；表与查询的单元测试独立可验 |
| T-004 | 副本族判定方迁移：P1～P5、P19、P20、P22～P28 改经查询与表；保留项按类别注明 | RQ-004、RQ-006、RQ-007 | T-003 | 同一组「在副本中」拼法，同一组表征测试把关 |
| T-005 | 城镇与社交族判定方迁移：P6～P17、P21 | RQ-004、RQ-007 | T-003 | owner 自身互斥多，(c) 类判断集中 |
| T-006 | 协议层判定下沉：Q1、Q3～Q8、Q11～Q15 移入 Application，删除 `PartyRunAdmission`，Protocol 只映射回包 | RQ-005、RQ-006 | T-003（T-004 的占位行） | 跨层移动，牵动组队写单元时序 |
| T-007 | 收尾：删除残留自拼查询、新增 Protocol 结构守护、收紧 `DungeonOwnerRoutingSourceTests`、最小文档修正 | RQ-007、RQ-009 | T-004～T-006 | 守护只能在全部下沉后启用 |

迁移包（T-004～T-006）每个提交前：对应表征测试与既有准入测试全部通过，`Category=Unit` 通过。

## Verification

- 每个单元按其 Task 合同的检查通过后提交。
- 完整结果评审（reviewing-work，新起独立评审者）核对：表与 recheck 的逐行对应、保留类别是否属实、不对称是否都被锁定、表征测试在两提交间的改动是否只限许可类别、守护是否有效。
- 新鲜验证按 spec AC-010 与 [verification/baseline.md](verification/baseline.md) 的判定口径执行，写 `verification/completion-evidence.md`。

## Next Planning Boundary

下一个单元是 TASK-01（T-001）。TASK-02 可在 TASK-01 之后接着规划。T-003 的窄查询形状、T-004～T-006 的保留项清单都依赖前序单元的实测结果，到时再细化。
