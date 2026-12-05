# 超级战舰格拉西亚 · #545

分支 `task/a21-activity-545`，提交前已同步 `origin/main@566d8fdf2`。#547 第 56 项，历史盘点见 #169。[Issue #545](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/545)

## 首版规则

- 在 GM「托管活动」启用「超级战舰格拉西亚」（109）。出厂关闭，排期结束后停止新入场，已进入的战舰可以完成结算。在赛丽亚房间点击「隐秘影像装置」进入暗黑城活动区域 70，从该区域进入世界图 112。组队时所有成员从同一区域开始选图。
- 50 级起，支持单人及最多四人组队。每名队员都需通关上一图，按硝烟港口 4108、甲板 4109、发动机舱 4110、主舰桥 4111 推进。怪物等级按入场最高角色等级固定。限普通难度，入场不扣疲劳，不允许练习或深渊模式。
- 按现行游戏日周期重置（默认北京时间 06:00）。每张图每角色默认每日一次，成功创建副本时扣次数，途中放弃也计作一次。通关进度跨日和重登保留。
- 每个角色每图每天首次清场以系统邮件发 1 个战役之辉（10005064），主舰桥再发 1 个 5% 成长胶囊（10005124，PVF 使用等级 70–84）。通关、日奖标记和邮件与最后一次有效击杀同事务提交。跨日完成归入入场游戏日。战役之辉可用于原有 NPC「MISS·神秘」商店 1239 的材料兑换，实际菜单与商品购买待实机确认。
- Host 配置 `BattleshipGracia:DailyEntries` 默认 1，范围 1–255。`MaterialCount` 和 `FinalCapsuleCount` 默认各 1，范围 0–1000，配置 0 关闭对应物品的发放。用环境变量覆盖时统一以 `BattleshipGracia__` 为前缀。入场、通关和日奖使用现有次数存储，兼容现有库的结构版本。

| 地图 | 首版可验证的战斗流程 |
| --- | --- |
| 硝烟港口 | 先破坏支路 25523 的隐蔽装置 110035，才允许进入首领房。三个 APC 必须分别击倒，禁止被首领死亡后的自动清场代杀。 |
| 甲板 | 起始房 25528 从 PVF 生成四台 AT-5T 步行者 EX（110021）。驾驶载具打掉首门前的路障，穿过电流甲板。抵达首领房后验证电场开关与战争领主 EX。 |
| 发动机舱 | 清路后打掉地面端 110048。上空 110049 保留在房间数据里，清场无需击杀它。 |
| 主舰桥 | 击败合体喀耳刻，复活币不可用。倒流、计时器、防护装置及召唤行为的视觉与联动待实机取证。 |

实机首次通关港口后，客户端继续等普通翻牌流程。战舰沿用普通结算牌面和翻牌，活动专属奖励仍由通关邮件发放。

