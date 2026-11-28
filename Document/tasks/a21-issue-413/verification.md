---
kind: rks-verification
decision: manual_required
---

# #413 实施与验证

已接通装备石入账号金库、宠物石向同账号其他角色发附件邮件。当前开发 PVF 中，已定义且无额外材料声明的装备石按原生确认面板的等级与稀有度权重扣量。宠物石扣一颗。成功移动原 UID，装备 core 和宠物详情沿用原实例。绑定、锁定、空间或物品资格拒绝时保留库存。

## 自动验收

- 解决方案构建通过，0 警告，0 错误。生产项目引用检查通过，覆盖 13 个项目、32 条引用。
- 定向 Application 测试 **150 通过**，覆盖跨界石、账号金库、邮件和 CMD 架构。跨界样本使用开发 PVF 的 `10000706`、`10007991`、`101010340`、`63023`。从生产 decoder 经 dispatcher 和执行器写入临时 SQLite。核对角色切换后读取账号金库，以及目标角色通过原生邮件领取协议取回同 UID 和全部宠物详情。覆盖金库满、金库未启用、整理锁、装备锁、交易限制、房间限制、无效模式、无效角色位置、同步并发与同帧重放。
- SQLite 故障注入分别在装备已放入金库后的扣石阶段、宠物邮件插入阶段触发。两者均回滚源库存和目的资产，未发成功回执。底层故障沿现有执行器失败路径收口，正常业务拒绝发送 CMD 错误回执。
- 全量 Protocol 测试 **2,631 通过，1 失败**。唯一失败为 `AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline` 的第 32 帧。用 `git archive` 导出的未修改基线 `86259f8a9` 在同一 SDK 和 PVF 下复跑，得到相同的期待及实际哈希。
- 现有隔离 Host 的 `LauncherAuthenticationEndToEndTests` **1 通过**，实进程采用临时数据库、日志输出和动态选取的端口，覆盖 HTTP 登录、频道和 Game 连接。跨界资产验证来自上述 SQLite 线路测试。

从仓库根目录复验，内容相关测试使用 dev 通道 `PVF_ARCHIVE_PATH`。

```powershell
dotnet build Server/86JP.Server.slnx --nologo -m:2
python -B Tool/ProjectReferences/check.py
dotnet test Server/tests/Dfo.Server.Application.Tests --no-restore --filter 'FullyQualifiedName~CargoTransportStoneTests|FullyQualifiedName~CommandHandlerArchitectureTests|FullyQualifiedName~WarehouseStorageTests|FullyQualifiedName~MailboxCoreIntegrationTests|FullyQualifiedName~MailboxProtocolIntegrationTests' --nologo -m:2
dotnet test Server/tests/Dfo.Server.Protocol.Tests --no-restore --nologo -m:2
dotnet test Server/tests/Dfo.Server.Host.Tests --no-build --filter FullyQualifiedName~LauncherAuthenticationEndToEndTests --nologo -m:2
```

## 待实机

当前无 `WireCaptured` 或 `ClientVerified` 证据。用 [实机验收](user-test.md) 核对石头右键、二次确认与取消、收发顺序、库存与界面刷新。六种额外材料变体继续拒绝，等待成本证据。动作参数为 `4014` 的装备石等待对应配置证据。[任务契约](TaskContract.md) · [协议记录](../../../protocol/game/client-to-server/0x022E.md)
