---
kind: rks-verification
decision: pass
---

# #406 交付验证

服务端候选已在任务工作区验证，经正常登记的 decoder、handler、命令总线、SQLite 工作单元与出站编码器。
测试读取开发 PVF `content:0.3.3-dev.1` 并使用隔离数据库。第一册换职和旁观端特效有首版实机结果，
修正版两册扣书和金币入口已实机对账，用户确认金币不足时正常拒绝，以及重登后职业、余额和报价均保持。

| 检查 | 结果 |
| --- | --- |
| `dotnet build Server/86JP.Server.slnx -m:2 --nologo` | 成功，0 警告、0 错误。 |
| `dotnet test Server/tests/Dfo.Server.Application.Tests --no-restore --filter 'FullyQualifiedName~CareerChangeIntegrationTests\|FullyQualifiedName~OrdinaryQuestEffectTests\|FullyQualifiedName~CommandHandlerArchitectureTests'` | 修正版 114 通过，无跳过。两册在零材料或持有兑换材料时都只扣源书一本，覆盖觉醒保留、金币不足、当前职业和陈旧帧拒绝、同目标并发、职业任务拦截、两个模式的技能页和同城公开投影。注入技能写入故障时验证金币／物品、职业及次数全回滚。重新读取选角事实验证职业和计数持久性。含原首次转职与觉醒路径回归。 |
| NPC 商店和协议相关复测 | `NpcShopPurchaseTests`、`NpcShopRuleTests` 共 42 通过。`CareerChangeCodecTests`、`NpcShopGainProjectionTests` 共 10 通过。 |
| 修正版隔离 Host Release 构建 | 0 警告、0 错误。隔离 Host 的 gate、Channel 和 Game 端口通过就绪检查，沿用原隔离数据库和 PVF。 |
| `dotnet test Server/tests/Dfo.Server.Protocol.Tests --no-build` | 2,635 通过，1 失败。新协议和陈旧帧结构守护单独运行 14 项，全通过。新增进场投影用例覆盖通知位置及五字节编码。 |
| `dotnet test Server/tests/Dfo.Server.Persistence.Tests --no-build --filter FullyQualifiedName~CharacterExperienceStoragePolicyTests` | 1 通过。验证已有等级在移除 XP 后仍保留最高记录，并覆盖插入、等级重投影和重新安装规则。 |
| `dotnet test Tool/DbMigrate.Tests --no-build` | 首版候选 75 通过。v50 升到候选库 v51 时保持职业、现等级、经验，初始次数为 0，最高等级从已有角色行初始化。主干集成结构见下节。 |

第一次对新增入口的注册测试在基线因两个 decoder 未登记而失败。当前分支已通过该测试。
在首版 `ba51e7216` 上，仅更新后的 `CareerChangeIntegrationTests` 复现 5 项失败。
两册在零材料时返回 `InsufficientMaterials`，有材料时把 85／130 扣为零。修正版按上表通过。

协议全量的唯一失败是
`SelectCharacterAcceptedTranscriptTests.AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline`。
从 `86259f8a9` 导出的源代码独立编译并单独运行该用例，复现相同的第 32 帧哈希差异
（期望 `5FC962E0…`，实际 `390445D4…`），归于基线。保留该测试的原有断言。

## 主干集成复验

变基至 `d949b066c` 后，保留主干 v51 的 NPC 好感迁移，将改转职迁移顺延为 v51 → v52。
选角的改转职通知仍紧随本地角色状态与公会身份，NPC 好感通知仍紧随城镇准备。

- 解决方案构建通过，0 警告、0 错误。应用集成与架构回归 171 项通过，包含改转职、首次转职与觉醒、商店、好感与技能指令。
- DbMigrate 76 项及最高等级持久化 1 项通过。v51 → v52 保留好感点数、次数、周期与原职业、等级、经验。
- 协议单元及好感进场回归 1,014 项通过，包含两类进场通知同时存在的顺序检查。
- 带开发 PVF 的协议全量 2,648 项通过。独立导出并编译 `d949b066c`，同一进场快照用例复现完全相同的第 32 帧哈希差异。该用例未标为 Unit，在 PR 单元门范围外。

## PR 审核回归

任务资格与不可放弃任务的判断归入任务规则服务。骑士主盾和副槽的阻断判断归入改转职规则服务。
规则条件与结算流程保持原样。解决方案重新构建通过，应用回归 172 项、协议与进场回归 1,014 项通过。
应用回归新增骑士副槽有装备时拒绝换职并保留职业与书本的用例。

## 实机边界

2026-11-29 14:21:59，用户在首版隔离服用 `Book406A` 完成第 1 册换职，并确认另一客户端看到了换职特效。
服务端日志记录 `Game:06` 收到成功回执（16 字节）和技能状态更新，`Game:05` 收到旁观者状态
`NOTI 0x0002`。隔离库对账为职业 1→3、书 2→1、材料 85→0、金币仍为 200113、金币改选次数仍为 0。
材料变动来自首版错误结算。日志诊断指针为本工作树 `artifacts/a21-issue-406-live-20261129/server.stdout.log`，第 2154–2172 行。

同日，用户确认修正版的两册复测通过。`fd6d38d95` 隔离服日志记录 14:45 和 14:46 的两次 `0x01F7`
成功回执。只读对账显示 `Book406A` 职业 3→2，第一册 1→0，材料一直为 0。 `Book406B` 职业
0x11→0x14，保留一觉，第二册 1→0，材料仍为 130。两者金币与付费次数保持原值。
本工作树的日志诊断指针为 `artifacts/a21-issue-406-live-20261129/server-book-fix.stdout.log`，
第 4778、5482 行。

同日，用户用 `Book406A` 测试金币改转职。隔离库快照和付费前对账均为 200113 金币、改选次数 0。
15:01:10 第一次成功，发送职业和技能刷新，没有金币更新。15:01:22 第二次成功，新增金币更新。
15:01:40 第三次只发应答，没有成功时的状态更新。只读对账为 100000 金币、成功次数 2、职业 1。
实扣 100113 金币，第三次没有产生费用或继续计数。日志诊断指针同上，第 8696、8750–8754、8808 行。
当时余额低于第三档 133484，用户确认客户端的金币不足拒绝表现正常。

15:03:36 重登，服务器发出 `0x0466`（20 字节，日志第 9182 行）。用户确认职业保持，
钱包仍是 100000 金币，下一档仍为 133484。未再次结算。完整原始双向帧和两册之外的书券仍待取证。
