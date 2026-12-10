```yaml
kind: rks-review
verdict: approved
```

# 完整结果审查：商城四类被拒商品可购买

## 审查目标与范围

- 目标：`git diff 64860bb2c 575f3981e`（Spec 基线 → 实现提交；`d6402acbf` 只含任务文档），以及尚未提交的 `verification/catalog-diff.md`、`verification/support/`。
- 依据：TaskContract rev 3、spec.md（RQ-001..RQ-012、AC-001..AC-012）、plan.md；`AGENTS.md`、`Document/Architecture.md`、`Document/ArchitectureReview.md`、`Document/DocumentationGuidelines.md`、`protocol/README.md`；`Document/tasks/package-opening-328/refs/70-server.md` 第 0.3、7、9 节；ServerS4A21 `5ea893b`。
- 审查方法：reviewing-work 的 Code 与 Deliverable 两套标准，证据保留按 evidence-retention。

## 决定性证据

- **实现与需求对应**
  - RQ-001..RQ-004：`CeraShopRuleService.ExpandAsync` 和 `PackageContract`。同时满足以下条件的服务类组件转为 `CeraShopSubscriptionGrant(type, 期限 × 累计数量)`：位于礼包内、有 `Premium` 声明、`SellsPremium`、期限大于 0、传入期限为 0（礼包期限和商品期限都为 0）。乘法用 `checked`，溢出时按现有逻辑拒绝。续期复用 `ExtendAsync`，起点为 max(当前, 原到期)，与扣款在同一事务。通知复用 `GrantedPremiums` → NOTI 0x0042，以及 `PremiumEntitlements` → 0x036F。赠送时，报价末尾对订阅和技能页统一拒绝。
  - RQ-005：内容源只放行“单个正整数”形式的 `[usable period]`，到期时刻沿用基线已有的 `placement.Lifetime` + `IItemExpirationRuleService.Prepare`，并取较早者。限时宠物仍被 `expiration != 0` 拒绝。赠送邮件经 `CreateGrantSnapshot` 保留到期字段，不会把限时物品变成永久。
  - RQ-006：只对 `[daily purchase limit]` 免除购买字段诊断，其他 buy／purchase 字段照旧拒绝。NPC 商店的计数由其自身内容源承接，未改动。
  - RQ-007..RQ-009：`SkillBuildExpansionRule.Sells` 按身份识别技能券；同一购物车出现第二张时报价拒绝。领域服务在事务内先用 `BuildsAsync` 判断目标页已解锁则拒绝，扣款后调用 `UnlockAsync`（`AddAsync` + `ReconcileAsync`）。回执的 `SkillBuildChanged` 触发既有的 `CharacterUserStateRefresh`：子类型 0 发给可见会话，子类型 1 只发给本人，见 `CharacterUserStateProjection.Compose`。
  - RQ-010：所有写入都在 `PurchaseAsync` 的必需事务内。测试用触发器强制第二个契约写入失败，验证整体回滚。
- **回归面**
  - `[not stackable buy]` 从商品诊断改为 `NotStackableBuy` 标记，规则层对技能券以外的商品仍然拒绝，并有合成内容测试。
  - 去掉 `isGuildRedPacket` 参数是放宽，不会让原本可买的商品变为拒绝。
  - 开箱内容源 `PvfPackageOpeningDefinitionSource.GetRewardAsync` 本来就容忍 `PurchaseRestriction` 和 `[usable period]` 诊断，并自行解析期限，所以本次诊断变化不改变开箱行为。
  - 复活币 42 在商城与 NPC 商店都通过 `PlacementForAsync` 落位，表示一致。
- **独立运行**：从 `git archive 575f3981e` 导出的副本，使用 `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`、Release 配置。
  - Application 测试，过滤 CeraShop、NpcShop、SkillBuild、PackageOpening、GuildRedPacket：239 项通过，0 失败，0 跳过。新测试真实执行，没有被跳过。
  - Infrastructure 测试，过滤 CeraShop、NpcShop、ItemLifetime：60 项通过，2 项失败。两项失败（`PvfItemLifetimeTests` 490002925、NPC 商店抽样）都在基线失败集合内。
  - Protocol 测试，过滤 CeraShop：8 项通过。
  - 任务工作区全量输出中，Application 33 项失败和 Infrastructure 17 项失败，与基线失败集合逐项相同。
