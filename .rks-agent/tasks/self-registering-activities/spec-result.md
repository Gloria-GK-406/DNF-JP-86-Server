---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# Spec Result: 托管活动自注册框架

## Delivered

- 14 个托管活动改为“活动自身声明 + 所属领域一处登记”，框架统一身份、通用配置变更、唯一有效期规则、生命周期对账与通知；启动时校验 ID、类型键与顺序值唯一。
- 活动配置存储为通用字段加活动自有参数与内部状态，结构版本 v63；`Tool/DbMigrate` v62→v63 只清空活动配置与已应用状态（并清理旧名领域事件）。
- 协议侧托管活动接入点覆盖登录入场、在线刷新、回城三个时机；共用帧由框架组帧，活动参与者在自己的切片按锚点与顺序值输出；刷新原因可由活动以 `EventSignal` 自行扩展；入场参与者受事务栅栏约束。
- 玩法侧按声明类型询问开放；GM 后端以不透明 `parameters` 承载专属参数，前端按类型键登记页面并与签入的类型清单互相对照。
- 架构守护、回归录制（含 `UPDATE_MANAGED_EVENT_BASELINE` 重录机制）、新增活动示例测试与托管活动开发指南 `Document/ManagedEvents.md`。

## Verification

- `verification/completion-evidence.md`（decision: pass）。

## Repository Result

- Changed paths: `Server/src`、`Server/tests`、`Tool/DbMigrate`、`Tool/DbMigrate.Tests`、`Web/gm-admin`、`Document`、`protocol`、`AGENTS.md`、`.rks-agent/tasks/self-registering-activities/`。
- Spec baseline: `f451ab65d9ed131c68ac5534884572aaea3a4d68`
- Rollback: not applicable
- Parent rollback required: no

## Artifacts

- `reviews/change-review.md`（整体复审，第 2 轮 approved）
- `Document/tasks/self-registering-activities/user-test.md`（测试流程与结果）
- `Document/tasks/self-registering-activities/gm-rejection-differences.md`（GM 拒绝行为差异清单）
