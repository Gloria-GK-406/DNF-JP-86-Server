# 商城拒购收尾复核 · 2026-12-12

分支基线 `ad888cf3b`，与主干 `76d8ba0f9` 之间已有第一轮商城修复。使用 ClientStore dev 的 Script.pvf，SHA-256 为 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。沿用[全目录工具](../../../.rks-agent/tasks/cera-shop-rejected-purchases/verification/support/ZzCeraShopCatalogAudit.cs.txt)，85 级、空背包、余额充足、每个选择组取首项。按商品号逐行对比 37,204 行，自购报价和规划拒绝由 53 降至 26，恢复 27，新增拒绝 0。此检查不覆盖所有选项组合、客户端可见性或实际付款。

> 后续[权益 16 修订](premium16-observation.md)已在独立通道 cera-no16 移除海之勇者礼包中的物品 29，十款模拟购买通过，剩余 16 条拒购。下文保留原 dev 基线。

## 修订版第二步 · 野生力量商品号

在 cera-no16 通道的权益清理版上运行 `dotnet run --project Tool/PvfRenumberWildAvatar -- <权益清理版路径> <新档路径>`。派生版本 0.3.3-dev.1-cera-no16.2，SHA-256 为 B47C505A2488AEFF097BFFA42099A817630ABCAA0B850929B32AF537459DBA83。

仅修改 etc/cerashop.etc 的五个商品号。野生力量熊、猫、狐狸、麒麟、狮子依次使用 5308–5312，物品号依次为 52、55、53、54、56。百鬼夜行保留 5129–5133。两组售价均为 18,800 点券，服务端重复编号检查不变。

全目录自购对比中，唯一商品号从 37,204 增至 37,209，原编号仅 5129–5133 恢复可购，新增五个商品均可购，其余记录不变。剩余拒购 11 条。见[十款购买检查](verification/WildAvatarCeraShopTests.cs.txt)，复跑方式同[权益清理记录](premium16-observation.md)。检查原包到账，不包括开包或 A21 客户端操作。

## 新增支持

- **装扮 24 行**。295516–295527、455192–455203。dev 内联 `[avatar select ability]` 分别为完整的 0–2、0–3 属性后跟单独的 3、4。仅在连续、从零起的完整属性序列后忽略这个孤立的下一序号，不能选择它。技能、共享表、重复项和半条属性仍按原规则检查。内容可由 PvfProbe dump 物品 2688214、2740837 对应 equ 复核。此容错是 CurrentImplementation，客户端展示待验。
- **限购 2 行**。101078、102494 声明分别为 `16 101078 1 2`、`80 102494 1 2`。[A21 静态证据](../../../protocol/game/server-to-client/NOTI-0x0344.md)支持非零可买。按现行账号规则购买后锁 24 小时，2 是否另有运营含义未证实。
- **角色栏 1 行**。103660 的 2660239 见 `stackable/cash/character_slotkit.stk`，每次 +1，上限 40。[70Reference](../package-opening-328/refs/70-server.md) 的特殊物品处理器 8 与之对应。ServerS4A21 的 CharacterSlotPolicy 用账号上限控制建角，其缺省 17 不适用于本仓。保留本仓 32 栏基础值，v104 记录增量，旧库用 [DbMigrate](../../DatabaseSchemaMigration.md) 离线升级。商城与扣费同事务比较旧值并写入增量，角色列表、换位、建角共用新容量。未增发协议，回选时更新，A21 是否立即显示待验。

## 保留拒购的 26 行

| 商品 | 证据和原因 |
|---|---|
| 3604–3613 | 海之勇者含 29。dev `stackable/cash/premium_challenger.stk` 写明无限疲劳，`etc/premiumlist_new.etc` token 202–215 给出 type 16、term 30、unlimit fatigue 1 和 expire time 1189198800。按 Unix 秒为 2007-09-07 21:00 UTC。截止时间与续期的优先级未知，不能直接承诺 30 天有效。 |
| 5129–5133 | `etc/cerashop.etc` token 211847 和 229337 起各有五行。同一组编号分别指向 52、55、53、54、56 与 10008024、10008023、10008022、10008027、10008026，不能据编号唯一发货。 |
| 100043、100061、100122、102232、117465、292735 | 末列组合分别为 99 加 50009、50010、50012、50019、50013、50016。含 1 点券占位契约。[A21 静态记录](../../../protocol/patterns/data/probes/a21-cerashop-columns-20261113.md)未确认关联条件。 |
| 103944–103946、102237 | 三种新年礼盒是 100 加 70153、70152、70151，宠物封印胶囊是 0 加 70052。关联编号的用途未确认。 |
| −1 | 魔王契约占位行，没有有效正商品号。 |

## 验证

最终解决方案构建 0 警告、0 错误。隔离测试 Application 商城及角色生命周期 152，Infrastructure 商城 46，Protocol 商城、选角和回选 51，Persistence 全项目 563，均通过且无跳过。另运行一次临时目录审计。持久化首轮失败源于旧测试夹具，包括公会发邮件参数、v102 表数和 v103 物品列，已对齐现行接口和结构。未使用玩家库，未做 A21 实机验证。见[实机步骤](user-test.md)。
