# 众神之墓首版（#517）

本地候选基于 `origin/main@777c66381`，分支 `task/a21-activity-517`。隔离实机环境已准备，A21 验收待进行。[Issue #517](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/517)

## 证据与选择

- **日服公告。** Nexon 2015-12-09 公告记载暗黑城赫尔墨斯、众神议会厅、塔耳塔洛斯门、50 级、每次一张宙斯的邀请函、可组队、无疲劳、按最高队员等级缩放，以及碎片兑换。[Nexon 更新公告](https://arad.nexon.co.jp/news/update_view.aspx?no=6852)
- **国服同期记录。** 2015 年 9 月体验服的图文实录展示两张选图和公会版的三头犬与克洛诺斯。同期玩法说明记载公会版至少两名同公会玩家、各自扣一张哈迪斯的邀请函、通关碎片多于普通版。检索到的可用实录为图文。[17173 体验服实录](https://dnf.17173.com/content/2015-09-18/20150918215758114_all.shtml?_platform=PC) · [同期玩法与兑换说明](https://www.qianzhan.com/game/detail/382/150922-ad9f75fd.html)
- **ContentStatic。** dev PVF 的 `4112` 和 `4113` 分别绑定独立的五间房、怪物和票据。两张图均要求 50 级、无疲劳，指定难度数值分别是 `0` 和 `2`。赫尔墨斯 `20091` 声明 `[open visible event] 2285`，与议会厅的 `20092` 互为区域移动目标。议会厅和 Kronos WDM 有资源文件，列表缺少对应记录，旧门索引 `107` 已被圆桌骑士公会版占用，厅内两条通道还指向旧编号 `102`。商店 `1252` 的 `10006062` 价格由 PVF 声明为 5 枚 `10006061`。PVF 哈希为 `A97132DD…CFCD2`。
- **ClientStatic / UpstreamStatic。** A21 已有 `0x0024` 城镇切换、`0x000F` 打开选图、`0x0010` 选定副本及普通房间/结算命令。第三方 S4A21 v3.3 的 `KronosActivity`、`EventInfoBodyBuilder`、`KronosNpcBodyBuilder` 和 `KronosNormalProgressService` 分别提供 2285、69、NPC 动态投影和另一版公会前置的参照。其中通关普通版才开启公会版是第三方规则。工作区原有 ServerS4A21 的 `DungeonFile.cs` 确认 `[kronos dungeon]` 解析。台服 70 的 2013-07-04 解出目录未见 Kronos。70 的 `get_candidator_map` 和 `CheckEntrance` 提供显式地图绑定和门方向检查的通用参照。选图、NPC 可见性、客户端实际发包与机关表现均待 A21 实机。[70 结构参照](../../DungeonStructureRules.md)

## 候选规则

| 项目 | 首版 |
| --- | --- |
| 开放 | GM 活动 2285 默认关闭，配置有效期后启用。客户端复用已有活动信息 006C。 |
| 入口 | 暗黑城 NPC 广场赫尔墨斯 → 议会厅 `108/0` → 塔耳塔洛斯门 `108/1`。候选 WDM 采用空闲 `113`，两个副本使用各自的 PVF 房间。 |
| 普通 `4112` | 50 级起，单人或组队，每人扣 `10005947 × 1`，固定难度 `0`。 |
| 公会 `4113` | 至少两人且所有人属于同一公会，每人扣 `10005948 × 1`，固定难度 `2`。可以直接挑战。 |
| 推进与费用 | 每间房清掉阻挡推进的敌人才开放下一间。按进场时最高队员等级缩放战斗怪物，入场和移图均为 0 疲劳。 |
| 奖励 | 克洛诺斯所在房间清场后给当局成员发碎片，普通 3、公会 6。可用 `Kronos__NormalClearFragments` 和 `Kronos__GuildClearFragments` 配置，每项 1–100，开局时冻结。领邮件后可在厅内赫尔墨斯兑换，沿用 PVF 价目。 |
| 首版供票 | 活动开启时，50 级以上角色选角入场或在线跨 06:00，由既有每日补给各发 3 张原票，每角色每游戏日一次。原票按自身期限过期，溢出走既有邮件补给。推荐图补票、外观加成和活动任务留待实机决定。 |

扣票、创建首房沿用共享准入事务。两个副本均要求在活动专用门口用正常选图进入；任一成员未通过时整队拒绝。首领房的有效清场声明与整队发奖同事务提交。提前离开无碎片奖励。客户端原生演出和怪物技能随现有资源加载。

## 赫尔墨斯显隐

广场 `2:4` 的入口赫尔墨斯 `20091` 由服务端放置于 `670,205`。宿主设置 `Kronos__EnableTownNpc=true`，并核对候选议会厅入口和广场无静态重复点位。活动 `2285` 开放时现有 `027F` 投影先撤后显，停用只撤下。厅内 `20092` 保留静态点位和返程菜单。活动关闭期间拒绝从外部进入议会厅，已在厅内的玩家可返程。[显隐协议和验证范围](../../../protocol/game/server-to-client/NOTI-0x027F.md)

2026-12-05 实机点击后、确认前，客户端显示「梅林的魔法研究所」。发送的 `0024` 仍带 PVF 声明的目标 NPC `20092`，但目标是 `103:1`。在同一客户端进程中读到 `20092` 的目的地记录为 `103:1 (1105,255)`，通用传送逻辑将 Y 加 30 后发送。PVF 静态放置则为 `108:0 (760,308)`。服务端坐标纠偏已撤回，后续验收需要确认客户端目的地记录的写入来源。[封包与客户端路径](../../../protocol/game/client-to-server/0x0024.md#a21-区域移动确认框与传送目标2026-12-05)

## 生成测试内容

在服务端仓库根目录执行。以原 dev PVF 为输入，输出路径须为新文件。工具复读六处变更并核对其他文件条目。候选档案停用 dev 中的无活动门槛公会票补给条目，两张票统一由活动派发。

```powershell
$lab517 = Join-Path (Resolve-Path ..) 'activity-517-lab'
New-Item -ItemType Directory -Path $lab517 -Force
$source517 = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
$pvf517 = Join-Path $lab517 'Script-Kronos-dynamic.pvf'
dotnet run --project Tool/PvfKronosEntrancePatch -- $source517 $pvf517
```

测试客户端与服务端用同一份候选 PVF。实机窗口确定后，在 ClientStore 派生独立内容版本与专用通道。以下示例使用当前 dev 基线，版本名可替换为实际未使用的名称。最后一项使用测试服的 LauncherAuth URL。

```powershell
python -m clientstore derive content 0.3.3-dev.1 0.3.3-dev.517 --override "Script.pvf=$pvf517" --mode copy --note '众神之墓入口测试'
python -m clientstore channel set kronos-517 --content 0.3.3-dev.517 --patch 20261114.1 --launcher-local 1.0.0+e518d7f
python -m clientstore client new Client-517-A --channel kronos-517 --profile trace --server http://127.0.0.1:27180/
python -m clientstore client new Client-517-B --channel kronos-517 --profile trace --server http://127.0.0.1:27180/
```

现有隔离 Host 使用旧验收快照派生并迁移的 SQLite，角色为 86 级 `1123`。只监听 `127.0.0.1`，频道 27101、游戏 27111、登录器 27180、GM 27181。启动器走专用 ClientStore 通道，Host 与客户端使用同一份动态入口候选 PVF。活动已启用，凭据与启动脚本位于工作区外层的 `activity-517-lab/live/`。凭据仅保存在本地。

## A21 实机步骤

1. 启动隔离客户端并选择 `1123`，确认各收到 3 张 `10005947`、`10005948`，当天再选角数量不增加。到暗黑城 NPC 广场，确认只有一个赫尔墨斯且有「区域移动」。留在原地，用隔离 GM 停用活动 `2285`，观察赫尔墨斯是否消失，再启用观察是否恢复一个。
2. 单人点区域移动进入议会厅，走到塔耳塔洛斯门。确认选图显示普通、公会两个入口。进入普通版后确认扣一张票、疲劳不变。逐房清怪，击败克洛诺斯，确认结束界面和回城正常。邮箱应只有一份 3 枚碎片。再进一次后中途退出，确认无第二份结算邮件。
3. 用不同公会组合试一次公会版，确认拒绝且未扣票。改为同公会，两人均有票时由队长进公会版。确认双方各扣一票、顺次加载五房、克洛诺斯死亡后各有一份 6 枚碎片且疲劳不变。缺票回归可用已耗完公会票的角色和有票会友同队，确认整队拒绝且会友不扣票。
4. 领取公会版邮件，回议会厅内找赫尔墨斯，用 5 枚碎片换 `10006062`，确认碎片减少 5、物品增加 1。再经赫尔墨斯返回暗黑城，重登核对两类票和奖励。记录入口或选图异常时的 `0x006C`、`0x0024`、`0x000F`、`0x0010` 与客户端画面。

## 自动验证

```powershell
$env:PVF_ARCHIVE_PATH = $pvf517
dotnet test Server/tests/Dfo.Server.Application.Tests --filter FullyQualifiedName~KronosDungeonFlowTests
```

两条隔离 SQLite 流程使用候选 PVF、生产解包与命令分派。覆盖默认关闭、每日供票和去重、重复入场、异公会与缺票、逐房清怪、最高队员等级、返回、收取及兑换。第二封结算邮件模拟写入失败时，首封和首领清场一起回滚，重报首领死亡为两名成员各发一次。客户端渲染、NPC 点击和客户端脚本仍需实机验证。

变基后重新构建服务端及 GM 前端，3007 项单元测试与使用动态入口候选 PVF 的两条活动流程通过。显隐回归覆盖关闭态只撤下、开放态先撤后显、重复刷新和关闭时拒绝外部进入议会厅。隔离 Host 的登录票据、GM 登录、活动启用状态及 PVF 一致性已核对。
