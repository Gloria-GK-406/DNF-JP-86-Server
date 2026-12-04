# #501 疯狂实验室首版

本地候选基于 `origin/main` 的 `6352d39b2`。活动出厂关闭，GM 在活动页配置有效期并启用 `moro-laboratory`。`4130` 是本服为活动登记选择的编号，也是该副本的 PVF 编号。A21 实机验收待安排。[Issue #501](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/501)

## 玩家规则

| 环节 | 首版行为 |
| --- | --- |
| 进场 | 普通频道从 PVF 中连接世界图 111 的门打开选图。dev 对应阿拉德郊外 `102:0` 和暗黑城 `2:68`。成员都要在该世界图的入口，等级至少 30。1～4 人，普通难度，消耗 0 疲劳及 0 门票。 |
| 次数 | 每角色每游戏日 3 次，随成功开局提交，放弃和失败消耗本次。使用服务端日切规则。入场及加载使用现有次数通知 `0x0227`。 |
| 路线 | 读取当前 PVF 的四间房 `25640` 至 `25643`。前三房需处理通关怪物才能进下一房，沿用 PVF 的机关资源。首版普通怪物采用队伍最高等级。 |
| 守塔 | 第一个成员在末房完成加载后开始计时，默认 120 秒。沿用客户端 PVF 的刷怪和塔资源。服务器接收同一房间、已加载成员对已登记疫苗塔 `54948` 的被动对象销毁报告。灭塔即失败，团灭沿用常规失败回城。击杀末房首领后继续计时。 |
| 结算 | 到点时塔存活且队伍未团灭则打开通关，给在局且已加载的角色各寄一次实验体碎片 `490002385`，默认 4 个。奖励邮件与服务端结算在同一次写作业提交。塔毁失败返回城镇，退出的角色不领本局奖励。 |

在隔离 Host 可通过 `MoroLaboratory__DefenseSeconds`（1～600，默认 120）和 `MoroLaboratory__RewardFragments`（1～1000，默认 4）配置候选。实机首轮用 120 秒对照客户端计时。首版采用全程守住才发邮件的规则。历史期次的过程分档、胶囊、每日任务和兑换商店需要另取实机样本。

## 采用的证据

- **历史资料**。2016 年国服同期报道和玩家图文记载了 30 级、每日三次、四间房、末房防守。第二房的毒雾、第三房的搬运以及末房塔被击破均有玩法描述。找到了当期更新宣传视频的归档索引及带流程视频的攻略页面，视频流未用于逐帧验证。可访问的日服感染区域官方公告描述的是多人感染对抗，与本任务的 PvE 玩法分属两项。[同期活动报道](https://www.jb51.net/gonglue/479169.html) · [玩家流程图文与视频页](https://m.te5.com/dnf/2016/110622.html) · [2016 版本宣传视频索引](https://www.bilibili.com/video/BV1ex411S7FZ/) · [日服感染区域 2 公告](https://arad.nexon.co.jp/campaign/zombie2.aspx)
- **ContentStatic / Confirmed**。dev PVF `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`、上游 A21 PVF `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7` 均索引 `4130`、`chn_zombie.wdm`。dev DGN 声明 `[moro laboratory dungeon]`、最低 30、不耗疲劳，`[survive reward]` 末档为 120 秒和 4 个 `490002385`。莫妮 `20180/20181` 的 `[move town]` 相互指向，郊外地图放置了 `20181`。末房 MAP 放置有 HP 的被动对象 `54948`，其行为脚本声明了靠近的对应僵尸会触发攻击及扣塔 HP 的动作。地图和脚本从现有 PVF 读取。
- **ClientStatic / High**。A21 镜像 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，VA `022CDDB2/022CDDB9` 检查莫妮的两个 NPC ID。`004D2B56..004D2B7F` 识别塔 ID `54948` 并设置 120000 毫秒的计时。客户端 `NOTI 033F` 走通用调度，首版复用其类别 0 和副本号 4130；A21 中莫妮的实际显隐、菜单点击后首包，以及塔毁是否走 `CMD 0027` 被动对象分支，留待抓样。[调度](../../../protocol/game/server-to-client/NOTI-0x033F.md) · [换区](../../../protocol/game/client-to-server/0x0024.md) · [对象销毁](../../../protocol/game/client-to-server/0x0027.md)
- **ServerS4A21 / Confirmed**。`Game/Dungeon/DungeonEntryLimitService.cs` 与 `Sqlite/SqliteMigrations.cs` 都为 4130 登记每角色 3 次，未定位到专属守塔结算。**70Reference / Confirmed**。ELF 的 `CParty::DestroyPassiveObject` `0x085B6540`、`CBattle_Field::DestroyPassiveObject` `0x082FF3EC` 和 `CBattle_Field::IsClearDungeon` `0x0822D08C` 提供普通对象与通关对照，未找到有可归属到 4130 的专属命名符号。台服 70 的 2013-07-04 PVF 导出列表未找到目标 WDM/DGN 引用。

## 自动演练

在本任务仓库根目录执行。测试夹具各建临时 SQLite、独立配置和空闲回环端口。使用 dev PVF，通过真实游戏 TCP 收发走四房，而后查询数据库和通关帧。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:\Project\DNF\ClientStore\mounts\dev\content\Script.pvf'
dotnet test Server/tests/Dfo.Server.Networking.Tests --filter 'FullyQualifiedName~MoroLaboratoryWireTests' --logger 'console;verbosity=normal'
```

本地验证通过单人和双人两条真实 PVF/TCP 场景。单人覆盖关闭拒绝、四房通行、提前击杀、重复加载及结算、塔毁回城、提前放弃和第四次拒绝。双人覆盖开放帧、成员来源拒绝、各扣一次及各收一封。解决方案构建通过，服务端 Unit 加托管活动基线共 3,008 项通过，GM 前端共 202 项通过。出站基线新增 4130 的关闭排期行，既有帧字节和顺序经比较一致。

## A21 实机验收

1123 在暗黑城赛丽亚房间的实机截图中未见莫妮。dev 的 `Underfoot.twn` 区域 0 导入赛丽亚房间地图，对应通用房间脚本的 NPC 放置表均无莫妮 `20180`。郊外事件地图有返回 NPC `20181`。当前只能确认一般调度开启不足以让莫妮在本次实机中出现。

隔离服可设置 `MoroLaboratory__TestEntranceCharacterId=2`。在活动开放、角色符合等级且 PVF 声明世界图 111 的门时，角色 1123 重新选角会落在暗黑城的阿拉德郊外区域 `2:68`，可向右进入选图门。该设置出厂留空，只用于绕开尚未确认的首段入口。真实 PVF 的 TCP 回归验证了该落点和 DGN4130 选图。

1. 用独立 Host 和测试角色。分配空闲的游戏、频道、Launcher HTTP 和 GM HTTP 端口，配置独立 SQLite 和 dev PVF。用 ClientStore 生成或指定 trace 测试客户端并连该 Launcher 地址。Host 配置和 GM 启动方式见 [构建与测试](../../BuildAndTest.md) 和 [GM 管理页面](../../gm-web-admin.md)。
2. GM 活动页把疯狂实验室安排在包含当前时间的有效期并启用。30 级以上角色重新选角，记录 `NOTI 033F` 的类别 0／状态 1／内容 4130。在赛丽亚房间检查莫妮，点击区域移动，进阿拉德郊外的副本门并选疯狂实验室。若 NPC 未出现，检查客户端是否收到该帧，并记录 NPC 显隐和当前 PVF 版本。`102:0` 与 `2:68` 的选图服务端路径可用上述自动演练独立排查。
3. 记录进场前后疲劳和剩余次数。前三图照现行客户端画面处理毒雾、搬运等机关，由普通切图进入末房。记录 120 秒计时、波次、塔血及首领提前死亡后的表现。守到计时结束，确认通关界面并回城查收一封含 4 个碎片的邮件。
4. 再开一局让疫苗塔被击毁，抓取塔毁时的客户端上行和服务端回城帧，确认未发通关邮件。第三局主动放弃，第四次选图应显示当天次数耗尽。组队复验时，两名角色都到同一活动门，再核对各自次数和邮件。
5. GM 停用活动后重新选角或刷新，核对 4130 状态变为 0，且选图请求被拒。捕获关闭、开启、塔毁和成功四组 trace 后可以校准原生显隐及失败信号。
