# 物品交付模式

新建普通物品的交付通过 `IItemDeliveryDomainService` 的两个入口。源业务决定奖励资格、数量和去重，交付加入当前业务事务。物品分栏、容量和兼容堆叠沿用一套到达规则，发放、拾取和邮件领取共用槽位规划。地面物与现有邮件附件由原业务持有，满包时保留原有去向。

| 入口 | 容量不足时 | 适用入口 |
|---|---|---|
| `GrantToInventoryAsync`，`mailOverflow: true` | 能入库的先入库，仅余量邮寄 | 翻牌、各塔结算、任务/教程奖励、每日补充、强化破坏返还/分解产物 |
| `GrantToInventoryAsync`，`mailOverflow: false` | 尽可能入包，未发放余量计入逐项收据 | 允许丢弃溢出的系统发放 |
| `GrantToInventoryAsync`，`mailOverflow: false`，`RequireFullInventory: true` | 原子拒绝，回滚本批物品和来源消耗 | 必须全量入库的购买、开盒或制作 |
| `GrantByMailAsync` | 全部走原邮件交付 | 签到、马战、任务助手、佣兵远征奖励等 |

主动开启在共享 Effect 预检查中模拟全部奖励和来源消耗后的容量。部分可装下仍然拒绝；拒绝不消耗道具、材料、金币、双倍次数、幸运值或冷却。执行阶段继续按 `InventoryOnly` 校验；存储失败或实际容量不足要求整个用例回滚，不能提交部分奖励。

虚拟资源继续专属领域；全物理栏满但只授予虚拟资源的礼包不因此拒绝。邮件领取、拾取、购买与称号簿等范围仍按 [迁移矩阵](reward-migration.md) 的明确例外处理。

`GrantPreparedItemEffect` 的 `DeliveryMode` 为开包预检和执行指定相同策略，执行时调用对应的交付入口。`mailOverflow` 必传。各调用可选择由当前命令按原顺序投影交付收据，或用 `NotifyOnline` 在提交后投递变更槽和可选说明。邮件提醒随邮件创建自动安排，普通入包使用 `0x000E` 同步实际槽位，A21 可据此显示获得提示。
