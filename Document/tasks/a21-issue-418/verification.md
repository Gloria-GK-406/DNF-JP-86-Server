---
kind: rks-verification
decision: manual_required
---

# #418 自动验证结果

任务分支 `task/a21-issue-418` 基于 `86259f8a9f072a0dd5988aae63b3fec7bc415e55`。
服务端实现和协议证据已交付，A21 原生验收待执行。[任务契约](TaskContract.md) · [实机步骤](a21-user-test.md)

| 验证 | 结果 |
| --- | --- |
| `dotnet build Server/86JP.Server.slnx` | 通过，0 警告，0 错误 |
| `Dfo.Server.Application.Tests`，筛选 `GoldLimit`、`AuctionRuleServiceTests`、`GoldConsignmentRuleTests` | 73 项通过。包含同目标双提交、逐档和封顶、无效字节长度、余额与等级拒绝、写入及延迟外键提交失败回滚、历史不对称上限、高价上架事务和携带边界 |
| `Dfo.Server.Persistence.Tests`，筛选 `Auction`、`CharacterEntryStateRepository`、`InventoryEntryRepository` | 60 项通过 |
| `Dfo.Server.Networking.Tests`，筛选 `GoldLimitUpgradeWireTests`，使用 dev PVF | 1 项通过。经独立 Host 真实 TCP 测 6 字节成功、7 字节拒绝、余额和即时档位通知。重连重登恢复，切换同账号角色回到 0 档 |
| `Dfo.Server.Protocol.Tests` | 2,630 项通过，1 项失败。主线同样在选角字节摘要的帧 32（`00/00AC`）失败，实际摘要一致 |
| `Dfo.Server.Networking.Tests`，筛选 `Characterization` | 范围回归 5 项通过、14 项失败。同 PVF 下主线为 4 项通过、14 项失败，旧流程快照已有入场顺序／字节差异，包括基线额外发送的 `00/007F`。此功能的专项 TCP 用例通过 |

确认工作区基线、协议入口与受影响调用点。角色上限与钱包共用 SQLite 写事务和既有存储，角色携带读取现有规则，拍卖规则读取同一角色档位，选角及即时通知复用同一个编码。在 22 份受影响的选角快照中，只插入了紧随 `00/0331` 的 `00/039B` 零档帧，旧帧逐字节核对。

实机验收需补原生入口、真实成功与拒绝、背包和拍卖 UI、切换角色与重登。原服拒绝的公共错误字节及专用首字节仍待线证，当前实现用零填充。独立竞标人金额上限仍待取证。
