---
kind: rks-verification
decision: pass
target: 03e8a94b582e680dc6df4fb70d056f91cc024056
---

# #405 本地候选验证

结论为本地候选具备进入 A21 实机验证的条件。独立审核见 [change-review.md](../reviews/change-review.md)。

| 条件 | 当前证据 |
|---|---|
| SC-1 普通卡及商城卡 | 真 TCP 使用当前 dev PVF。普通卡激活时保留资产，沿正常回选显示入口。取消后重新激活、商城商品 100902 购买和重复购买拒绝均有断言。 |
| SC-2 原子性与边界 | 断言重名、空名、超长、世界内提交、旧名与位置不符、名单有空位和旧序号重放。双账号争同名只有一个成功。故障注入让扣卡写入失败，断言旧名、卡片和历史均回滚，重连后可正常再提交。 |
| SC-3 持久化与身份 | 重登仍选中同一角色 ID。好友关系及公会成员读取新名称。队伍窗口、好友和公会界面的实际显示留到双端测试。 |
| SC-4 取证和人测 | [0x01FE](../../../../protocol/game/client-to-server/0x01FE.md)、[0x0087](../../../../protocol/game/client-to-server/0x0087.md)、[角色名单](../../../../protocol/game/server-to-client/NOTI-0x0002.md) 已记录静态与实现边界。后续操作见 [user-test.md](../user-test.md)。 |

开发挂载 PVF 的 SHA-256 为 `a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`。以下筛选回归共 2,402 项通过，0 失败，0 跳过。迁移项目完整套件 75 项通过。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/86JP.Server.slnx --filter 'Category=Unit|FullyQualifiedName~CharacterRenameWireTests|FullyQualifiedName~CharacterLifecycleServiceTests|FullyQualifiedName~CeraShop|FullyQualifiedName~CharacterRenameMigrationTests' -m:2
dotnet test Tool/DbMigrate.Tests
```

A21 实机待确认普通卡真实入口、取消、成功或拒绝提示、普通卡与商城卡的自动回选帧序、婚姻申请期拦截和双端身份显示。

## 2026-11-29 普通卡界面复验

本轮结论为 `manual_required`。旧版实机确认使用普通卡后仍停在城镇。手动回选显示运营
强制更名界面，成功提交后原角色的名字变更、卡数从两张降为一张。服务端的隔离数据库与操作观察一致。

将普通卡名单预期改为 `01 01` 后，原实现的真实 TCP 测试失败并报告实际 `01 00`。
修正名单编码后，三个 `CharacterRenameWireTests` 和十六个筛选出的角色名单及回选协议测试均通过，
没有跳过。普通卡与商城卡分别验证自己的资产结算。

修正后的原生对话框待用户复验。普通卡确认后自动回选仍缺 A21 触发帧证据。本轮测试服继续运行
用户已连接的旧构建。

## 确认使用即扣卡

本轮结论为 `manual_required`。更改测试预期后，旧构建激活成功仍留下三张卡，预期为两张。
实现修正后，四项更名 TCP 用例覆盖激活即扣一张、背包刷新、重复使用、重名及超长拒绝、
最后一张卡扣空后跨重连提交、旧序号重放及注入扣卡故障后的完整回滚。商城扣费、并发争名和身份关系也通过。
筛选回归 2,409 项通过。76 项数据库迁移测试通过，包含 v51 未扣费标记被移除且既有角色名和历史保留。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/86JP.Server.slnx --filter 'Category=Unit|FullyQualifiedName~CharacterRenameWireTests|FullyQualifiedName~CharacterLifecycleServiceTests|FullyQualifiedName~CeraShop|FullyQualifiedName~ReturnToSelection' -m:2
dotnet test Tool/DbMigrate.Tests
```

扫描分支 `task/a21-protocol-static-followup @ b848ce638` 复核 `0x01FE` 的背包位置和
成功回调，自动回选仍列为取证项。现有客户端主动发 `0x0007` 的 `0x035E` 路径属于王者战换代表。
待实机确认普通卡的库存刷新、更名卡界面及自动回选的触发和帧序。复验按 [用户步骤](../user-test.md) 执行。

## 服务端主动回选候选

本轮结论为 `manual_required`。旧构建在成功回执与库存刷新后没有下发 `0x0007`。
候选真实 TCP 测试确认，无客户端回选请求时，服务端依次下发 `0x01FE` 成功、库存 `0x000E`、
`0x0007` 成功与含待更名标志的名单，并允许直接在选角提交新名。失败用卡、普通手动回选和
商城卡路径均有回归覆盖。更名与回选筛选回归 105 项通过。

隔离实机候选使用旧测试库的一致性副本，迁移至 v52。A21 复验结果见下节。

## 2026-11-29 实机验收结果

普通卡成功路径通过。用户在 `30d03a0bc` 确认使用后自动回到角色选择页，显示更名卡说明，提交合法新名并再次进城后少一张卡。只读核对隔离库，同一角色 ID 36 由 `12223` 变为 `22331`，普通卡 1 → 0，`20:05:20 +08:00` 写入一笔旧名历史，待更名标记已清除。

商城卡购买、改名和再次购买的间隔提示通过。购买日志记下商品 `100902` 与扣费后余额 11,200。隔离库核对角色 ID 37 由 `Mall405` 改为 `1221`，卡片余额为零，旧名保留标志已写入，点券仍为 11,200。用户看到 89 天提示，与 90 天窗口内的剩余整天数一致。再次购买的服务端拒绝已有 TCP 用例。

待实机确认的范围包括取消、重名／超长提示、断线重登、好友／公会／队伍双端显示、商城购买后的自动回选及到期再购。双向原始帧未归档。见 [实机记录](../user-test.md#2026-11-29-商城卡购买及改名实机通过)。

## PR 前整合验证

在主干 `20673b082` 上重跑 Release 筛选回归，2,516 项通过，包含 78 项迁移测试。主干数据库从 v53 升至 v54，新增两张更名表。变基前的实机记录继续指向当时运行的构建和隔离数据库。生产项目引用检查通过。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/86JP.Server.slnx -c Release --filter 'Category=Unit|FullyQualifiedName~CharacterRenameWireTests|FullyQualifiedName~ReturnToSelection|FullyQualifiedName~CeraShop|FullyQualifiedName~DbMigrate.Tests|FullyQualifiedName~CareerChange|FullyQualifiedName~NpcFavor' -m:2
python -B Tool/ProjectReferences/check.py
```

## PR #435 架构审核整改

将更名名称校验、商城等级与冷却窗口、旧名保留窗口和卡片资格委托给角色更名规则服务。领域服务读取角色、历史和库存事实，并负责事务内扣卡及状态写入。手动回选和普通卡激活各自显式安排工作单元、会话清理、失败处理与发包，只共用清理和名单投影步骤。

整改后的 Release 筛选回归 2,456 项通过，包括四项更名 TCP 测试、回选失败投递、命令注册和重放守护。生产项目引用检查通过。
