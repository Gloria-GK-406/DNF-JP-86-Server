---
kind: rks-verification
decision: manual_required
---

# A21 精灵骑士盾牌栏验收（#409）

## 实现与取证边界

范围由 [任务契约](TaskContract.md) 定义。五槽是角色级设置，资格来自职业、当前 PVF 目录、
等级和任务日志。全量保存与盾牌栏移位共用一个写入口，通过现有工作单元写入
`character_knight_shield_deck`，仅存非空槽。选角读取同一张表，无须迁移。

- **ClientStatic。** 五槽发送、回执和收到后的槽位更新已核对。与原生移动共用发送函数。
  [0x0292](../../../protocol/game/client-to-server/0x0292.md)、[0x0013](../../../protocol/game/client-to-server/0x0013.md#a21-盾牌栏移动409)、[NOTI 0x0245](../../../protocol/game/server-to-client/NOTI-0x0245.md)。
- **ContentStatic。** dev PVF `content:0.3.3-dev.1`，SHA-256
  `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。
  服务端采用 `etc/character/knight/shieldwindownewdata.etc` 中的盾牌装备编号、转职和解锁条件。
  上游客户端 PVF `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7` 也有同名脚本。
  两份内容都保留了旧版 `shieldwindowdata.etc`。新旧表的部分盾解锁条件不同，实机步骤 1 可通过
  等级 25 的 `113370008` 核对实际使用的目录。
  dev 的任务盾前置编号 `12735`、`12746`、`12758`、`12759`、`12775`、`12782`、
  `12786`、`12791`、`2631`、`2632` 均未列在 `quest/quest.lst`。服务端按已有完成记录判定，
  无完成记录的项目继续锁定。自动测试为 `113370007` 在隔离库造了任务 `12735` 的完成记录。
- **参照。** ServerS4A21 `1870c858` 的 `KnightShieldHandler`、
  `KnightShieldDataProvider` 与 `KnightShieldService` 可对照三种移动方向、等级和任务条件。
  `Research/third-party-s4a21-v3.3/decompiled` 有相同职责的类。这些参照的应答与外观实现
  不提供独立客户端证据。70 参照 `Research/1995chen-dnf` 未找到对应职业玩法入口。
- **WireCaptured / ClientVerified。** 当前没有本功能交互的原始 A21 双向样本。既有选角记录
  仅支持该批次的历史行为，自动 TCP 测试用于核对本次服务端行为。

## 自动验证结果

使用当前 dev PVF 和任务隔离 SQLite 测试。仓库单元、盾牌栏 TCP、返回选人和移动回归
共 2,355 项通过。

- [盾牌栏 TCP 测试](../../../Server/tests/Dfo.Server.Networking.Tests/Integration/KnightShieldDeckWireTests.cs)
  覆盖全量提交、三种移动、连续提交、重复序号拒绝、非法目标、非法值、重复盾、等级、任务、
  转职、其他职业、清空、重登和换角投影。
- 同一测试用临时触发器拒绝第二个盾牌槽的插入。确认原槽仍全量保留，客户端未收到成功应答。
- [改选转职集成测试](../../../Server/tests/Dfo.Server.Application.Tests/Characters/CareerChangeIntegrationTests.cs)
  覆盖主盾挡住转职变更书、备用盾挡住金币改选，以及清空后改选成功。拒绝时职业、金币、改选次数、
  书券和盾牌均保持原值。步骤 6 的 A21 实机复测待完成。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/86JP.Server.slnx --filter 'Category=Unit|FullyQualifiedName~KnightShieldDeckWireTests|FullyQualifiedName~ReturnToSelection|FullyQualifiedName~MoveItemSpace'
```

## 实机步骤

在指定窗口准备一份隔离验收库、登记的 A21 trace 客户端、一名可编辑盾牌栏的精灵骑士
和同账号的另一职业角色。精灵骑士建议用等级 40 或以上，确认至少三面等级盾已解锁。
可用等级盾包括 `113370008`（25 级）、`113370029`（35 级）、`113370004`（40 级）。
测试前记录五槽初始顺序。

1. 进入城镇打开盾牌栏，把一面已解锁盾放进主盾槽，把另一面放进备用槽。逐步记录实际发送的是
   CMD `0x0292` 还是 CMD `0x0013`，核对盾牌编号和原生窗口显示。
2. 将主盾与备用盾交换，再卸下一面留空。关闭并重开盾牌栏，核对五槽。记录主盾外观是否随窗口配置同步。
   若窗口提供独立的保存动作，也执行并保留其报文。
3. 尝试放入未解锁的盾。客户端若拦住，记录无入站请求。若有请求，核对回执与 SQLite，原五槽应保持。
   若隔离库已有 `12735` 完成记录，可用 `113370007` 核对任务盾资格。
4. 返回选人并选另一职业，再回到精灵骑士，检查离开时的空投影及精灵骑士的原配置。
5. 正常退出客户端后重新登录。核对恢复的槽位与 SQLite 存储一致，保留双向帧、操作标记和必要的窗口截图。
6. **改选转职的装备限制。** 在城镇使用具备改选条件的精灵骑士，脱下副武器，把一个已解锁的盾放入盾牌栏。
   确认转职变更书和金币改选入口均拒绝改选，职业、书券、金币和改选次数保持。清空五槽后，
   重试任一入口，确认在满足其余条件时可以改选。用独立测试角色操作，成功改选会重置技能。

先归档步骤 1–2 的原生入站、应答和通知，再判断是否需要外观投影或其他入口。同步日志须保留
selector，以区分 CMD 与 NOTI。样本归档要求见 [协议证据规则](../../../protocol/evidence.md)。

## 2026-11-30 实机反馈与复测

用户在 Shield409 换角回来后看到装备栏的盾牌图标消失，在盾牌页面再次拖动后恢复。
同一会话的服务端出站日志显示，重新选角发出 NOTI 0x0245 和 USERINFO 子类型 1，拖动后发出
CMD 0x0013 和 NOTI 0x0245。隔离库当时记录主盾 `113370029`，另有两个备用槽。

恢复主盾图标需要 [USERINFO 子类型 1 的装备槽 24](../../../protocol/game/server-to-client/NOTI-0x0002.md#精灵骑士主盾图标409)。
用户在修正版 `9340e5b47` 上确认主盾图标恢复符合预期。本轮日志记录了成功移位、五槽保存回执及
重新选角时 594 字节的 USERINFO 子类型 1。测试库读到主盾 `113370004`，备用槽 2 和 4 分别为
`113370029` 和 `113370008`。空主槽另有自动化覆盖。

用户同时观察到按住左键移动时没有随鼠标移动的盾牌虚影，但拖放有效。A21 静态路径在本地处理目标成功后
调用移位或保存发包函数。当前观测指向盾牌窗口的客户端显示行为，缺少同版原环境对照来确认是否为原生设计。

本节修复用上方命令复跑 2,360 项通过。真实 TCP 用例在旧实现上确认重登时装备条目缺槽 24，
在新实现上核对该槽收到了持久化的主盾编号。编码回归覆盖实体装备优先、空主槽、其他职业和远端角色。
