---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# Spec Result: 商城四类被拒商品可购买

## Delivered

- 礼包中已开售的契约组件（霸王、达人、成长、晶）转为购买者账号契约续期，时长为 期限 × 累计数量；赠送被拒。
- 单个正整数 `[usable period]` 的物品（直售或礼包组件，含时装）可以购买，到期时刻为购买时刻 + N 天。
- 物品的 `[daily purchase limit]` 不再阻止商城购买，2011 国庆礼包里的复活币照常交付；NPC 商店限购不变。
- 技能类型扩展券（100494 / 821）扣款并在同一事务内解锁第二套技能页，提交后刷新 `USERINFO`；已解锁、同车两张、赠送均被拒。
- 全目录被拒商品从 513 个降到 53 个，新增被拒 0 个。
- 证据与方案文档、编号用户测试步骤、0x0040 协议记录与实体购买文档已更新。

## Verification

- [verification/completion-evidence.md](verification/completion-evidence.md)（decision: pass），独立审查 [reviews/change-review.md](reviews/change-review.md)（approved）。

## Repository Result

- Changed paths: `Server/src`（Data、Abstractions、Infrastructure、Application、Protocol 共 8 个文件，其中新增 `SkillBuildExpansionRule.cs`），`Server/tests`（新增 `CeraShopRejectedCategoryTests.cs`，修改 `PvfCeraShopDefinitionSourceTests.cs`），`Document/`（新增任务证据与用户测试文档，修改实体购买文档），`protocol/game/client-to-server/0x0040.md`，以及本任务目录。
- Spec baseline: `64860bb2c735ea2c3921997981442411d9a0987e`
- Rollback: not applicable
- Parent rollback required: no

## Successor Guidance

- 实机验收尚未进行。按 TaskContract，部署测试服、推送、创建 PR、变基到主干都需要用户另行授权；另一处 `refactor/managed-events` 大范围重构进行中，合入前需重新同步主干并复核冲突。
- 用户测试前需在部署 PVF 上确认 `Document/tasks/cera-shop-rejected-purchases/user-test.md` 中的商品号。
