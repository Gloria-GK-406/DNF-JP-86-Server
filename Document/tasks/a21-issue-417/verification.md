---
kind: rks-verification
decision: manual_required
---

# #417 本地验证

本地候选验证通过，A21 用户验收待完成。基线为 `86259f8a9f072a0dd5988aae63b3fec7bc415e55`，
分支为 `task/a21-issue-417`。自动验证读取 dev 的 `Script.pvf`，使用任务工作树内的隔离 SQLite 测试库，
由生产入口解码并经命令总线结算。此次未启动测试 Host，实机环境待用户确定时间后准备。

| 条件 | 结果 |
|---|---|
| SC-1 | 两组现行 PVF 素材走实际请求入口。受控抽样得到同档 `3619` 和升一档 `3604`，各消耗一件合成器和两张卡，金币不变。比对成功回包、槽位推送和入场库存读回。 |
| SC-2 | 非法输入和异稀有度拒绝无扣发。满材料栏在无空位且无兼容堆时回 `04`，同时覆盖扣除腾槽与并入现有堆。SQL action 失败和延迟外键提交失败均验证确认回滚，撤掉故障后同帧重试仅结算一次。 |
| SC-3 | 同物理连接重放已提交同帧时只发当前背包。两条新请求争用同一组材料时仅成功一次。入场投影读回已提交资产。 |
| SC-4 | [A21 实机步骤](user-test.md) 已备。原生右键入口、实际收发帧与结果窗口待验证。 |
| SC-5 | [协议人工区](../../../protocol/game/client-to-server/0x019E.md) 记录 A21、PVF、70、S4A21、v3.3 和本仓证据。收发注册及 catalog 两条身份经源码级专项对账。 |

## 复跑

设置 `PVF_ARCHIVE_PATH` 为现行 dev 档案，再执行完整解决方案构建及以下过滤。原始输出仅保留在工作树忽略目录
`artifacts/a21-issue-417/`。

| 检查 | 命令或过滤 | 结果 |
|---|---|---|
| 解决方案 | `dotnet build Server/86JP.Server.slnx --nologo -m:2` | 0 警告，0 错误 |
| Application.Tests | `MonsterCardCompoundProtocolTests`、`MonsterCardUpgradeProtocolTests`、`CommandHandlerArchitectureTests` | 83 通过，含 #417 的 16 个场景 |
| Protocol.Tests | `OpcodeArchitectureTests`、`GuildItemCompoundWireTests`、`AvatarCompoundCodecTests`、`DungeonOwnerRoutingSourceTests` | 22 通过 |
| Infrastructure.Tests | `PvfEquipmentEnchantContentSourceTests`、`PvfMigrationErrorTests` | 25 通过 |

测试命令形如 `dotnet test <项目.csproj> --no-build --no-restore --filter "FullyQualifiedName~<类名>"`。
行为基线先验证两个合法组合因缺少生产 decoder 而失败。实现后对照生产收发和持久资产验证通过。
旧全仓协议同步脚本在基线已无法解析 `ClientMessageType` 枚举注册。本次专项核对从两个协议枚举读取
`0x0001019E`，复用检查器的收发注册扫描和 catalog 比较，C→S 与 S→C 均一致。

## 待实机

确认普通合成器入口、成功和拒绝窗口、结果并堆、重登资产和真实帧顺序。首轮候选按现行专表采用
70 参考的万分制及物品费用，A21 精确升档率与 `[card bind cost]` 的实际适用入口仍缺证据。
