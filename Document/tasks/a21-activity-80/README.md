# A21 村庄入侵与领地战验证记录（#80）

本文归档 [#80](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/80) 的静态核对和原生验收清单。本轮仅保留验证文档。

`CurrentImplementation`。核对基线为远端 `main@b6d973107cecbb1847e0c54d8e447c051c2832d3`。主线已支持通用公会和副本能力。PVF 加载器将 DGN 3503 归类为村庄入侵反击，普通选图准入会拒绝该类副本。领地战的 `[team clear condition]` 在读取副本时跳过。两项活动的专用入口、状态推进、结算和奖励均无完整玩家路径。 [公会基础](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/392) · [迷宫通关条件](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/356)

## 证据版本

- `ContentStatic`。ClientStore dev `Script.pvf` SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。用 `Tool/PvfProbe` 复核 `dungeon/dungeon.lst`、`worldmap/worldmap.lst` 和相关 ETC/EVT/QST。参照客户端的 PVF 哈希为 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`，两边相关文件家族和样本路径一致，完整档案版本不同。
- `ClientStatic`。原版 A21 `DNF.exe` SHA-256 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。复核 `ClientEvidence/binaries/DNF.unpacked-b1-full-e5a34bbf.exe`，SHA-256 `E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8`，地址为 RVA。协议页记载逐帧观察。现有协议样本、流程抓包索引和 `ClientEvidence` 的活动索引中未找到此两项的原生样本或验收，`WireCaptured`、`ClientVerified` 均缺。
- `70Reference`。只读检查 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。可用 `llvm-nm --defined-only --demangle` 与[现有 ELF 探针](../../abyss-research-20261007/evidence/70-inspect.py)按下文地址复核。
- 上游参照。`ServerS4A21@5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `Server/DfoServer/Network/Core/PacketTypesA21.cs` 与旧 `PacketTypes.cs` 有两套协议名称。检索 `Server` 和 `Docs` 中的 `village.?attack`、`fight.?village.?monster`、`territory.?combat`，排除协议枚举后未找到活动注册、调度、报名、战斗、结算或奖励路径。参照 PVF 的文件保留只能用于内容对照。

## 村庄入侵

日服运营记录确认了两个历史版本。早期常驻排期以赫顿玛尔和西海岸防守为主，积分与各服务器前三名有额外奖励。「大转移」公告同时暂停街侵攻与反击雪山。2015 年 5 月至 6 月的复刻转到暗黑城，30–85 级的单人角色可按左 Ctrl 点击城镇怪物进入专用战斗。战败或三分钟未清场会进入短暂惩罚状态。击杀累计 ACTPOINT，部分首领先累计积分再消费挑战，达标奖励可经邮件送达。暗黑城资源和 A21 快捷键提示与该复刻的方向一致，A21 的开放排期、资格数值、奖励及反击入口仍缺同版证据。 [日服早期防卫战](https://jp.nexon.com/news/115324) · [大转移变更](https://arad.nexon.co.jp/campaign/2014/great_transition/sub04_4.aspx) · [暗黑城限时复刻](https://arad.nexon.co.jp/news/notice_view.aspx?no=6158)

| 环节 | 可复核依据 | A21 尚待确认 |
| --- | --- | --- |
| 开放与城镇入口 | `etc/villageattacked.etc` 声明受袭地图、特殊怪群和奖励。`dungeon/dungeon.lst` 中 266 个脚本标记 `[dungeon type] village attack`，DGN 3503 另有 `[village attack revenge dungeon]`。A21 的 [开始通知](../../../protocol/game/server-to-client/NOTI-0x00F1.md) 有两种读法，[进行中快照](../../../protocol/game/server-to-client/NOTI-0x00F8.md) 与[更新](../../../protocol/game/server-to-client/NOTI-0x00F7.md) 分立。70 有活动定时器和城镇换区怪物列表。 | 日服启用条件、通知投递范围、受袭城镇与频道、倒计时字段量纲和重登快照。`event/chn_event/chn_villageattack.evt` 明确属于国服目录，日服是否采用该奖励待证。 |
| 怪物与战斗 | A21 有[怪物列表](../../../protocol/game/server-to-client/NOTI-0x00EE.md)、[位置](../../../protocol/game/server-to-client/NOTI-0x00EF.md)和[战斗请求](../../../protocol/game/client-to-server/0x0107.md)，客户端回载路径可发[结束上报](../../../protocol/game/client-to-server/0x0108.md)。70 `Dispatcher_FightVillageMonster 0x082226C0` 读 `get_short` 后调用 `CParty::OnFightVillageMonster 0x085B9596`，可按需建立单人队伍。`CVillageMonsterMgr` 维护区域怪物，并经 `OnMoveArea`、`OnFightVillageMonster`、`OnKillVillageMonster` 推进。 | 正常交互、多人权限和队伍路由、客户端收到的拒绝及地图启动帧序。 |
| 胜负、奖励、退出 | A21 区分[单次战斗完成](../../../protocol/game/server-to-client/NOTI-0x00F9.md)、[活动结束](../../../protocol/game/server-to-client/NOTI-0x00F2.md)、[个人信息](../../../protocol/game/server-to-client/NOTI-0x0215.md)和[奖励通知](../../../protocol/game/server-to-client/NOTI-0x00FA.md)。70 分立 `Inter_VillageAttackedEnd`、`Score`、`Reward`，奖励处理查询普通与排行奖并有系统邮件路径。`CParty::CheckEnterVillageAttackRevenge 0x085BA804` 检查反击开放和角色计数，说明 DGN 3503 属于另一路准入。 | A21 活动胜负条件、个人贡献与排行规则、同时击杀边界、超时失败、反击阶段的原生开启与次数、奖励介质和重领规则。 |

## 领地战

韩服官方的「地域占领战」是最接近现用资源的跨区玩法参照。东西两座要塞分别组织攻守阵营，宣战消耗公会里程，随后选定参战名册与指挥官。战中通过地图推进、补给与角色编组争夺目标，攻方占据三处最终目标中的两处取胜。间接支援有独立入口，角色可以为阵营供给物资。韩服正式地图和本地 A21 登记的三张 2v2 图不同，阵容容量、战役规模与奖励口径均需同版确认。日服公开的 2016 公会战公告另有 50 级资格和本局摧毁对方目标的规则。暂未在已查日服公告中找到与领地战要塞、宣战、阵营与税收整套相符的 A21 启用记录。 [韩服宣战与编组](https://df.nexon.com/pr/actupdate/MDAwODA/?cat=3) · [韩服战斗与支援](https://df.nexon.com/pr/actupdate/MDAwODA/?cat=5) · [日服公会战](https://arad.nexon.co.jp/campaign/2016april_guild.aspx)

同期韩服运营更新记载了两轮实际开赛及随后调整，发布演示补充了战场与攻守表现。[韩服开赛后更新](https://df.nexon.com/community/news/update/8807) · [韩服发布演示](https://www.youtube.com/watch?v=AiRyuxNoNUI)

| 环节 | 可复核依据 | A21 尚待确认 |
| --- | --- | --- |
| 公会报名、支援与入口 | `territorycombatetc.etc` 分列宣战、间接参与、练习、税收和宝物库时段，包含 2016 年周期种子；两条候选活动任务指向 NPC 18、活动显示键 251。世界地图登记了 `Arad_TerritoryCombat.wdm`，表内 `[dungeon]` 为空。A21 有[宣战检查](../../../protocol/game/client-to-server/0x0309.md)、[宣战列表](../../../protocol/game/server-to-client/NOTI-0x02CA.md)、[名单](../../../protocol/game/client-to-server/0x0318.md)、[频道准入](../../../protocol/game/client-to-server/0x031B.md)、[活动信息](../../../protocol/game/server-to-client/NOTI-0x02E2.md)和[状态](../../../protocol/game/server-to-client/NOTI-0x02E3.md)。 | 日服启用及时间来源、NPC 菜单或频道入口、正常宣战／支援的发送顺序、会长与非参战成员资格、练习与正式的区别。 |
| 专用地图与战斗 | 现用 `dungeon.lst` 登记 `7054–7056` 三张领地战图。它们分别声明 `[ignore default dungeon clear]`，两队各有 `[team clear condition]` 的 `[hunt boss]`，还声明 `300000` 的专用时限裸值。协议另有[等候室](../../../protocol/game/client-to-server/0x02DB.md)、[跨图请求](../../../protocol/game/client-to-server/0x02D9.md)、补给和复活。间接支援 ETC 引用的 7045–7047 在现用 `dungeon.lst` 中无登记。 | 两阵营与 0/1 编号的对应、完整地图切换、计时单位与起点、阵营击杀权威、掉线或换队规则。 |
| 胜负、计分与退出 | 有[副本结果上报](../../../protocol/game/client-to-server/0x02DC.md)、[胜负通知](../../../protocol/game/server-to-client/NOTI-0x02C8.md)、[计分通知](../../../protocol/game/server-to-client/NOTI-0x02BD.md)、[积分查询](../../../protocol/game/client-to-server/0x0338.md)、[间接参与奖励](../../../protocol/game/client-to-server/0x030F.md)和[练习强制退出](../../../protocol/game/server-to-client/NOTI-0x04A4.md)。配置中有间接参与、胜方、税收和宝物库条目。70 ELF 的 `territory.?combat` 代码符号无匹配；同档 `CGuildWarEvent` 与 `RequestGuildWarInfo` 属于旧公会战线索，现行 A21 的 [0x006D](../../../protocol/game/client-to-server/0x006D.md#86-旧榜单与公会擂台战) 亦另有旧榜单语义。 | 结果字段、计分聚合、同分与超时胜负、正式结算奖项和领奖事务、阵营榜与公会榜口径、断线后的归属。 |

## 原生验收清单

以下为在原生入口具备条件后可复用的取证步骤。当前状态为静态资料已归档、专用抓包未找到、A21 实机未验收。

1. **村庄入侵**。记录开场公告与换区后的怪物列表。在受袭城镇用原生交互发起战斗，记录合格角色、未达资格和活动关闭时的响应。分别完成成功、超时、主动退出和战斗中断线重登。核对活动状态、积分、排行榜、奖励介质和重复领取结果。反击入口单独记录开放条件、准入次数和完成结果。
2. **领地战**。记录宣战、名册和频道入口。分别用两方公会成员与无资格角色核对入场权限。记录原生等候、开局、阵营目标、计时和换图。分别比对胜负、超时、重登时各客户端看到的状态，并核对积分、发奖对象和重复领取。练习及间接支援如能进入，分别留样。
3. 每个场景保存客户端与 PVF 版本、服务器提交、入口操作、收发方向和包序、界面结果及对应服务端状态。采到同版专用包时补 `WireCaptured`，完整原生流程实测通过后再记 `ClientVerified`。活动入口不可达时记录实际观察及核对环境，相关字段和规则继续标记 `Unknown`。
