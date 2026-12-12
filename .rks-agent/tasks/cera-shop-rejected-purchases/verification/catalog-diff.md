# 全目录报价对比（AC-010 / RQ-011）

## 条件

两次运行条件相同：同一 harness（[support/ZzCeraShopCatalogAudit.cs.txt](support/ZzCeraShopCatalogAudit.cs.txt)）、同一 PVF `~/Downloads/Script.pvf`（DF748896 基线）、85 级、空背包、余额充足，礼包取每个选择组的首项，时装取首个能力。基线表在主干 `64860bb2c` 上生成；任务表在本任务实现提交的工作树上生成。逐商品对比用 [support/catalog_diff.py](support/catalog_diff.py)。

harness 只在运行时临时放进测试项目，运行后已删除，不进入提交。

## 结果

| 项 | 数量 |
|---|---:|
| 目录商品 | 37,204 |
| 基线被拒 | 513 |
| 任务被拒 | 53 |
| 由拒绝变为可购买 | 460 |
| 由可购买变为被拒 | 0 |
| 仍被拒且拒因文本变化 | 0 |

可购买的 460 个按基线拒因分为：服务类礼包组件（契约）395、`[usable period]` 32、`[daily purchase limit]` 32、`[not stackable buy]` 1。395 + 32 + 32 + 1 = 460。

## 剩余 53 个被拒商品

全部属于 TaskContract Scope 不包含的类别，拒因与基线完全相同。本任务消除的拒因没有让任何商品暴露出第二个拒因。

| 类别 | 商品 | 数量 |
|---|---|---:|
| 时装能力声明无法解析（`UnsupportedAvatarAbilities`） | 295516–295527、455192–455203 | 24 |
| 礼包含疲劳类契约物品 29（premiumlist type 16，未开售，按 RQ-003 保持拒绝） | 3604–3613 海之勇者礼包 | 10 |
| 目录尾部字段未解释（`UnknownCatalogConditions`） | 100043、100061、100122、102232、102237、103944、103945、103946、117465、292735 | 10 |
| 目录行重复或不完整（`MalformedCatalog`） | 5129–5133 | 5 |
| 限购初始标志 2（`[buy restrict item]`） | 101078、102494 | 2 |
| 角色栏扩展券 2660239（`Unsupported subscription declaration`） | 103660 | 1 |
| 商品号 −1 的魔王契约行（`InvalidIdentityOrCount`） | −1 | 1 |

24 + 10 + 10 + 5 + 2 + 1 + 1 = 53。

与 TaskContract Scope Out 的对应：海之勇者礼包即契约里的“挑战者礼品礼包”类；`UnknownCatalogConditions` 即“目录尾字段 99/100”；`UnsupportedAvatarAbilities` 即“时装属性数据损坏”。
