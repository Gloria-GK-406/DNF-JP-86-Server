---
kind: rks-verification
decision: pass
---

# #418 验证结果

任务分支为 `task/a21-issue-418`。以下首轮自动验证以 `86259f8a9f072a0dd5988aae63b3fec7bc415e55` 为基线。
2026-11-30 A21 用户验收通过。 [任务契约](TaskContract.md) · [实机结果](a21-user-test.md)

| 验证 | 结果 |
| --- | --- |
| `dotnet build Server/86JP.Server.slnx` | 通过，0 警告，0 错误 |
| `Dfo.Server.Application.Tests`，筛选 `GoldLimit`、`AuctionRuleServiceTests`、`GoldConsignmentRuleTests` | 73 项通过。包含同目标双提交、逐档和封顶、无效字节长度、余额与等级拒绝、写入及延迟外键提交失败回滚、历史不对称上限、高价上架事务和携带边界 |
| `Dfo.Server.Persistence.Tests`，筛选 `Auction`、`CharacterEntryStateRepository`、`InventoryEntryRepository` | 60 项通过 |
| `Dfo.Server.Networking.Tests`，筛选 `GoldLimitUpgradeWireTests`，使用 dev PVF | 1 项通过。经独立 Host 真实 TCP 测 6 字节成功、7 字节拒绝、余额和即时档位通知。重连重登恢复，切换同账号角色回到 0 档 |
| `Dfo.Server.Protocol.Tests` | 2,630 项通过，1 项失败。主线同样在选角字节摘要的帧 32（`00/00AC`）失败，实际摘要一致 |
| `Dfo.Server.Networking.Tests`，筛选 `Characterization` | 范围回归 5 项通过、14 项失败。同 PVF 下主线为 4 项通过、14 项失败，旧流程快照已有入场顺序／字节差异，包括基线额外发送的 `00/007F`。此功能的专项 TCP 用例通过 |

确认工作区基线、协议入口与受影响调用点。角色上限与钱包共用 SQLite 写事务和既有存储，角色携带读取现有规则，拍卖规则读取同一角色档位，选角及即时通知复用同一个编码。在 22 份受影响的选角快照中，只插入了紧随 `00/0331` 的 `00/039B` 零档帧，旧帧逐字节核对。

实机验收覆盖原生入口、扣费与拒绝、普通拍卖、邮件金币边界、切换角色和重登。原服拒绝的公共错误字节及专用首字节仍待线证，当前实现用零填充。独立竞标人金额上限仍待取证。

## PR 前复验

在 `a6a9b30d9` 上变基后，Release 构建通过（0 警告、0 错误），整套 `Category=Unit` 通过。Application 专项 73 项、Persistence 专项 60 项、dev PVF 的独立 Host 金币升档 TCP 用例 1 项通过。

选角静态字节摘要和选角 TCP 旧快照各有一项失败。用同一 dev PVF 对未改动的 `a6a9b30d9` 单独构建并复现了两项失败。静态摘要在第 18 帧的期望值和实际值一致复现，TCP 快照在位置 2 已出现额外的 `00/007F`。
