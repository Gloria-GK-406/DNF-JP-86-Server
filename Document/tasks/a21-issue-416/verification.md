---
kind: rks-verification
decision: manual_required
---

# #416 验证记录

当前提交完成 [任务契约](TaskContract.md) 的服务端范围，待 [A21 实机验收](user-test.md)。使用开发 PVF `a97132dd…`、模拟报文入口及独立临时 SQLite，测试经过已注册的 decoder、dispatcher、玩法执行器、事务和编码器。这一轮自动化不依赖测试 Host，复测另起独立 Host。

| 验收 | 结果 |
|---|---|
| SC-1、SC-2 | 真实 PVF 的高级、稀有和活动箱、染色和洗色通过。校验错误不扣道具，染色保留第二色，稀有装扮即使声明染色也拒绝。两个请求通过生产 decoder 注册测试。 |
| SC-3 | 只扣源道具。目标写入失败时箱子回滚，同请求可在故障解除后重试。兑换材料在使用和重放时保持原数量。两次并发确认相同染色只扣一份。 |
| SC-4 | 清除容器绑定并重新进场后读回原 UID、属性及色值。经既有换装路径，公开外观的 4 字节颜色块与存储一致。双端显示待实机。 |
| SC-5 | 协议人工区及 catalog 登记了两条 CMD。构建、自动验证、实机步骤及未支持变体均已记录。 |

## 自动验证

- `dotnet build Server/86JP.Server.slnx` 成功，0 警告、0 错误。
- `Dfo.Server.Application.Tests` 的 `AvatarTreatmentTests`、`AvatarAppearanceTests`、`AvatarCompoundTests` 和 CMD、opcode、通知架构定向组共 121 项通过，其中本任务的实际 PVF／SQLite 用例 10 项。
- `Dfo.Server.Networking.Tests` 的 `AvatarTreatmentRegistrationTests` 共 2 项通过。新增注册前两项均因相应 decoder 缺失而失败。
- `Dfo.Server.Protocol.Tests` 全量 2,630 项通过，1 项失败。失败为 `AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline` 的第 32 帧。独立展开原始 `86259f8a9` 重跑该测试，预期与实际哈希差异完全相同。
- `check-server-documentation-sync.py` 在原始基线和本分支均解析出 0 条 C2S decoder 注册。工具只扫描 Protocol 内声明的常量，当前实际注册使用 Data 的消息枚举。两条 S2C 通过登记的响应映射可被工具识别。本地诊断日志位于忽略目录 `artifacts/a21-issue-416/`。

## 2026-11-29 实机反馈修正

用户截图显示已调整的暗影火龙之息上衣缺少「选择属性值」行。库内选项 3 对应 PVF 公共属性组 50 的血气唤醒 +1。旧装扮增量把 3 写在 ext_data1（条目 +0x0A），其后 +0x0B 的 u16 为零。数据库继续使用已有的 Attribute 编码，装扮清单和穿戴编码统一把选项写入 u16。证据见 [01CC](../../../protocol/game/client-to-server/0x01CC.md)。

兑换材料修正前四个场景回归失败，修正后定向 68 项通过。装扮线字段断言在旧版 4 项失败，修正后定向共 231 项通过。隔离库备份已通过完整性检查。测试角色领回误扣的 24 个兑换材料，并设为 30 级、已学血气唤醒和死亡抗拒的狂战士，原上衣选项仍为 3。

## 待实机验证

采集确认、取消及失败路径的真实帧，核对原生界面、扣费回显与刷新顺序。对属性调整后穿戴、染色后双端查看与正常退出重登进行验收。当前代码对特殊调整箱和染色变体的边界见任务契约。

2026-11-29 旧版 #416 测试服中，高级箱使用两次，箱数从 3 到 1，兑换材料被误扣 24。暗影火龙之息上衣原实例 UID 9 保存了选项 3，即血气唤醒 +1。主测角色当时是未转职的 1 级鬼剑士，技能表中没有血气唤醒。这次观察确认选项写入，技能有效等级与本次扣除修正仍需复验。