实机发现甲板首门无法通过。PVF 的路障 54496 只接受载具 110021 攻击，但服务端原先只读取根特北门的载具组。现沿用根特北门已验证的 [0x001D 房间初生](../../../protocol/game/server-to-client/NOTI-0x001D.md#根特北门-at-5t-初生459)，按 PVF 的 `[select] 4` 在首房下发四台中立载具，重访不重发。TCP 回归覆盖由活动入口进入甲板并收到完整载具组。

2026-12-05 用户在隔离 A21 环境确认甲板修复通过。隔离库中角色 `1123` 的硝烟港口、甲板各有一笔通关和日奖记录。发动机舱与主舰桥已通过真实 PVF 应用层通关回归，实机、多人和界面细节未覆盖。变基后复用了主线的选图来源校验，重新验证了原生入口 TCP 链路、混合来源队伍拒绝与四图结算。用户决定按当前范围合并，省略变基后的实机复测。

港口三 APC 同时死亡的倒计时、随机掉落与 WANTED 任务属于后续验证范围。首版以客户端本地资源和已有战斗命令为基础，活动奖励采用本服候选邮件规则。

## 证据

- **同期公告。** 2015 年 11 月日服运营公告说明赛丽亚房间的转送装置、四图顺序开放、70 级、每日各三次、免疲劳、组队按队长推进，以及首领和最后一图的活动奖励。首版借用免疲劳和逐图推进，等级和次数采用当前 PVF 的口径。[NEXON 公告转载](https://www.4gamer.net/games/030/G003013/20151125068/)
- **同期玩家图文实录。** 2015 年 5 月的国服攻略记有港口装置和三 APC、甲板步行者与开关、发动机舱的地面目标、舰桥倒流和复活限制。搜索范围内未取得可核对当前 A21 的同期完整视频。[新浪同期攻略](https://games.sina.com.cn/o/z/dnf/2015-05-08/1534618129.shtml) · [17173 玩家实录](https://dnf.17173.com/content/2015-05-25/20150525102656182_all.shtml)
- **PVF 内容，Confirmed。** dev 档案 SHA-256 为 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。其中的 `map/common/(r)gate_seria.map` 放置 NPC 20070，`npc/chn_carrier_decoy.npc` 声明 `[open visible event] 109`、`[move town] 20069`。`map/event_carrier/carrier.map` 放置 NPC 20069，其菜单声明反向传送和商店 1239。`town/Underfoot.twn` 把区域 70 指到世界图 112，`worldmap/carrier.wdm` 与 `worldmap/ui/carrier.xui` 引用四张图。`dungeonincountinfo.etc` 为四图各列一次，DGN 各自声明 50 级并有入场疲劳字段 8，4111 有 `[coin limit] 0`。免疲劳是候选取舍。
- **外部参照。** ServerS4A21 `5ea893b` 的 `Game/Dungeon/DungeonEntryLimitService.cs` 为 4108–4111 各设每日角色一次，顺序作战目录的自测明确把 4108 排除在普通安图恩序列外。台服 70 的已提取表未给出这一活动的对应资料。70 的普通选图与清场框架可供参照，历史期次参数以各自来源为准。
- **协议，CurrentImplementation。** 复用 [006C](../../../protocol/game/server-to-client/NOTI-0x006C.md) 注册活动身份，经 [0024](../../../protocol/game/client-to-server/0x0024.md) 到活动区，沿 [000F](../../../protocol/game/client-to-server/0x000F.md) 和 [0010](../../../protocol/game/client-to-server/0x0010.md) 进入；原有 [0227](../../../protocol/game/server-to-client/NOTI-0x0227.md) 与 USERINFO subtype 1 刷新剩余数。没有新增 opcode。活动入口、可交互对象与商店的客户端画面仍待验收。

## 验证与实机演练

从仓库根目录运行，使用只读 dev PVF。测试各自生成临时 SQLite，Host TCP 测试自行分配回环端口。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/tests/Dfo.Server.Application.Tests --filter 'FullyQualifiedName~BattleshipGraciaTests'
dotnet test Server/tests/Dfo.Server.Host.Tests --filter 'FullyQualifiedName~BattleshipGraciaTcpTests'
```

本地结果为解决方案构建通过，服务端 Unit 分类 3,003 项通过，真实 PVF 定向应用测试 8 项、Host TCP 与托管活动测试 7 项、GM 前端 202 项通过。应用回归用真实 PVF 走完四图，检查进度和邮件重放，并注入邮件写入失败确认最后一击、进度及日奖一起回滚。TCP 回归验证 109 登录投影、区域切换、跳关拒绝、港口加载、剩余次数、回城与本日再次入场拒绝。扩展运行中的暗精灵遗迹 7 项失败在相同 dev PVF 和原始主线 6352d39b2 上也重现。

实机使用独立 Host、数据库和 ClientStore 新建的 trace 客户端。Host 的 Launcher HTTP、GM、Channel 和所有 Game 监听都换成空闲端口，频道公布地址和网关地址一并配置。按 [GM 初始配置](../../gm-web-admin.md#管理员首次初始化) 注入测试管理员。准备一名 75–84 级角色，组队验证另用一名已解锁进度不同的角色。

在独立 PowerShell 中，从仓库根目录启动。示例端口为 54580（Launcher）、54581（GM）、54501（Channel）和 54510／54511／54600（Game）。先检查端口；如有占用，统一修改相应地址。Launcher 的 GateToken 和 GM 初始账号信息通过测试环境秘密注入。

```powershell
$trial = (New-Item -ItemType Directory -Force artifacts/a21-activity-545/live).FullName
$env:Database__Path = Join-Path $trial 'carrier.db'
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
$env:Networking__Enabled = 'true'
$env:Networking__UdpDiscoveryEnabled = 'false'
$env:Networking__ChannelPort = '54501'
$env:Networking__GamePorts__0 = '54510'
$env:Networking__GamePorts__1 = '54511'
$env:Networking__GamePorts__2 = '54600'
$env:Channel__UseScriptCatalog = 'false'
$env:Channel__Channels__0__Port = '54510'
$env:Channel__Channels__1__Port = '54511'
$env:Channel__Channels__2__Port = '54600'
$env:LauncherAuth__Enabled = 'true'
$env:LauncherAuth__ListenUrl = 'http://127.0.0.1:54580'
$env:LauncherAuth__PublicChannel__Port = '54501'
$env:GmWeb__Enabled = 'true'
$env:GmWeb__ListenUrl = 'http://127.0.0.1:54581'
npm --prefix Web/gm-admin ci
npm --prefix Web/gm-admin run build
dotnet run --project Server/src/Dfo.Server.Host --no-launch-profile
```

GM 页面在 `http://127.0.0.1:54581/gm/events`。用 ClientStore 创建指向 `http://127.0.0.1:54580` 的 trace 测试客户端，使用同一 dev 内容。

1. 活动关闭时进入赛丽亚房间，查看传送装置是否隐藏。GM 启用 109 后重新选角，查看装置是否出现。点击「区域移动」应进入有 MISS·神秘的区域，从活动区域的副本入口打开选图。入口、世界图或报错异常时保留 006C、0024、000F、0010 及客户端画面。
2. 港口首通前试选甲板，应被拒。入港口观察当前疲劳与剩余次数，先直走到首领门，确认拒绝，再沿支路击破隐蔽装置、返回首领门并击倒三个 APC。结算后回活动区，查邮件中的战役之辉。
3. 依次打完甲板、发动机舱、主舰桥。重点看甲板载具、电场和开关能否通过，机舱地面目标死亡后能否结算，以及主舰桥复活限制和结算界面。取出最后一图的成长胶囊，以符合等级的角色使用并检查经验。
4. 在同一游戏日重新选择通关图，应显示次数用尽。使用新角色执行入场后主动退出，确认次数减少且没有通关奖。重登后核对已解锁图与邮件去重，跨 06:00 后再次核对入口恢复。
5. 以一个角色进度领先的队伍尝试下一图，应拒绝并保留全队次数。全队通过前置图后重试。实验性验证商店时，可把 `MaterialCount` 调为 50，用获得的战役之辉购买首个所需数量为 50 的商品，核对材料扣除和到账。
