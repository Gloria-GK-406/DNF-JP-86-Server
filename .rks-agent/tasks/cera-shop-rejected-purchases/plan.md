---
kind: rks-plan
spec:
  path: ./spec.md
mode: direct
state: ready
---

# Implementation Plan: 商城四类被拒商品可购买

## Planning Choice

四类改动都落在同一条商城购买链路上：内容源 → 报价规则 → 购买事务 → 购买后投影。它们共享报价模型和测试夹具，可以一起维护，也没有需要分开交接或必须等前一步结果才能细化的单元。因此由本 Plan 直接承载全部细节，不拆 Task Unit。

## Approach and Shared Decisions

- **DP-001 内容层只陈述 PVF 事实，是否可卖由规则层判断**（RQ-001, RQ-003, RQ-005, RQ-006）
  - `CeraShopItemDefinition` 新增 `Premium` 声明：只在 `premiumlist_new.etc` 有该物品的 `[item]` 时填写，复用已加载的 `premiumTerms`。
  - `ParseInstanceDeclarations` 不再把“单个正整数形式的 `[usable period]`”记为诊断；`[expiration date]`、`[trade limit]`、其他形式的 `[usable period]` 不变。
  - 物品级购买字段诊断跳过 `[daily purchase limit]`；其他名称含 buy／purchase 的字段照旧。
  - `[not stackable buy]` 不再作为诊断，改为商品上的 `NotStackableBuy` 标记，交给规则层处理。
- **DP-002 契约组件在礼包展开时转为订阅**（RQ-001..RQ-004）
  - `CeraShopRuleService.ExpandAsync` 增加一个分支：服务类物品若不能作为物品发放，同时位于礼包内（祖先非空），带 `Premium` 声明，类型 `SellsPremium`，期限大于 0，且累计期限为 0（礼包没有另行声明期限），就加入 `CeraShopSubscriptionGrant(type, duration × count)`，其中 count 是累计数量，乘法溢出走现有的 Overflow 拒绝。不满足以上条件的服务类组件照旧拒绝。
  - 订阅沿用现有的 `quote.Subscriptions`。领域服务现有的续期循环、`GrantedPremiums`/`PremiumEntitlements` 回执和完成投影都不用改。
  - 赠送检查：报价末尾在 `gift && (subscriptions 非空 || 技能页解锁非空)` 时拒绝。
- **DP-003 技能类型扩展券由规则层识别、领域层解锁**（RQ-007..RQ-009）
  - 识别：
    - 在 `Application/Characters` 下新建 `SkillBuildExpansionRule`，负责商城商品身份的识别。原因是 PVF 里没有表示“技能页扩展”的语义标签，这和改名卡的 `CharacterRenameRuleService.MallProduct` 是同一种做法。
    - 物品 821 的依据：70 服务端硬编码表把 821 映射到技能树处理器。
    - 判定条件：`IsService`、分类 `[premium]`、物品 821、数量 1、期限 0、`NotStackableBuy`。
  - 报价：
    - 命中时向 `CeraShopQuote.SkillBuilds` 添加 `SkillBuildId(1)`；这是新字段，在 Abstractions 层定义。
    - 同一购物车出现第二张：拒绝，`PurchaseRestricted`。
    - 带 `NotStackableBuy` 却没被识别的商品：拒绝，`UnsupportedProduct`。不能让 `[not stackable buy]` 被静默放过。
  - 购买事务（领域服务）：
    - 计划阶段：用 `ICharacterSkillStateDomainService.BuildsAsync` 读取技能页；目标页已解锁时拒绝，`PurchaseRestricted`。
    - 扣款后：调用 `UnlockAsync(character, build)`，与扣款处在同一事务。
  - 回执与投影：回执新增 `SkillBuildChanged`。`GameCeraShopPurchaseCommand` 在 `NameTagChanged || SkillBuildChanged` 时投影 `CharacterUserStateRefresh`，复用现有的“可见会话”受众和 `USERINFO` 子类型 0/1 组合。
- **DP-004 状态所有权不变**
  - 账号契约归 `IPremiumServiceDomainService`；技能页归 `ICharacterSkillStateDomainService`；物品期限归 `IItemExpirationRuleService` 与放置定义。商城只负责编排，不新增表，也不做数据迁移：技能页存储已经存在，未解锁就是默认状态。
