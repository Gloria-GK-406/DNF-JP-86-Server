---
kind: rks-verification
decision: pass
---

# #413 实施与验证

已接通装备石入账号金库、宠物石向同账号其他角色发附件邮件。当前开发 PVF 中，已定义且无额外材料声明的装备石按原生确认面板的等级与稀有度权重扣量。宠物石扣一颗。成功移动原 UID，装备 core 和宠物详情沿用原实例。绑定、锁定、空间或物品资格拒绝时保留库存。

## 自动验收

- 分支变基到 `e1afc1860` 后，Release 解决方案构建通过，0 警告，0 错误。生产项目引用检查通过，覆盖 13 个项目、32 条引用。本地 Release 的 `Category=Unit` 测试通过，包含跨界原生入口和宠物附件摘要回归。跨界资格和消耗计算经规则服务读取 PVF，内容边界架构测试通过。
- 定向 Application 测试 **168 通过**，覆盖跨界石、账号金库、邮件、CMD 架构及主干新加入的 NPC 赠礼。跨界样本使用开发 PVF 的 `10000706`、`10007991`、`101010340`、`63023`。从生产 decoder 经 dispatcher 和执行器写入临时 SQLite。核对角色切换后读取账号金库，以及目标角色通过原生邮件领取协议取回同 UID 和全部宠物详情。覆盖金库满、金库未启用、整理锁、装备锁、交易限制、房间限制、无效模式、无效角色位置、同步并发与同帧重放。
- SQLite 故障注入分别在装备已放入金库后的扣石阶段、宠物邮件插入阶段触发。两者均回滚源库存和目的资产，未发成功回执。底层故障沿现有执行器失败路径收口，正常业务拒绝发送 CMD 错误回执。
- 全量 Protocol 测试 **2,633 通过，1 失败**。唯一失败为 `AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline` 的第 32 帧。用 `git archive` 导出的未修改主干 `e1afc1860` 在同一 SDK 和 PVF 下复跑，期待及实际哈希均相同。
- 现有隔离 Host 的 `LauncherAuthenticationEndToEndTests` **1 通过**，实进程采用临时数据库、日志输出和动态选取的端口，覆盖 HTTP 登录、频道和 Game 连接。跨界资产验证来自上述 SQLite 线路测试。

从仓库根目录复验，内容相关测试使用 dev 通道 `PVF_ARCHIVE_PATH`。

```powershell
dotnet build Server/86JP.Server.slnx -c Release --nologo -m:2
python -B Tool/ProjectReferences/check.py
dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit' --nologo -m:2
dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --no-build --filter 'FullyQualifiedName~CargoTransportStoneTests|FullyQualifiedName~CommandHandlerArchitectureTests|FullyQualifiedName~WarehouseStorageTests|FullyQualifiedName~Mailbox|FullyQualifiedName~NpcFavorGiftTests' --nologo
dotnet test Server/tests/Dfo.Server.Protocol.Tests -c Release --no-build --nologo
dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter FullyQualifiedName~LauncherAuthenticationEndToEndTests --nologo
```

## A21 实机结果

2026-11-29 用户确认装备、宠物两条正常跨界流程符合预期并通过验收。首轮 CargoB 进城崩溃已定位至 `NOTI 0x0061` 宠物附件缺少状态选择字节。回归用例在旧编码器上将首段长度读为 0，补齐后读取 4 和 8，邮件键与领取键保持有效。同一隔离库换上修复后，实机进入 CargoB，用户完成验收。只读核对原宠物 UID、名字、状态与进度值在领取后完整保留。

额外材料及 `4014` 变体仍按契约拒绝。逐项实机覆盖及证据见 [用户验收](user-test.md)。[任务契约](TaskContract.md) · [跨界协议](../../../protocol/game/client-to-server/0x022E.md) · [邮件协议](../../../protocol/game/server-to-client/NOTI-0x0061.md)

## PR 审核修订

迁移赛丽亚房间判定到通用物品使用事实链。城镇规则以同一 PVF `Gate` 标记识别赛丽亚房间，地下城参与状态优先。跨界石校验原会话与当前位置，再直接使用物品使用服务提供的事实。两种跨界的限制、错误码和结算步骤沿用实机验收范围。

新回归用例 `Item_use_recognizes_the_account_cargo_stones_declared_room` 在旧实现的赛丽亚房间得到 `PlaceNotAllowed`。修订后，当前 PVF 的装备石在房内通过通用物品使用判定，移到普通城镇后返回 `PlaceNotAllowed`。变基到 `c31d3a8c4` 后，Release 构建、服务端单元套件、项目引用检查、259 项定向 Application 测试及隔离 Host 登录测试通过。全量 Protocol 套件 2,643 项通过，唯一失败仍是上文的选角第 32 帧，期待与实际哈希均与已经记录的基线一致。
