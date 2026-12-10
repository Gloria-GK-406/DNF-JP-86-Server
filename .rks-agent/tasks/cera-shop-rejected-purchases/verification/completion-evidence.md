```yaml
kind: rks-verification
decision: pass
```

# 完成验证：商城四类被拒商品可购买

## 验证的结论

实现提交 `575f3981e`（基线 `64860bb2c`）满足 spec.md 的 AC-001..AC-012 及 TaskContract SC-1..SC-6 的自动化与文档部分。用户测试（实机）按 TaskContract 的停止点不在本任务内执行，因此不作为本结论的一部分。独立审查 [reviews/change-review.md](../reviews/change-review.md) 结论为 approved。

所有测试使用真实 PVF `~/Downloads/Script.pvf`（DF748896 基线）和隔离的临时 SQLite。

## 逐项证据

| 条件 | 结果 | 证据 |
|---|---|---|
| AC-001、AC-002（契约礼包按类型续期、再次购买、通知） | 通过 | `CeraShopRejectedCategoryTests.Contract_package_renews_each_contract_and_delivers_the_rest` 覆盖六个礼包（霸王 3584、达人 4675/3961、成长 4551/4571、晶 4491），逐类型断言首购与续购后的到期时刻、扣款、背包无契约物品；`Contract_package_notifies_each_contract_like_a_direct_purchase` 断言 NOTI 0x0042 的类型与秒数 |
| AC-003（契约边界仍拒绝） | 通过 | `Package_contract_outside_the_declared_meaning_stays_refused`（礼包期限、商品期限、未开售类型、未声明、直售服务、赠送六种）、`Package_contract_term_is_the_declared_term_times_the_accumulated_count` |
| AC-004（契约礼包赠送被拒且无副作用） | 通过 | `Contract_package_cannot_be_a_gift_and_leaves_no_trace`：报价层拒绝，线路层赠送后点券、契约、物品不变，收件人无邮件 |
| AC-005（有效期物品） | 通过 | `Usable_period_stackable_expires_its_declared_days_after_purchase`（102935、103279、5160）、`Usable_period_avatar_in_a_package_expires_after_thirty_days`（4091） |
| AC-006（复活币礼包；NPC 商店限购不变） | 通过 | `Revive_coin_package_delivers_its_coins_despite_the_npc_daily_limit`；NPC 商店测试包含在下方 250 项相关回归中全部通过 |
| AC-007（技能券解锁与 USERINFO） | 通过 | `Skill_ticket_unlocks_the_second_build_and_refreshes_user_info`：使用真实当前视图，断言扣款 5,800、技能页 1 解锁、无物品、子类型 0 的技能页索引为 0 且线上字节不为 `0xFF`、子类型 1 发出 |
| AC-008（技能券重复、同车两张、赠送） | 通过 | `Skill_ticket_is_refused_once_unlocked_twice_in_a_cart_as_a_gift_or_without_funds` |
| AC-009（失败无副作用） | 通过 | 契约礼包余额不足与存储失败回滚、有效期物品余额不足与背包已满、技能券余额不足，均断言余额、物品、契约、技能页不变 |
| AC-010（全目录 513 → 53，新增被拒 0） | 通过 | [catalog-diff.md](catalog-diff.md)：37,204 个商品，被拒 513 → 53，新增被拒 0，剩余 53 全部属于 Scope Out，拒因文本与基线一致 |
| AC-011（文档） | 通过 | `Document/tasks/cera-shop-rejected-purchases/evidence.md`、`user-test.md`，`protocol/game/client-to-server/0x0040.md` 新节，`Document/CeraShop-PhysicalPurchase-20260909.md` 更新；文档同步检查脚本输出与基线逐行相同（脚本在基线上本就报告既有问题，本任务未新增） |
| AC-012（构建与测试） | 通过 | 见下节 |

## 构建与测试（当前提交 `575f3981e`）

- `dotnet build Server/86JP.Server.slnx -c Release`：0 警告，0 错误。
- 本次新鲜运行：
  - 应用层相关测试（CeraShop、NameTag、SkillBuild、NpcShop、PackageOpening、GuildRedPacket）：250 项全部通过，其中本任务新增 25 项；
  - 协议层商城测试：8 项全部通过；
  - 基础设施层相关测试：71 项中 69 项通过，2 项失败均在基线失败集合内。
- 全量测试项目都在基线源码副本（`git archive 64860bb2c`）上用同一 PVF 重跑，逐项对比失败集合：

  | 项目 | 任务分支 | 基线 | 失败集合 |
  |---|---|---|---|
  | Application | 8466 项，失败 33，跳过 18 | 8441 项，失败 33，跳过 18 | 相同 |
  | Infrastructure | 1161 项，失败 17，跳过 3 | 同 | 相同 |
  | Protocol | 2872 项，失败 9 | 2872 项，失败 8 | 多出的 `ItemPathLiveTests` 是一次 TCP 连接被拒（当时有并行构建与测试），单独重跑 3 次均通过；其余 8 项相同 |
  | Host | 475 项，失败 5，跳过 2 | 同 | 相同 |
  | Persistence | 562 项，失败 38 | 同 | 相同 |

  基线已有的失败都在与商城无关的模块里（地下城、任务、城镇投影、选角字节流、PVF 内容源等），原因是本地 PVF 不是这些测试预期的 A21 档案，或是既有环境问题。`Dfo.Server.Abstractions.Tests` 只有 `.gitkeep`，不在解决方案中。
- 本地诊断输出（不作为持久依赖）：`.local-evidence/` 下的各项目测试输出和失败集合。

## 范围限制

- 没有 A21 实机结果。客户端提示文案、技能券购买后能否立即切到第二页，都要等用户测试。
- 本地 PVF 不是部署档案；用户测试前需要在部署 PVF 上确认商品号。
- 审查提出的非阻塞建议（`*Rule` 命名、技能页按职业初始化和子类型 1 双页内容未直接断言、契约礼包背包已满未单测、开箱与商城对契约类型的接受范围不一致）记录为残余风险，不影响上述条件的判定。
