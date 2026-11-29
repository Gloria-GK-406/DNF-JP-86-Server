---
kind: rks-verification
decision: manual_required
---

# #406 交付验证

服务端候选已在任务工作区验证，经正常登记的 decoder、handler、命令总线、SQLite 工作单元与出站编码器。
测试读取开发 PVF `content:0.3.3-dev.1` 并使用隔离数据库。第一册换职和旁观端特效有首版实机结果，
修正版扣书与后续流程待复测。

| 检查 | 结果 |
| --- | --- |
| `dotnet build Server/86JP.Server.slnx -m:2 --nologo` | 成功，0 警告、0 错误。 |
| `dotnet test Server/tests/Dfo.Server.Application.Tests --no-restore --filter 'FullyQualifiedName~CareerChangeIntegrationTests\|FullyQualifiedName~OrdinaryQuestEffectTests\|FullyQualifiedName~CommandHandlerArchitectureTests'` | 修正版 114 通过，无跳过。两册在零材料或持有兑换材料时都只扣源书一本，覆盖觉醒保留、金币不足、当前职业和陈旧帧拒绝、同目标并发、职业任务拦截、两个模式的技能页和同城公开投影。注入技能写入故障时验证金币／物品、职业及次数全回滚。重新读取选角事实验证职业和计数持久性。含原首次转职与觉醒路径回归。 |
| NPC 商店和协议相关复测 | `NpcShopPurchaseTests`、`NpcShopRuleTests` 共 42 通过。`CareerChangeCodecTests`、`NpcShopGainProjectionTests` 共 10 通过。 |
| 修正版隔离 Host Release 构建 | 0 警告、0 错误。隔离 Host 的 gate、Channel 和 Game 端口通过就绪检查，沿用原隔离数据库和 PVF。 |
| `dotnet test Server/tests/Dfo.Server.Protocol.Tests --no-build` | 2,635 通过，1 失败。新协议和陈旧帧结构守护单独运行 14 项，全通过。新增进场投影用例覆盖通知位置及五字节编码。 |
| `dotnet test Server/tests/Dfo.Server.Persistence.Tests --no-build --filter FullyQualifiedName~CharacterExperienceStoragePolicyTests` | 1 通过。验证已有等级在移除 XP 后仍保留最高记录，并覆盖插入、等级重投影和重新安装规则。 |
| `dotnet test Tool/DbMigrate.Tests --no-build` | 75 通过。v50 升到 v51 时保持职业、现等级、经验，初始次数为 0，最高等级从已有角色行初始化。 |

第一次对新增入口的注册测试在基线因两个 decoder 未登记而失败。当前分支已通过该测试。
在首版 `ba51e7216` 上，仅更新后的 `CareerChangeIntegrationTests` 复现 5 项失败。
两册在零材料时返回 `InsufficientMaterials`，有材料时把 85／130 扣为零。修正版按上表通过。

协议全量的唯一失败是
`SelectCharacterAcceptedTranscriptTests.AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline`。
从 `86259f8a9` 导出的源代码独立编译并单独运行该用例，复现相同的第 32 帧哈希差异
（期望 `5FC962E0…`，实际 `390445D4…`），归于基线。保留该测试的原有断言。

## 实机边界

2026-11-29 14:21:59，用户在首版隔离服用 `Book406A` 完成第 1 册换职，并确认另一客户端看到了换职特效。
服务端日志记录 `Game:06` 收到成功回执（16 字节）和技能状态更新，`Game:05` 收到旁观者状态
`NOTI 0x0002`。隔离库对账为职业 1→3、书 2→1、材料 85→0、金币仍为 200113、金币改选次数仍为 0。
材料变动来自首版错误结算。日志诊断指针为本工作树 `artifacts/a21-issue-406-live-20261129/server.stdout.log`，第 2154–2172 行。

修正版的[编号流程](user-test.md)覆盖零材料用第 1 册、持有材料用第 2 册、取消、重登后库存与一觉阶段、
金币报价及 `0x0466`。完整原始双向帧和两册之外的书券仍待取证。
