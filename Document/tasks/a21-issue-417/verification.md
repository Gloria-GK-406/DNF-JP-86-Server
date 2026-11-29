---
kind: rks-verification
decision: manual_required
---

# #417 本地验证

本地自动验证通过，普通成功路径已通过 A21 用户验收。自动验证读取 dev 的 `Script.pvf`，
使用任务工作树内的隔离 SQLite 测试库，由生产入口解码并经命令总线结算。用户在专用 Host 和独立夹具上完成实测。

| 条件 | 结果 |
|---|---|
| SC-1 | 两组现行 PVF 素材走实际请求入口。受控抽样得到同档 `3619` 和升一档 `3604`，各消耗一件合成器和两张卡，金币不变。比对成功回包、槽位推送和入场库存读回。 |
| SC-2 | 非法输入和异稀有度拒绝无扣发。满材料栏在无空位且无兼容堆时回 `04`，同时覆盖扣除腾槽与并入现有堆。SQL action 失败和延迟外键提交失败均验证确认回滚，撤掉故障后同帧重试仅结算一次。 |
| SC-3 | 同物理连接重放已提交同帧时只发当前背包。两条新请求争用同一组材料时仅成功一次。入场投影读回已提交资产。 |
| SC-4 | [A21 实机记录](user-test.md) 确认白卡与蓝卡合成结果，切换角色后切回仍保留。失败界面与完整双向帧待补证。 |
| SC-5 | [协议人工区](../../../protocol/game/client-to-server/0x019E.md) 记录 A21、PVF、70、S4A21、v3.3 和本仓证据。收发注册及 catalog 两条身份经源码级专项对账。 |

## 复跑

变基到 `origin/main` 的 `38c407fb8` 后，以现行 dev `Script.pvf` 重新执行 Release 构建及以下过滤。
与 A21 实测版对照，变基前后 Server 的变更内容一致。原始输出在工作树忽略目录 `artifacts/a21-issue-417/`。

| 检查 | 命令或过滤 | 结果 |
|---|---|---|
| 解决方案 | `dotnet build Server/86JP.Server.slnx -c Release --nologo -m:2` | 0 警告，0 错误 |
| Application.Tests | `MonsterCardCompoundProtocolTests`、`MonsterCardUpgradeProtocolTests`、`CommandHandlerArchitectureTests` | 83 通过，含 #417 的 16 个场景 |
| Protocol.Tests | `OpcodeArchitectureTests`、`GuildItemCompoundWireTests`、`AvatarCompoundCodecTests`、`DungeonOwnerRoutingSourceTests` | 22 通过 |
| Infrastructure.Tests | `PvfEquipmentEnchantContentSourceTests`、`PvfMigrationErrorTests` | 25 通过 |

测试命令形如 `dotnet test <项目.csproj> -c Release --no-build --no-restore --filter "FullyQualifiedName~<类名>"`。
行为基线先验证两个合法组合因缺少生产 decoder 而失败。实现后对照生产收发和持久资产验证通过。
旧全仓协议同步脚本在基线已无法解析 `ClientMessageType` 枚举注册。本次专项核对从两个协议枚举读取
`0x0001019E`，复用检查器的收发注册扫描和 catalog 比较，C→S 与 S→C 均一致。

## 待补证

原生拒绝窗口、结果并堆、退出客户端冷重登和真实帧顺序尚未实机确认。现行专表采用
70 参考的万分制及物品费用，A21 原服精确升档率和 `[card bind cost]` 的适用入口仍待补证。
