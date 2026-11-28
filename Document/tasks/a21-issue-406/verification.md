---
kind: rks-verification
decision: manual_required
---

# #406 交付验证

服务端候选已在任务工作区验证。通过正常登记的 decoder、handler、命令总线、SQLite 工作单元与出站编码器；
测试实际读取开发 PVF `content:0.3.3-dev.1`。业务用例使用隔离数据库。本轮实机状态为待验证。

| 检查 | 结果 |
| --- | --- |
| `dotnet build Server/86JP.Server.slnx -m:2 --nologo` | 成功，0 警告、0 错误。 |
| `dotnet test Server/tests/Dfo.Server.Application.Tests --no-build --filter 'FullyQualifiedName~CareerChangeIntegrationTests\|FullyQualifiedName~OrdinaryQuestEffectTests\|FullyQualifiedName~CommandHandlerArchitectureTests'` | 113 通过。真实 PVF 的两册价格与等级、觉醒保留、主背包分堆扣量、材料及金币不足、当前职业和陈旧帧拒绝、同目标并发、职业任务拦截、两个模式的技能页和同城公开投影。注入技能写入故障时验证金币／物品、职业及次数全回滚。重新读取选角事实验证职业和计数持久性。含原首次转职与觉醒路径回归。 |
| `dotnet test Server/tests/Dfo.Server.Protocol.Tests --no-build` | 2,635 通过，1 失败。新协议和陈旧帧结构守护单独运行 14 项，全通过。新增进场投影用例覆盖通知位置及五字节编码。 |
| `dotnet test Server/tests/Dfo.Server.Persistence.Tests --no-build --filter FullyQualifiedName~CharacterExperienceStoragePolicyTests` | 1 通过。验证已有等级在移除 XP 后仍保留最高记录，并覆盖插入、等级重投影和重新安装规则。 |
| `dotnet test Tool/DbMigrate.Tests --no-build` | 75 通过。v50 升到 v51 时保持职业、现等级、经验，初始次数为 0，最高等级从已有角色行初始化。 |

第一次对新增入口的注册测试在基线因两个 decoder 未登记而失败。当前分支已通过该测试。

协议全量的唯一失败是
`SelectCharacterAcceptedTranscriptTests.AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline`。
从 `86259f8a9` 导出的源代码独立编译并单独运行该用例，复现相同的第 32 帧哈希差异
（期望 `5FC962E0…`，实际 `390445D4…`），归于基线。保留该测试的原有断言。

## 实机边界

人工验收仍需执行[编号流程](user-test.md)。重点是确认／取消的双向帧、即时职业与技能重绘、观察端显示、
重登金币报价及 `0x0466` 原生第二字段与帧顺序。两册之外的书券证据差额见 [任务契约](TaskContract.md)。
