# A21 公会成员称呼与代表角色交接（#455）

## 范围和验收

- 基线为远端 `main` 的 `d51f0f5b367f137ff3db275be73098bd74918fa8`。[#455](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/455) 正文列出两项缺口，2026-11-30 读取时无评论。[#62](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/62) 的主路径已由 #392 合入。
- 核对现行 A21 菜单、请求、回执和名单读写。称呼须确认会长权限、在线目标、目标所属公会和回读字段。代表角色须验证同账号、同公会、切回、会籍变动、名单刷新及重登。会长权限独立遵循既有会籍和委任规则。
- 只在独立服务端工作树落盘、自动验证并本地提交。共享链接仅用于读取证据。自动验证用夹具数据库、任务日志及动态分配的本机端口。真实客户端、玩家库和发布操作留待另行安排。

## 取证与交付判断

- [0x0329](../../../protocol/game/client-to-server/0x0329.md) 的同账号分组、显式切换、退会前两帧顺序和名单刷新均可从 A21 确认。由会籍领域校验与写入，SQLite 按公会及账号存一个会籍引用，两种名单共用代表选择。无有效显式选择时沿用既有第一行默认。退会沿用现行 `0x0099`，正式服是否额外强制交接仍未知。
- [0x007D](../../../protocol/game/client-to-server/0x007D.md) 已确认请求和会长及目标在线拒绝。当前找不到成功设置后承载称呼的线字段，保留取证结果。现有第二个 DSTR 承载个人备注，行尾 DSTR 在客户端进入代表角色提示。需拿原生接受该动作的服务端样本做差分。
- 代表角色的自动验收以公开 TCP 入口和客户端可读名单为准，覆盖切换、拒绝、发起者及观察者名单、切回、交接后退会、重登和会长权限。独立迁移测试验证既有会籍保持和新建库结构一致。

## 自动验证

| 检查 | 结果 |
|---|---|
| `dotnet build Server/86JP.Server.slnx` | 通过，0 警告及 0 错误 |
| `dotnet test Server/86JP.Server.slnx --no-build --filter Category=Unit` | 2,279 项通过 |
| `dotnet test Tool/DbMigrate.Tests` | 80 项通过，覆盖 55 → 56、旧会籍升级和结构对照 |
| `dotnet test Server/tests/Dfo.Server.Persistence.Tests --filter FullyQualifiedName~GuildDomainTests` | 54 项通过，覆盖现有会长转让与权限 |
| `dotnet test Server/tests/Dfo.Server.Host.Tests --filter FullyQualifiedName~GuildRepresentativeTcpTests` | 隔离双频道线路通过，覆盖拒绝、旧序号、名单、连发交接及重登 |

TCP 测试以 dev PVF 为只读输入。基线同一入口无 `01/0329` 应答，候选返回成功并按新状态投影。测试数据库与进程由宿主夹具创建，使用不同的动态回环端口。

## A21 实机验收

2026-11-30 在运行本任务实现的回环服用 A21 dev `content:0.3.3-dev.1`、`patch:20261114.1` 验收。用户确认 `RepFirst → RepSecond`、回选读回、设回 `RepFirst`，以及退会窗口交接给 `RepThird` 均符合预期。事后以只读连接核对隔离 SQLite。原角色已离会，`RepThird` 是该账号在 `Iris455` 的唯一显式代表，`RepSecond` 与 `RepThird` 保持普通成员职级，`RepLeader` 保持会长权限。外键检查无异常。

该客户端组合未加载帧捕获插件，原生包序以静态与自动 TCP 证据为准。实机结束后两客户端目录均留有退出期故障报告，未定位原因。本轮实机确认覆盖上述公会行为。跨账号、跨公会及陈旧帧拒绝由自动线路覆盖。

## 剩余取证

对 `0x007D`，在可接受该动作的参照环境中，由会长打开在线同会成员的菜单，确认动作可见，按[协议页](../../../protocol/game/client-to-server/0x007D.md)采集非空称呼前后和拒绝对照。成功样本需同时保留原个人备注与新的称呼值，才能确定持久化和名单的范围。