- **DP-005 证据缺口按 Constraints 处理**：如果上游取证结果与假设冲突，先停下受影响的那一类再问用户；不冲突的类别继续。

## Work and Dependencies

| ID | 工作 | 位置 | 覆盖 | 依赖 |
|---|---|---|---|---|
| T-001 | 先写会失败的测试：新建 `CeraShopRejectedCategoryTests`（真实 PVF，`CeraShopFixture(useArchive: true)`）。覆盖：契约礼包每种类型一个，霸王 3584、达人 4675/3961、成长 4551/4571、晶 4491，含二次购买续期；有效期物品 102935、103279、5160、4091；复活币礼包 3897；技能券 100494 的首次购买、已解锁再买、两张、赠送；契约礼包赠送；余额不足与背包不足。另加规则层单测：契约组件带礼包期限、未开售类型服务组件。先确认这些测试在当前代码上失败 | `Server/tests/Dfo.Server.Application.Tests/Inventory/` | AC-001..AC-009 | — |
| T-002 | 内容层改动：`Premium`、`[usable period]`、`[daily purchase limit]`、`NotStackableBuy`；同步调整 `PvfCeraShopDefinitionSourceTests` 中断言旧诊断的用例 | `Dfo.Server.Data/Content/CeraShopDefinitions.cs`、`Dfo.Server.Infrastructure/Content/PvfCeraShopDefinitionSource.cs` | RQ-003, RQ-005, RQ-006 | T-001 |
| T-003 | 规则层：契约组件转订阅、赠送拒绝、`NotStackableBuy` 处理与技能券识别、`CeraShopQuote.SkillBuilds` | `CeraShopRuleService.cs`、`ICeraShopRuleService.cs`、新 `SkillBuildExpansionRule.cs` | RQ-001..RQ-004, RQ-007, RQ-008 | T-002 |
| T-004 | 领域层与协议层：已解锁检查、事务内解锁、回执 `SkillBuildChanged`、购买后刷新投影 | `CeraShopDomainService.cs`、`CeraShopModels.cs`、`GameCeraShopPurchaseCommand.cs` | RQ-007..RQ-010 | T-003 |
| T-005 | 跑通 T-001 与相关既有测试：商城、包装开启、NPC 商店、技能页、内容源；修复回归 | 测试项目 | AC-001..AC-009, AC-012 | T-004 |
| T-006 | 全目录对比：在任务工作区临时加入审计测试（与基线审计同一 harness 和条件），输出逐商品结果，与基线 `cera-audit.tsv` 对比后写入 `verification/catalog-diff.md`，然后移除临时测试。harness 源码作为支撑文件保存在 `verification/` | 任务目录 | AC-010 | T-005 |
| T-007 | 文档：`Document/tasks/cera-shop-rejected-purchases/` 下写证据与方案（evidence.md）和编号用户测试步骤（user-test.md）。更新 `protocol/game/client-to-server/0x0040.md` 的当前实现段，以及 `Document/CeraShop-PhysicalPurchase-20260909.md` 中关于契约和混合权益礼包的拒绝描述。按需更新 `protocol/catalog.md` 并跑文档同步检查 | `Document/`、`protocol/` | RQ-012, AC-011 | T-004（证据部分可与 T-001 并行） |
| T-008 | Release 全量构建，跑受影响的测试项目（Application、Protocol、Infrastructure），记录跳过项 | `Server/86JP.Server.slnx` | AC-012 | T-005..T-007 |

T-002 到 T-004 编译上互相依赖，作为一个实现提交完成；T-006、T-007 在实现提交之后执行。

## Verification

- 行为：T-001 的测试，均为红后转绿，加上 T-005 的回归测试。
- 全目录：T-006 的对比。剩余拒绝数与 53 不一致时，逐个列明原因，按 RQ-011 判定，不扩大实现范围。
- 文档与构建：T-007 的文档同步检查和 T-008 的全量构建与测试。
- 完成后交独立的完整结果审查，再做一次全新验证（SC-1..SC-6）。
