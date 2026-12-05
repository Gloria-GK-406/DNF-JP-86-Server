# 哥特萝莉派对首版（#524）

本地分支 `task/a21-activity-524`，基线 `origin/main@f279432db`。属于 #547 第 61 项。[Issue #524](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/524)

## 依据

- **日服公告和同期玩家实录。** 2014 年 11 月 19 日公告记载等级 50–85、每小时起始 10 分钟、每日三次、单人或组队。原期从赛丽亚转活动频道，再找哥特枪手进场。六阶段从寻找异装哥布林开始，经过元素精灵、破石、深渊怪和 APC，最终挑战双首领。同期日服玩家附图记录了先打四色精灵的原因，以及双首领裂隙和恢复表现。[Nexon 更新公告](https://arad.nexon.co.jp/news/update_view.aspx?no=5597) · [日服同期实录](https://filgene.blog81.fc2.com/blog-entry-218.html)
- **国服同期实录。** 2015 年版本从赛丽亚区域移动、找黑猫琉璃，整点及半点开放。实录同样记录哥布林目标、精灵回血、破石和双首领，活动材料用于兑换。采用 dev PVF 的国服入口资源和材料，开放节奏采用日服公告。[国服入口记录](https://www.962.net/wz/126497.html) · [国服玩家实录](https://jingyan.baidu.com/article/4853e1e577906a1909f7269b.html)
- **ContentStatic，dev `A97132DD…CFCD2`。** 副本 `3706` 绑定 `25543–25548`，最低 50 级、最多四人、指定难度 `2`、无疲劳、禁练习。旧 `[schedule]` 关联 `2256`，带 2015 年日期。暗黑城 `2/65` 有黑猫 `20079`，关卡选图资源存在，旧入口索引 `104` 缺注册，且另一个活动也引用此索引。黑猫的商店 `1242` 旧 owner 为 `20028`。材料 `10005031`，第一项兑换 `10005032` 的 PVF 价格是三枚材料。第 1–5 房都有推进物件 `55005`，第 5 房另有四个客户端 APC 生成器 `55015`。
- **ClientStatic。** 复用城镇变更 `0x0024`、选图 `0x000F/0x0010`、移图 `0x002D` 和现有击杀、结算、邮件、商店命令。客户端脚本含 `[PARTY MOVE MAP] 1`。活动和次数复用 [006C](../../../protocol/game/server-to-client/NOTI-0x006C.md)、[033F](../../../protocol/game/server-to-client/NOTI-0x033F.md) 及 [0227](../../../protocol/game/server-to-client/NOTI-0x0227.md)。原 A21 的活动菜单、跨频道流程、特殊活动包及推进演出待抓包。
- **参照。** ServerS4A21 的 `SpecialDungeonEntryLimitDefaults` 和 SQLite 初始化记录 `3706` 每角色三次。其 `PacketTypesA21.cs` 将 `GOTHLOLI_EVENT_UPDATE` 命名为 `0x047D`，当前参照目录仅找到 enum，载荷和触发未确认。台服 70 本地解出内容未见同活动。70 可复用的结构参照是显式房间候选及门方向检查。[地下城结构规则](../../DungeonStructureRules.md)

## 首版规则

| 项目 | 候选 |
| --- | --- |
| 活动开关 | GM 托管活动 `2256` 默认关闭。启用后按 UTC+8 每小时前 10 分钟准入。季节内 `033F` 负责活动选图可见状态，具体分钟窗口由服务端准入判断。入场后可以打完。 |
| 玩家入口 | 暗黑城 NPC 广场 `2/4`，莱诺右侧的黑猫琉璃提供「区域移动」和兑换。选「区域移动」进入大厅 `2/65` 的赛丽亚处，向右打开选图 `114`。点击赛丽亚的「区域移动」可回莱诺处。活动关闭时隐藏黑猫并拒绝兑换。 |
| 准入 | 等级 50 至当前游戏上限，单人或最多四人，难度 `2`。不扣票和疲劳。每角色每游戏日三次，随服务器日切刷新。入场成功才扣次数，中途退出也消耗已用次数。 |
| 房间 1–3 | 打倒异装首领时清除剩余普通哥布林。元素房保留原精灵行为，服务器要求五只都被击败，建议先打四色精灵。岩石是必须处理的目标。 |
| 房间 4–6 | 四只深渊怪 → 四个固定 APC → 双首领。候选将原先随机的客户端 APC 生成器改为四个服务端可跟踪的现有 APC。普通怪按最高队员等级，APC 采用 PVF 各自等级。房间清完才准向前。 |
| 通关奖励 | 两名首领都击败后，每名在局成员收到 `10005031 × 3`。从邮箱收取后可到黑猫兑换。保留正常通关界面和回城。 |
| 测试参数 | `GothicParty__OpeningMinutes` 范围 1–60，默认 10。配置 60 可随时演练。`GothicParty__ClearHearts` 范围 1–100，默认 3，开局时冻结。 |

扣次数与开局共用准入事务，结算邮件与最后一次有效击杀共用事务。两边沿用当前玩法执行器和持久化。历史版本的外观奖励加成、原生进场菜单、特殊包、随机 APC 和历史发奖分布留待实机进一步核定。

## 准备隔离环境

在服务端仓库根目录生成新 PVF，工具读回九处改动并核对其余文件索引。输入使用 `content:0.3.3-dev.1`，输出路径必须尚未存在。客户端和测试服务要使用同一候选 PVF。

```powershell
$lab = Join-Path (Resolve-Path ..) 'activity-524-lab'
New-Item -ItemType Directory -Path $lab -Force
$source = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
$pvf = Join-Path $lab ('Script-GothicParty-' + [guid]::NewGuid().ToString('N') + '.pvf')
dotnet run --project Tool/PvfGothicPartyEntrancePatch -- $source $pvf
$env:PVF_ARCHIVE_PATH = $pvf
dotnet test Server/tests/Dfo.Server.Application.Tests --filter FullyQualifiedName~GothicPartyFlowTests
```

本次自动验证使用任务工作区的 `activity-524-lab/Script-GothicParty-NoLeftExit.pvf`，SHA-256 为 `2B1D4D6B82A44F53C8389760F393F655BAB2265EA0BCF423A08295CB824C0780`。回归对应的实机隔离客户端登记为 `content:0.3.3-a21-524.5`。

实机窗口由用户另行安排。用 ClientStore 派生专用内容和通道，在 ClientStore 根目录运行下列命令，可沿用前一步的 `$pvf`。版本、通道和客户端名须使用空闲名称。[ClientStore 说明](E:/Project/DNF/ClientStore/README.md)

```powershell
python -m clientstore derive content 0.3.3-dev.1 0.3.3-a21-524.1 --override "Script.pvf=$pvf" --mode copy --note '哥特萝莉派对实机'
python -m clientstore channel set gothic-party-524 --content 0.3.3-a21-524.1 --patch 20261114.1 --launcher-local 1.0.0+e518d7f
python -m clientstore client new Client-524-A --channel gothic-party-524 --profile trace --server http://127.0.0.1:52480/
python -m clientstore client new Client-524-B --channel gothic-party-524 --profile trace --server http://127.0.0.1:52480/
```

测试服务使用独立 `Database__Path` 和 `PVF_ARCHIVE_PATH=$pvf`。启用 `Networking__Enabled`，设 `Channel__UseScriptCatalog=false`、`Networking__ChannelPort=52401`、`Networking__UdpDiscoveryEnabled=false`。将 `Channel__Channels__0__Port` 和 `Networking__GamePorts__0` 分别设为 52411（仅保留频道 11）。LauncherAuth 独立监听 52480，公开频道为 52401，GM 后台独立监听 52481。首次实机可设 `GothicParty__OpeningMinutes=60` 便于复现，测试时段边界时恢复为 10。[Gate 配置](../../GateApi.md)

## 已准备的 1123 实机环境

- 新版使用[测试启动器](E:/Project/DNF/isolated-labs/a21-524/Client-524-NoLeftExit/DfoLauncherLocal.exe)和专用 trace 客户端。玩家和 GM 的登录信息保存在任务工作区 `activity-524-lab/live/test-login.md`。
- 本机 GM 地址为 `http://127.0.0.1:52481/gm/`。实机用 GM 活动 2256 控制开关，测试服采用全天可进的时段参数。1123 来自原独立快照，角色 86 级，备份 API 复制并迁移到 schema 64，副本核对了 235 个资产槽。
- A21 使用主线 `0x027F` 投影黑猫。候选 PVF 用静态赛丽亚替换大厅原静态黑猫。切区、回城、选角和托管状态变化都可按当前状态刷新广场的黑猫，开放时先撤再加，关闭时只撤。交易同样检查活动和广场位置。

## 实机入口复测和修订

**WireCaptured。** 客户端 `.2` 将广场右侧入口扩大到 `X 1300–1340，Y 170–340`。实机移动 `0x0023` 上报 `(1339, 266)`、`(1339, 204)` 和 `(1339, 172)`，这些点都在范围内，服务端未收到进入 `2/65` 的切区请求。用户确认 2015 年活动说明页是点击活动图标打开的。

**CurrentImplementation。** `.3` 复用圆桌已实机走通的 NPC 区域移动机制。黑猫琉璃 `20079` 在广场莱诺右侧 `(1245, 145)` 随 2256 显隐。保留原来的 `[move town] 20078`，在 `2/65` 静态放置目的地赛丽亚 `20078`，再将赛丽亚的返回菜单指向广场莱诺 `444`。广场回到原来的地图连接。服务端回归覆盖候选 PVF 点位、切区、显隐和副本。实机已显示黑猫和「区域移动」菜单，点击后没有进入 `2/65`，服务端没有记录到进入大厅的切区或拒绝。已确认的失效范围是广场到大厅。[圆桌实机记录](../../../protocol/game/server-to-client/NOTI-0x027F.md)

## 传送失败后的对照

隔离诊断曾尝试在选角阶段让服务端直接使用 `2/65`。客户端仍从默认赛丽亚房间 `(474, 234)` 起步，原生出口发出到 `2/2` 的请求。诊断改动保留在隔离宿主的构建产物中。正式验收是从广场点击黑猫「区域移动」，由 A21 请求进入对应区域。

同一位置的静态黑猫对照也未能传送，仍使用同一个 NPC 脚本和目的地。对照实例使用独立 SQLite 快照和本机游戏端口 52413。

**ClientStatic / CurrentImplementation。** 众神之墓 #517 的实机封包和客户端内存表明，区域移动按 `[move town]` 参数在 `region/minimap/arad.mm` 中解析到达镇、区域及坐标。`.3` 虽在大厅摆了赛丽亚 `20078`，这张表没有该 NPC 记录，也没有 `2:65`。`.4` 增加 `2:65` 并登记 `20078 (510, 240)`，按客户端确认时加 30 的规则，预期到大厅 `(510, 270)`。返程目标莱诺 `444` 已在 `2:4` 登记，预期回到 `(1170, 175)`。黑猫继续使用活动显隐。自动回归复读两条目的地并检查大厅落点能行走。在确认框选择「确认」后传送。[区域移动协议记录](../../../protocol/game/client-to-server/0x0024.md)

**ClientVerified（`.4`）。** 实机从黑猫传送到 `2:65 (510, 270)`，进入并通关 `3706`，再从赛丽亚传回 `2:4 (1170, 175)`。实机还发现大厅左侧步行出口把角色送到广场 `(0, 0)`。`.5` 从 `map/zombi/gothloli.map` 删除该步行出口，仅保留右侧选图；返回广场经赛丽亚的区域移动。自动回归检查大厅唯一的步行触发是右侧本地选图。

## A21 实机顺序

1. 用 1123 或两名 50 级以上角色。到暗黑城 NPC 广场找莱诺。活动关闭时检查右侧无黑猫，留在原地启用 GM 活动 2256 后应只出现一个黑猫。停用后应消失，重新启用后点击黑猫的「区域移动」，在传送确认框点「确认」。到达大厅后先向左走到边缘，确认仍在大厅，再点击赛丽亚的「区域移动」检查返程，再次进厅并向右打开地下城选图。使用默认时段时，在整点后的 10 分钟内进入。
2. 单人进难度 `2`。记录入场后的剩余次数和疲劳。首房直接打异装首领，确认其他哥布林倒地。次房先打四色精灵再打异装精灵。第三房破石。每房清完观察倒计时、切图和是否需要走门，记录首个异常房间及对应客户端日志。
3. 打完四只深渊怪及四个 APC。终房先打倒一名首领，确认这时无邮件。击败第二名后通关，正常回城收取三枚少女心，在广场黑猫处换一件 `10005032`。重登核对剩余次数和已兑换物品。
4. 两人同进，核对分别扣一次并各有一封通关邮件。用任一角色先花完三次，再尝试组队入场，有次数的队员不能被扣费。另一次进场后直接离开，确认扣一次且无通关材料。跨日后重新打开选图再检查三次余额。

如入口、跨房或结算异常，保留画面和 `0x0024`、`0x000F`、`0x0010`、`0x002D`、`0x0027`、`0x002E` 日志。首版的地图编号接线、客户端推进物件触发、精灵回血和双首领技能仍需用真实 A21 确认。

## 自动验证结果

- 候选 PVF 下，单人和双人两条实际命令分派流程通过。覆盖默认关闭、时段临界点、难度、队员等级和次数拒绝、重复入场、六房阻挡与推进、双首领、重复死亡报告、回城、邮件索取、兑换和跨日。双人最后一击模拟第二封邮件落库失败，两封邮件及最后一击全部回滚，重报后每人各一封。
- 服务端解决方案构建零警告、零错误。候选 PVF 四条活动回归通过，覆盖客户端来回传送登记、广场显隐帧、关闭或在厅内时拒绝兑换、单人六房和双人奖励回滚。
- 隔离宿主以候选 PVF 和 1123 的 SQLite 副本监听本机频道 52401、游戏 52411、LauncherAuth 52480、GM 52481。验证了玩家登录、GM 登录、启用和停用 2256。可在开关活动时观察黑猫显隐。日志与候选 PVF 保留在任务工作区的 `activity-524-lab/`。