- **全目录对比**：用 `verification/support/catalog_diff.py` 对基线表和任务表重新运行，结果与 `catalog-diff.md` 一致：被拒从 513 个降到 53 个，新增可购买 460 个（395 + 32 + 32 + 1），新增被拒 0 个，拒因文本变化 0 个。
- **架构**
  - 内容源只陈述事实：物品的 `Premium`、商品的 `NotStackableBuy`。
  - 判断都在规则服务：是否开售、礼包期限、技能券身份。
  - 领域服务负责编排，复用了契约、技能页、限购各自 owner 的能力。
  - 协议层复用既有的刷新投影。
  - 没有新增状态真源，没有新增表，也没有改动共享机制。按 ArchitectureReview 判为“通过：附建议”。
- **文档**
  - `evidence.md` 记录的事实与 70 参照、上游 `5ea893b` 的实际实现（`TryPlanPremium`、`TryBuySkillTreeExpansion`/`TryUnlock` 已解锁即拒、`ItemPurchaseLimitService` 只用于 NPC 商店）及本仓代码相符，证据种类与未验证边界都标了出来。
  - `0x0040.md` 新增节的格式与既有节一致，证据等级为 CurrentImplementation／待实机，内容与实现一致。
  - `CeraShop-PhysicalPurchase-20260909.md` 删除了已过时的拒绝描述（赠送、契约、改名、扩容、限购），与现状相符。
  - `user-test.md` 中的商品价格与审计表一致（3584 = 28,800；4551 = 36,900；4491 = 28,800；102935 = 1,000；4091 = 5,880；3897 = 19,800；100494 = 5,800）。

## 非阻塞建议与残余风险

1. **验证产物尚未提交**：`verification/` 还没有提交，而已提交的 `evidence.md` 链接了 `catalog-diff.md`。收尾提交时需要一并纳入，否则这个链接会失效。另外，`support/ZzCeraShopCatalogAudit.cs.txt` 文件头写着“not to be committed”，与它作为支撑文件保留的身份矛盾，建议改成说明它用途的注释。
2. **类别名称没有对上**：`catalog-diff.md` 把 10 个剩余商品称为“海之勇者礼包（物品 29，type 16）”，TaskContract／Spec 的不包含清单里叫“挑战者礼品礼包”。数量能对上（53 − 43 = 10，其余类别逐项相符），但文中没有写明两者是同一类，建议补一句对应关系，方便核对。
3. **命名**：按 `Architecture.md` 的后缀约定，`*Rule` 指由规则服务返回的规则实例，静态纯规则应使用 `*Rules`，或像 `CharacterRenameRuleService.MallProduct` 那样把常量放在规则服务里。职责与依赖方向都正确，只是名称可能误导。
4. **测试覆盖**：AC-007 的“按职业初始化”和 RQ-009 的“子类型 1 含两页技能”没有直接断言，测试只检查解锁标志和消息是否存在，实际依赖既有的 `UnlockAsync`/`ReconcileAsync` 和 #358 的实机结论。另外没有测契约礼包在背包不足时的情况；规划在任何写入前完成，从结构上看风险很低。
5. **开箱与商城口径不同**：背包开箱路径（`OpeningEffectPlanRuleService`）对礼包契约组件接受所有 premiumlist 类型，并忽略礼包期限；商城按 RQ-003 只接受已开售类型，礼包另有期限时拒绝。这是 Spec 有意的选择，不是本次引入的缺陷，但同一 PVF 事实现在有两种口径，今后可以考虑统一。
6. **AC-012 的“全部通过”**：Application 和 Infrastructure 的失败已与基线逐项对照。Protocol 有 9 项、Host 有 5 项失败，没有提供基线集合；这些失败都在选角、城镇投影、离开地下城、内容预热、GM 等不相关区域，这次实现对 Protocol 只改了 `GameCeraShopPurchaseCommand` 中的一行。完成验证时应补上基线对照，或明确说明这些是既有失败。
7. **全部为 CurrentImplementation，没有 A21 实机结果**。本地 PVF 是 DF748896，部署档案的商品号和组件需要在用户测试前确认，`user-test.md` 已经写明。
