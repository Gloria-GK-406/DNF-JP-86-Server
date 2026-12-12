# 商城四类被拒商品：证据与实现方案

本文记录第一轮基线。后续 dev 复核和 v104 迁移见[收尾记录](closing.md)。

适用于修改商城购买（CMD 0x0040）中礼包契约组件、物品有效期、礼包内每日限购物品与技能类型扩展券的处理。
协议事实以 [0x0040 记录](../../../protocol/game/client-to-server/0x0040.md#2026-12-11-礼包契约组件有效期物品与技能类型扩展券) 为准，本文只记录本功能的证据来源与方案。

## 范围

以本地 PVF（`~/Downloads/Script.pvf`，DF748896 基线）对全部 37,204 个商城商品做报价审计，主干 `64860bb2c` 拒绝 513 个。本功能处理其中四类，共 460 个：

| 类别 | 商品数 | 拒因 |
|---|---:|---|
| 含契约组件的礼包（霸王 22、达人 27、成长 84、晶 97） | 395 | 礼包展开时服务类组件一律拒绝 |
| 带 `[usable period]` 的物品（直售或礼包组件） | 32 | 内容源把正整数有效期记为未支持实例声明 |
| 含复活币 42 的 2011 国庆礼包 | 32 | 物品 `[daily purchase limit]` 被当作购买限制 |
| 技能类型扩展券（商品 100494 / 物品 821） | 1 | 目录 `[not stackable buy]` 被当作未实现限制 |

395 + 32 + 32 + 1 = 460，513 − 460 = 53，剩余 53 个不在本功能范围内。全目录前后对比见 [catalog-diff](../../../.rks-agent/tasks/cera-shop-rejected-purchases/verification/catalog-diff.md)。

## 证据

### 客户端探查

本功能没有新的 A21 抓包或静态分析。可复用的既有证据：

- 技能页：`USERINFO` 子类型 0 尾部 `+61` 和子类型 1 的技能树字段，`0xFF` 表示第二页锁定，0/1 表示已解锁并正在使用该页。证据等级为 Upstream + WireCaptured（锁定值），解锁后的显示与切页已在 #358 实机通过，见 [NOTI 0x0002 技能页状态](../../../protocol/game/server-to-client/NOTI-0x0002.md#技能页状态)。
- 契约通知：礼包里的契约生效后，沿用单独购买契约时已实现的 NOTI 0x0042 和 CMD 0x036F 快照。
- 请求布局：与普通购买相同，无新增字段。

**Unknown：** A21 客户端在礼包含契约时的提示文案、技能券购买后是否还会发其他请求，都要在用户测试中观察。

### PVF 内容（ContentStatic）

- `etc/premiumlist_new.etc`：契约物品的类型和期限。33 霸王 7 天、31 霸王 3 天、44 达人 3 天、45 达人 7 天、2660410 成长 7 天、2660411 成长 15 天、10000390 晶 15 天。
- 礼包 `[package data]` 直接列出契约物品。例如 102（2008 金秋礼包 2）含 `33 1`、`45 1`；2683947（2014 国庆梦想礼包 4）含 `44 1`、`31 1`。抽查到的契约组件都没有礼包侧期限。
- `stackable/cash/coin_general.stk`（复活币 42）带 `[daily purchase limit]`，是 NPC 商店的每日计数字段。2011 国庆祥云／天骄礼包含 `42 10`。
- `[usable period]` 为单个正整数天数。例如 7829 远古精灵的超级秘药为 3，10008017 赛丽亚的感谢礼物为 30，109 遗忘河水滴为 7，时装 2685259 为 30。
- `etc/cerashop.etc` 的 `[not stackable buy]` 只列了商品 100494。该商品属于 `[premium]` 分类，物品 821 的路径是 `stackable/cash/skilltree_plusitem.stk`，物品名为技能类型扩展券。

### 70 服务端参考（70Reference）

来源：[70 df_game_r 礼包参照](../package-opening-328/refs/70-server.md) 第 7 节，反汇编确认。

- 商城发放礼包组件走 `_processItem → ProcessSpecialItem`：先查 premium 表，命中的契约直接生效，不进背包；礼包嵌套时递归展开。
- `IsSpecialItem` 的硬编码表把 821 映射到 skill tree 处理器（编号 10）。映射本身经反汇编确认，处理器的业务含义是根据命名推测的。
- stackable 的 `make_item` 从 `[usable period]` 设置到期时间，以获得时刻为起点。

70 与 A21 不是同一版本，以上只能作为机制参照。

### 上游参考（ServerS4A21 `5ea893b`）

- 礼包里的契约组件：`InventoryRewardGrantService.TryPlanPremium` 先判断 `PremiumService.IsContractItem`，把组件规划为 Premium 而不入包，按 期限 × 数量 续期，起点为 max(当前, 原到期)。上游在提交后的另一个事务里生效；本仓改为与扣款同一事务。
- 技能券：`InventoryCeraShopRuntimeService.TryBuySkillTreeExpansion` 只允许数量 1、普通支付、不用券。扣款和 `SkillTreeExpansionService.TryUnlock` 在同一事务中完成，已解锁时拒绝；之后刷新 `USERINFO` 子类型 0，偏移 61。
- `[daily purchase limit]` 只在 `ItemPurchaseLimitService`（NPC 商店）中使用，商城不检查。
- `[usable period]`：从获得时刻起加 N 天。

### 本仓现状（CurrentImplementation，基线 `64860bb2c`）

- 契约：`IPremiumServiceDomainService.ExtendAsync` 已在承接单独购买契约（直售 `[premium]` 商品），续期起点为 max(当前, 原到期)；回执的 `GrantedPremiums` 驱动 NOTI 0x0042。
- 有效期：`PvfItemLifetimeReader` 已经把 `[usable period]` 读入放置定义的 `Lifetime`，`CeraShopRuleService.ExpandAsync` 已用 `IItemExpirationRuleService.Prepare` 换算到期时刻，并与礼包或商品期限取较早者。被拒只因为内容源额外记了一条诊断。
- 技能页：`ICharacterSkillStateDomainService.UnlockAsync` 已实现解锁与初始化（需在事务内）。`CharacterSkillBuilds.SkillTreeIndex` 已投影到 `USERINFO`。此前没有任何业务入口调用解锁。
- 购买后刷新：名称装饰卡已使用 `CharacterUserStateRefresh`，投给可见会话；子类型 1 只发给本人。

## 实现方案

### 职责归属与复用

| 层 | 改动 | 复用 |
|---|---|---|
| 内容源 `PvfCeraShopDefinitionSource` | 物品定义新增 `Premium`，来自已加载的 premiumlist。单个正整数的 `[usable period]` 不再记诊断。物品购买字段扫描跳过 `[daily purchase limit]`。`[not stackable buy]` 改为商品上的 `NotStackableBuy` 标记，不再作为诊断 | 现有 `premiumTerms`、诊断机制 |
| 规则 `CeraShopRuleService` | 礼包展开时，满足下列全部条件的服务类组件转成订阅：位于礼包内、有 `Premium` 声明、`SellsPremium`、期限大于 0、礼包和商品都未另行声明期限。订阅时长为 期限 × 累计数量。识别技能券后在报价里加入 `SkillBuilds`。赠送时只要报价含订阅或技能页就拒绝 | 现有 `Subscriptions`、`SellsPremium`、溢出拒绝 |
| 身份规则 `SkillBuildExpansionRule` | 按商品身份识别技能券：`[premium]`、物品 821、服务类、数量 1、期限 0、`NotStackableBuy` | 同 `CharacterRenameRuleService.MallProduct` 的身份常量做法 |
| 领域 `CeraShopDomainService` | 报价通过后检查目标页，已解锁则拒绝。扣款后在同一事务内调用 `UnlockAsync`。回执新增 `SkillBuildChanged` | 现有续期循环、回执 |
| 协议 `GameCeraShopPurchaseCommand` | `NameTagChanged` 或 `SkillBuildChanged` 时投影 `CharacterUserStateRefresh` | 名称装饰卡的刷新路径 |

### 状态所有权

账号契约归 `IPremiumServiceDomainService`，技能页归 `ICharacterSkillStateDomainService`，物品期限归放置定义和 `IItemExpirationRuleService`。商城只负责编排，没有新增表或迁移。技能页未解锁就是现有默认状态。

### 事务与通知边界

- 报价、选项校验、已解锁检查都在扣款前完成。扣款、契约续期、技能页解锁和物品写入都在同一个玩法事务里，任一步失败整体回滚。
- 通知在提交后由发送端交付：CMD 0x0040 成功、余额、NOTI 0x0042（每个生效的契约一条）、CMD 0x036F 快照，技能券另有 `USERINFO` 子类型 0（可见会话）和子类型 1（本人）。

### 刻意保留的拒绝

- 契约组件带礼包侧期限（`[package data include usable period]` 非 0），或商品本身有期限：期限语义未知。
- 礼包里的服务类组件不是已开售的契约类型，或没有 premiumlist 声明。
- 带 `[not stackable buy]` 但不是技能券的商品。
- 非“单个正整数”形式的 `[usable period]`、`[expiration date]`、`[trade limit]`，以及名称含 buy／purchase 的其他物品字段。
- 赠送含契约组件的礼包或技能券。

### 数据兼容

不改表结构，不改请求或响应布局。旧角色没有技能页配置记录时按第二页锁定投影；首次解锁时由 `UnlockAsync` 物化配置记录，与既有切页逻辑一致。

### 验证方法

- 自动测试 `Server/tests/Dfo.Server.Application.Tests/Inventory/CeraShopRejectedCategoryTests.cs`，使用真实 PVF 和隔离 SQLite，覆盖：
  - 六个契约礼包的续期、再次购买、通知、赠送拒绝、余额不足、存储失败回滚；
  - 四个有效期商品的到期时刻，以及余额不足和背包已满；
  - 复活币礼包的交付；
  - 技能券的解锁与 `USERINFO`、重复购买、同车两张、赠送、余额不足；
  - 合成内容下的契约边界和 `[not stackable buy]` 拒绝。
- 内容源测试 `PvfCeraShopDefinitionSourceTests` 覆盖新的声明和诊断边界。
- 全目录报价对比见上文 catalog-diff。
- 用户测试步骤见 [user-test.md](user-test.md)。

## 未验证边界

- 以上全部为 CurrentImplementation，没有 A21 实机结果。
- 契约礼包的客户端提示、技能券购买后客户端能否立即切到第二页，都待用户测试。
- 本地 PVF 是 DF748896 基线，不是部署用的 A21 档案。商品号与组件以部署档案为准，用户测试前需在部署 PVF 上确认商品存在。
