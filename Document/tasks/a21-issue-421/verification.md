---
kind: rks-verification
decision: manual_required
---

# #421 候选验证

候选已接入配偶定位与传送。离婚和旁观简况当前只有静态证据与补证步骤。两项未开放。验收边界见 [TaskContract](TaskContract.md)，实机操作见 [双端验收](user-test.md)。

## 自动验证

| 检查 | 结果 |
|---|---|
| `dotnet build Server/86JP.Server.slnx` | 通过，零警告和错误 |
| Application 定向回归 | 63 项通过。真实命令分发及隔离 SQLite 验证同区与跨区、关系及场景拒绝、并发确认与同帧重放、配偶重连、位置写失败时回滚扣券。有钥匙和零钥匙的背包均可传送，两例都只扣一张券 |
| Protocol 定向回归 | 66 项通过，覆盖既有婚姻切片与通用传送 codec |
| Host 协议注册审计 | 4 项通过，核对正常生产组合的 opcode 注册 |
| Networking 真实 TCP | 1 项通过。探测两枚空闲端口，未选角的客户端收到正确宽度的不可用回复且连接继续可用 |
| 匹配 dev PVF | 1 项通过。读取票券用途、可用场景及冷却，并经商店定价入口读到五把神秘钥匙的兑换价 |
| #421 协议文档对账 | C2S 03FB/03FC、S2C CMD 03FB 的注册、catalog 与页面链接一致 |

可用 `dotnet test <项目目录> --no-build --filter <筛选> --verbosity minimal` 复跑：

- Application：`MarriageTravelTests`、`GameplayWriteEntryTableTests`、`MarriageConsumableProtectionTests`、`TeleportConsumableTests`、`MarriageArchitectureTests`、`MarriageProtocolRegistrationTests`。
- Protocol：`Marriage`、`TeleportCodecTests`。Host：`OpcodeArchitectureTests`。Networking：`MarriageProposalIntegrationTests`。
- Infrastructure：在进程内将 `PVF_ARCHIVE_PATH` 指向匹配 dev 档案，筛选 `Spouse_travel_ticket_has_native_use_rules_and_a_separate_shop_price`。

额外运行的跨任务检查保留三处已有落差。状态普查报告基线中的 `EquipmentCompoundDomainService.MaterialSpaces` 和 `PlayerTradeDomainService.active`，本次的确认状态已列入写入校验。旧协议对账脚本在基线已有大量解析错误，目前无法解析现用的枚举式 decoder 注册。另一个不涉及传送的批量任务券测试期望最高 84 级，所用 dev PVF 读出 86 级。上述问题均在本次功能范围之外。

## PR 前复核

基于主干 `e0892dae0` 重新构建 Release，零警告和错误。`Category=Unit` 共 2,274 项通过。额外定向回归覆盖配偶传送、转职相关的角色技能、物品判定、协议编解码、Host 注册和匹配 PVF 的商店价格。传送规则读取归入婚姻规则服务，跨区通知沿用现有队伍及城镇投影入口，保留已实测的场景与扣量逻辑。

全量写入口表另报 `IPartyHellInterestDomainService.Add/Read/Reset` 未分类。在同一主干提交的隔离源码副本中复跑同一断言，重现全部三条报告。#421 新增的预检及确认入口均已分类。

## 实机验证

2026-11-30 用户通过 A21 双端观察到正常传送与不可用提示。验收库对比初始备份确认零钥匙角色的守护券由 12 张减至 11 张。环境、持久化结果与仍待逐项复测的场景见 [双端实机结果](user-test.md#2026-11-30-实机结果)。

离婚需补双方费用、共享资产及在线／离线投影。旁观简况需补身份字段、可见范围和刷新时机。
