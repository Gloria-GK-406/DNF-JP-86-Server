# 圆桌骑士活动首版（#512）

首版已完成隔离 A21 的梅林入口、公会竞技场单人通关与兰斯洛特召集验收。完整组队路线和其余关卡由自动回归覆盖，实机步骤见下文。[Issue #512](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/512)

三国候选 #506 与圆桌独立运行。两个分支都接入了顺序副本查询，后续集成时共用该协议切片，按组号分发。

## 玩家路线

在隔离服的 GM「托管活动」中配置「圆桌骑士」（ID `10001`，类型 `round-table-dungeons`）的开始、结束时间后启用。活动默认关闭。有效期内可开新局，已经入场的队伍可以完成结算。

| 路线 | 副本顺序 | 入场资格 | 每位玩家的通关印章 |
| --- | --- | --- | --- |
| 普通 | 古代骑士竞技场 `4127` → 圣城卡美洛 `4128` | 1–4 人，50 级以上 | 2、2 |
| 公会 | 古代骑士竞技场 `4124` → 圣城卡美洛 `4125` → 卡姆兰之役 `4126` | 2–4 人，50 级以上且全员同公会 | 4、4、6 |

两线从同频道的圆桌大厅 `103:1` 开选图。使用普通难度，每位成员每张图每天可进一次，基础疲劳在入场时一次扣 8 点，进房时至少要有 8 点，无门票。怪物等级按入场队伍最高等级设置。放弃会消耗已记账的入场次数。后续关要求全队当天完成同线路前一关。游戏日沿用服务端每日重置配置，默认北京时间 06:00。跨重置完成旧局时可以领取奖品，当局通关进度归入场日。

隔离服可设 `RoundTable__AllowSoloGuildRoute=true`，单人可选公会路线三张图。多人入场依旧检查同公会，活动开放、引导任务、前置通关、疲劳和每日次数继续适用。出厂默认采用表中的公会组队规则。

卡姆兰中厅的首领门要求先打倒两侧房间的堕天使佣兵，再回中厅打莫德雷德。卡美洛在现有迷宫保有可选的兔子宝库。首版的印章由首领房清场发邮件，宝库稀有装备留待独立验证。

印章 `490002898` 可在大厅亚瑟王 `20166` 的商店 `1295` 消费。最短兑换是用 1 枚购买绯红生命药剂 `490002900`。圆桌副本过滤 PVF 的首领印章掉落，统一由邮件结算。邮件、通关标记和最后一次击杀在同一事务完成。保留通用战绩与回城流程。公会路线独立于常驻公会副本的净化及贡献。可用 `RoundTable__NormalSeals`、`RoundTable__GuildSeals` 和 `RoundTable__CamlannSeals` 覆盖首版数量，值须依次递增且在 1–999 范围内。

逐人检查分线进度、卡姆兰双翼锁、邮件发放、印章数量和入口回退是当前服务端选择。国服当期说明允许由已通关的队长带队，首版采用逐人检查。

## 证据与入口

- 2016 年日服公告确认梅林引导和研究所流程、两条路线、50 级、每日一次、入场 8 疲劳和首领印章交易。2016 年国服西海岸截图及当期攻略也记录五张图和逐关开放。2017 年国际服同类活动采用每日两次和 5 疲劳。[日服活动页](https://arad.nexon.co.jp/news/notice_view.aspx?no=7696) · [Nexon 当期发布稿](https://www.4gamer.net/games/030/G003013/20161026072/) · [国服攻略](https://dj.sina.com.cn/article/fxwevww1665706.shtml) · [国服体验服截图](https://dnf.17173.com/content/09142016/091533787_1.shtml) · [国际服活动页](https://www.dfoneople.com/news/events/766/The-Legend-of-Camelot)
- **ContentStatic，Confirmed。** dev `Script.pvf` SHA-256 为 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。DGN `4124–4128` 声明基准等级 50、难度 0、禁止练习、按角色等级替换怪物等级、入场疲劳 8。`etc/dungeonetc/dungeonincountinfo.etc` 为五张图各列一次。圆桌城镇 `103` 的研究所到达区是 `0`、大厅选图口是 `1`，挂 WDM `107`。WDM `106` 同时列出普通及公会 DGN，WDM `107` 还列了另一活动的 `4113`。首版按实际 DGN 身份限制入场范围。
- **ContentStatic，High。** dev 的 `map/common/(r)gate_seria.map` 在赛丽亚房放置梅林 `20158`，朝左、坐标 `582,160`。`npc/chn_mage_seria.npc` 声明了可见活动 `10001` 和前往 `20159` 的传送，但 dev 的 `npc/npc.lst` 缺 `20158` 索引。研究所地图含带返程的梅林 `20159`，大厅含亚瑟王 `20166`。参照客户端 PVF 有 `20158`，城镇表缺 `103`。现行隔离服使用登录落点 `ChannelEntry__DefaultTownId=103`，从研究所进入大厅。
- **ContentStatic，Confirmed。** 卡姆兰的 `25622` 和 `25624` 各有一名堕天使佣兵（`110274`、`110273`），终战房 `25626` 有莫德雷德 `110282`。普通和公会卡美洛的支路分别有兔子房 `25637`、`25619`。首版双翼锁是基于现有房间和守将的候选设计。
- **70Reference。** 台服 70 归档 `Script.20130704.pvf` 的副本索引未见本活动。70 的通用显式房间入口相容性由 `CMap::CheckEntrance` 处理。ServerS4A21 的 `DungeonEntryLimitService` 列出圆桌五张图的角色级每日一次。第三方 S4A21 v3.3 的 `CamelotNormalProgressService` 提供普通序列 106 的前置与投影对照。[70 地图结构取证](../../DungeonStructureRules.md)
- **ClientStatic／CurrentImplementation。** 复用城镇、选图、战斗、回城、邮件和 NPC 商店已有路径。PVF 的连续组是普通 `106`、公会 `109`，其中公会连续组号与选图 WDM 号不同。协议线索和映射见 [顺序查询](../../../protocol/game/client-to-server/0x035D.md)、[进度投影](../../../protocol/game/server-to-client/NOTI-0x025B.md) 和 [剩余次数](../../../protocol/game/server-to-client/NOTI-0x0227.md)。

### 入口梅林显隐

入口梅林 `20158` 由 PVF 在暗黑城赛丽亚房 `2:0` 放置，朝左，坐标 `582,160`。配套 PVF 恢复 NPC 索引并保留 `[open visible event] 10001`。服务端在活动开放时下发 `0x006C` 的活动 `10001` 条目，圆桌采用这一条静态放置路径。曾在同一 PVF 叠加动态放置时实机出现两只梅林。单用原生放置时在线启停对实体和菜单的影响待复测。研究所梅林 `20159` 保留返程菜单，入场与兑换继续由服务端校验。[城镇活动 NPC 显隐规范](../../TownEventNpcVisibility.md) · [NOTI 0x027F 实机记录](../../../protocol/game/server-to-client/NOTI-0x027F.md)

**隔离动态候选。** 静态版实机在活动停用时仍能看到入口梅林并点传送，服务端拒绝进入研究所。要验证在线撤下，用 `PvfRoundTableNpcPatch <已补任务的PVF> <新PVF> --dynamic-entrance` 删除 `map/common/(r)gate_seria.map` 中唯一的 `20158` 放置。NPC 索引、任务、传送菜单和研究所返程均保留。客户端和 Host 都使用新 PVF，Host 显式启用 `RoundTable__EnableTownNpc=true`，由活动 `10001` 控制 `2:0` 的动态点位。若区域或任一赛丽亚房地图变体仍声明静态梅林，服务端跳过动态投影。

带动态候选 PVF 运行 `RoundTableNpcWireTests` 时设置 `DFO_TEST_ROUND_TABLE_DYNAMIC=1`。实机先在停用时进房，确认无梅林。留在原地启用、停用、重开，分别检查一个、无、一个梅林。再完成引导走到研究所并停用，检查仍可用研究所梅林返程。

A21 实机已观察到停用时房内无梅林，原地开启后出现梅林。初次在线开启时任务列表没有刷新。重新选角后，`Round512A` 从梅林接取并交付 `8569`，成功传送至研究所并进入大厅。开启圆桌任务时，活动变更投影现在同时发送 [NOTI 0x0015 可接任务列表](../../../protocol/game/server-to-client/NOTI-0x0015.md)。回归核对全程无需重登，关闭时移除引导候选，开启和重开时下发引导候选。

### 任务与召集奖励

日服当期从 50 级的梅林引导《来自异世界的请求》进入研究所，亚瑟王随后提供 8 个召集任务。dev 与上游参照都保有 `n_quest/event/chn_20160927_knightdungeon/` 下的 9 份脚本，均未在任务索引登记。候选 PVF 以召集任务要求的 `8569` 登记引导，以空闲的 `8570–8577` 登记召集任务。原脚本的接取 NPC、等级、完成条件、击杀计数和 NPC 可见性声明保留。候选按普通支线投影到 NPC 与任务日志，活动是否开放仍由服务器判定。[日服公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7696)

在 Host 使用同一套候选 PVF 并设置 `RoundTable__EnableQuests=true` 后，玩家在暗黑城赛丽亚房 `2:0` 接取并完成梅林的引导，再去研究所。服务器在跨入研究所和开始圆桌副本时检查引导完成。在大厅 `103:1` 向亚瑟王接取、交付召集任务，击杀进度走已有任务计数。每个角色完成相应召集任务后才可在该 NPC 处兑换。奖励 `490003157–490003164` 在 PVF 通过 `[need material]` 定价为 1 枚印章。沿用 PVF 的角色每日限购 1 件，按服务端游戏日重置。

亚瑟王 `20166` 的 `1295` 和研究所梅林 `20159` 的 `1296` 提供主兑换。候选修正 `1296` 的 NPC 所有者，2016 页账号限购商品共用同一计数。召集奖励礼盒的印章是在购买时扣除。

```powershell
dotnet run --project Tool/PvfRoundTableNpcPatch -c Release -- <源PVF> <新PVF> --quests
$env:PVF_ARCHIVE_PATH = '<新PVF的绝对路径>'
$env:DFO_TEST_ROUND_TABLE_QUESTS = '1'
dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --filter 'FullyQualifiedName~RoundTableDungeonTests'
```

隔离回归用候选 PVF 完成梅林引导、特里斯坦召集、首次兑换、同日重复拒绝、次日恢复，并从研究所梅林购买后验证亚瑟王店共用账号限购。测试已检查全部 8 个召集任务的前置和击杀目标解析。A21 实机用候选 PVF 从赛丽亚房开始，依次看梅林引导、亚瑟王任务列表、完成后的大厅 NPC 和礼盒价格。验证同日二次购买被拒后，再测试次日兑换。

## 自动演练

在仓库根目录运行。夹具使用独立临时 SQLite、测试配置和测试传输。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --filter 'FullyQualifiedName~RoundTableDungeonTests'
dotnet test Server/tests/Dfo.Server.Networking.Tests -c Release --filter 'FullyQualifiedName~RoundTableNpcWireTests|FullyQualifiedName~MoroLaboratoryWireTests'
```

公开 handler 演练从解析研究所登录落点、城镇移动和打开选图开始，验证 普通和公会 `0x035D` 查询及返回的 `0x025B`、首领击杀、战绩结算、回城、领取印章和亚瑟王商店兑换。两条路线使用真实 PVF 房间完成五张图，覆盖活动关闭、错误入口、低等级、低疲劳、混公会、前置锁、卡姆兰双翼锁、第二个收件人写失败后的整局回滚重试、重复击杀、每日限额、放弃、重开数据库和跨日。

本地 Release 构建、真实 PVF 演练 3 项、服务端 Unit 3007 项、托管活动与隔离 TCP 回归 6 项、GM 前端 203 项均通过。协议文档检查器仍有主线诊断，本次新增的两条都来自它无法解析跨项目的 `ClientMessageType.GameSequentialDungeonInfo`。实际解码登记和出站字节已由公开处理链演练覆盖。

圆桌入口 TCP 回归覆盖关闭时选角、在线开启、停用和重开，核对 `0x006C` 活动条目、`0x0015` 可接任务列表及两套 PVF 的梅林放置行为。静态点位存在时跳过 `0x027F`，动态候选按启停摆放和撤下。莫妮独立用例继续覆盖动态显示和撤下。

## A21 实机步骤

显隐使用从 dev 派生的隔离内容 `content:0.3.3-dev.1-a21-512-merlin`。补丁工具核对入口坐标、活动编号及两端 NPC 的传送声明，只追加 `npc/npc.lst` 的 `20158 → chn_mage_seria.npc`。生成命令如下，目标 PVF 须为新文件。

```powershell
dotnet run --project Tool/PvfRoundTableNpcPatch -c Release -- <源PVF> <新PVF>
```

显隐与任务一起测试时，使用 `--quests` 生成候选 PVF，在隔离 Host 和客户端使用同一份内容。以 `Round512A` 进入暗黑城赛丽亚房，分别在关闭、开启、再次关闭和重开时核对梅林实体数量及菜单。若需要切区或重登才能刷新，记录触发点。开启时完成引导并走到研究所，停用后验证仍可返程，再确认新入口被拒。副本验收也可从下列研究所落点开始。

1. 用本分支构建隔离 Host，配置绝对测试库路径和 dev PVF。按 [隔离网络配置](../a21-issue-102/manual-verification.md#启动与就绪检查) 单独分配 Gate、GM、Channel、Game 端口。使用 ClientStore 创建两个 `trace` 客户端，核对两端的 `DNF.exe` 和 PVF 哈希以及 Gate 地址。首次准备演练可选新测试库。若复用角色，使用另行授权的 SQLite backup API 快照。
2. 单人可在隔离 Host 设置 `ChannelEntry__DefaultTownId=103`，用 GM「初始化」配置 50 级以上的新角色和装备，没有已保存落点的角色登录后到研究所 `103:0`。双人先用隔离库内已准备的同公会角色，或先在普通城镇创建两个角色、完成教程并组进同一公会。两人退出后，仅在停机的隔离测试库给这两个角色设置 `last_inn_town_id=103`。重新启动并在同一个普通频道登录，从研究所走到圆桌大厅，向下打开选图。活动关闭时尝试开启副本，再在 GM 配置有效期并启用。记录选图界面、徽记切换和双方的 `0x0024`、`0x000F`、`0x035D`、`0x025B`。
3. 普通线先尝试圣城，确认被前置拦住。进入竞技场并击败兰斯洛特，回大厅后进圣城。每次入场应扣 8 点、后续房间免扣。两次通关各领 2 枚印章，用其中 1 枚向亚瑟王换一份绯红生命药剂，核对背包变化并尝试重复领取。
4. 公会线依次用单人、两名不同公会成员、两名同公会成员开图。前两种应拒绝且次数、疲劳不变。两名同公会成员按竞技场、圣城、卡姆兰顺序推进。卡姆兰先尝试北门，再分别打掉东西翼的堕天使佣兵，返回中厅走北门完成终战。两人分别核对 4、4、6 枚印章邮件。
5. 同日重登后再进已用过的副本，验证被限额拒绝。新一天核对次数恢复、后续关重新锁定、旧奖励仍能领取。单独用一次可用额度测试中途放弃，核对有扣次且无通关奖励。若大厅按钮或徽记切换缺失，保存该次 `EVENT_INFO` 和选图抓包，服务端成功判据以自动演练为准。

2026-12-05 用户实机复验通过。用 `content:0.3.3-dev.1-a21-512-dynamic` 和 `739fc72f8` 的隔离 Host，将测试角色的 `8570` 进度调到差一次击杀，恢复当天一份 `4124` 入场额度。角色单人进入公会竞技场，打倒兰斯洛特并结算，回大厅向亚瑟王交付任务。服务端记录剩余击杀数为 0、交付成功和清除标记。用户确认交付后的兰斯洛特显示通过。本次实测范围包括开启时的动态梅林、引导和传送、公会竞技场及兰斯洛特召集。

公会选图截图中竞技场卡片与紫色边框分离，选图显示待后续处理。公会组队路线和其余关卡可按上述步骤扩展实测。
