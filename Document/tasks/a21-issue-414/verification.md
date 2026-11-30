---
kind: rks-verification
decision: pass
---

# #414 验证记录

使用 `content:0.3.3-dev.1`，普通分解已完成服务端自动验证与 A21 实机验收。活动路径仍保留静态证据。

| 契约条目 | 自动验证结果 |
| --- | --- |
| SC-1 普通路径 | 以真实 PVF 普通、上级、稀有模板经生产解码器和分发结算，验证应答条目、实际徽章栏位置及 2、3、3 枚的数量。三档奖池的全部候选均能通过生产物品分类落在徽章栏。 |
| SC-2 资产安全 | 验证模板错配、短包、穿戴、锁定、限时、禁止分解、已镶嵌、满包无邮件、奖励写入失败后的原件恢复及重试。两个请求竞争只结算一次。同模板新实例补进原槽后，旧包重放只下发当前快照。重建角色容器绑定后从 SQLite 读回实付结果。 |
| SC-3 活动路径 | 两个 CMD 的静态请求与结果消费者分别闭合。当前 PVF 的活动配置来自历史表，普通服务端入口未启用活动结算。 |
| SC-4 登记和隔离 | 登记生产解码器和编码器，用独立数据库和经系统分配的本机空闲端口运行 Host 拒绝测试。协议人工区、catalog 及任务文档已更新。 |

- 应用测试筛选 `AvatarDisjointTests`、`AvatarCompoundTests`、`EquipmentDisjointTests`、`DependencyGraphArchitectureTests`，85 项通过。[资产与协议分发测试](../../../Server/tests/Dfo.Server.Application.Tests/Inventory/AvatarDisjointTests.cs)
- Host 测试筛选 `AvatarDisjointTcpTests`、`AvatarCompoundTcpTests`、`OpcodeArchitectureTests`，6 项通过。真实 TCP 核对未选角色及短请求同号拒绝。[TCP 测试](../../../Server/tests/Dfo.Server.Host.Tests/AvatarDisjointTcpTests.cs)
- 协议全量 2,630 项通过，1 项失败。选角 `AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline` 第 32 帧哈希在 `86259f8a9` 基线复现，实际哈希前缀均为 `390445D4`。[快照用例](../../../Server/tests/Dfo.Server.Protocol.Tests/Game/SelectCharacter/SelectCharacterAcceptedTranscriptTests.cs#L305)
- 项目引用检查、协议对账器自测、两页机器区一致性和文档相对链接检查通过。全量旧对账器在基线报 726 项，在本分支报 729 项。新增的 3 项来自其无法解析消息枚举，导致同一入站注册两条诊断及同号出站一条诊断。新增注册已经过生产组合、真实发包和架构测试。

## 2026-11-30 变基后复验

以 `28dc3d50f` 为主干基线，重新构建 Release 并运行分解、装扮合成及架构相关筛选。Application 108 项、Infrastructure 14 项、Host 6 项和 Protocol 4 项通过。额外带跑的选角快照用例在分支和无 #414 提交的主干检出均失败于第 18 帧，实际哈希前缀均为 `16091145`。

## 2026-11-30 A21 实机结果

用户使用隔离 Host 构建 `a4f82cc75` 和 `Client-414`，按 [实机步骤](user-test.md) 核对三档成功分解、拒绝、满包及重登，回复「全都符合预期，可以走pr流程收尾了」。普通分解记为 `ClientVerified`。

对照验收前后 SQLite 快照，`Badge414` 的四件可分解装扮均已消耗，徽章由 0 枚变为 10 枚，与三档样品及另一件普通装扮的总产出吻合。限时装扮仍为原实例，已镶嵌装扮仍为原实例且保留徽章 `2550046`。`Full414` 保留原装扮和 63 个已满的徽章槽。两角色金币均保持 100,000，无溢出邮件，两库 `PRAGMA quick_check` 均为 `ok`。快照无法还原每次点击或单次堆叠显示。

同模板堆叠第三字段的原生语义、逐项错误文案和 `0x01C2` 活动操作仍待专项取证。本轮客户端未产出可归档的对应帧样本。
