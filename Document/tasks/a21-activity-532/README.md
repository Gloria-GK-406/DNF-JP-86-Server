# #532 壕罐的财宝之城

[Issue #532](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/532) · [排期 #547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547)

主线基线已能按 PVF 每日补券，并以普通入场路径加载 DGN4107。本地分支增加专属入场、计次、推荐图补券、房内交易、清场奖励、城镇兑换及活动日历。2026-12-11 用户确认本轮验收通过，DGN4107 选图图标随活动启停的 PVF 调度调整暂缓。见 [首版规则](candidate.md) 和 [实机记录](user-test.md)。

## 主线与前置项

2026-12-03 查询时，远端 `main`、本地 `origin/main` 和任务起点均为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。#532 无评论、无关闭 PR，时间线交叉引用来自排期 #547，明确链接的 #169 是历史活动盘点。按 #532、4107、活动名、内容路径检索 PR、本地及已取回分支、服务端与协议历史，未发现待集成的专项实现。`audit/a21-unfinished-activities` 的 `f71cb861a` 保存盘点。排期上一项 #527 跟踪特快列车小游戏，现有入场、扣券和日补可直接复用主线服务。

## A21 玩家流程与证据

| 环节 | 当前证据 | 待确认 |
| --- | --- | --- |
| 打开入口 | **ContentStatic / Confirmed**。城镇 2 暗黑城的区域 11、67 通往世界图 14，`GranFlorisHillside.wdm` 在 dev、release 中列出 4107。相同的 A21 客户端二进制在 upstream-ref 内容中没有此条目。 | 区域实际可达性、哪条门可用、活动或等级开关是否隐藏图标，以及点选实际发出的模式和难度。 |
| 取得券 | **ContentStatic / Confirmed**。dev、release 的 `etc/chn_server_limititemusageinfo.etc` 将 `10004698` 的 `[refill item]` 配置为数量 1、截止 2030-01-01 06:00、模式 0。邀请函模板说明指向 06:00 清理。upstream-ref 和 ServerS4A21 的该行数量为 0，截止 2015-03-12 06:00。dev 同名 `[reset item]` 未匹配到该券或奖励袋。 | 当前原生 A21 发券和清理的实际时点、推荐图条件和额外发券、角色或账号计数、是否有独立入场上限。 |
| 资格与扣券 | **ContentStatic / Confirmed**。4107 DGN 声明单人、最低 27 级、指定难度值 1、禁止练习、免疲劳且可零疲劳入场、消耗 `10004698 ×1`。dev 的 DGN 无 `[schedule]` 和 `[event dungeon]`。 | UI 对 26/27 级、无券、组队及零疲劳的实际反应。成功/失败和重试库存通知需实帧。 |
| 跑图与遇见壕罐 | **ContentStatic / Confirmed**。专属 DGN 声明首领、随机事件怪和特殊物件物品。专属资源中有五个商店房变体，各自声明 NPC 1103–1107，分别指向货单 1226–1230。该关联来自 MAP、`npc/npc.lst` 和各 NPC 的商店角色。 | 事件房与商店如何选择、事件怪何时出现、玩家如何触发购买、限购及房间重访状态。资源本身仅说明这些候选存在。 |
| 通关、奖励、回城及兑换 | **ContentStatic / Confirmed**。DGN 写明 `[clear reward item]` 为 `10004697 ×1`。专属 NPC 声明还指向货单 1231、1232，多份物品模板以 `[need material]` 列该袋子为兑换材料。 | 原生完成条件、袋子入包或拾取与通知顺序、满包、重复提交、回城目的地和兑换 NPC 的实际可见与商品。 |

**ClientStatic / Confirmed（公共请求）**。ClientStore dev 和 upstream-ref 使用同一 `DNF.exe`，SHA-256 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。在证据库 b1 full `E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8` 复核通用选图构包入口 RVA `0232DF3A`。原有静态记录确认普通选图写入 15B，offset 6 为练习开关。按 ASCII 和 UTF-16LE 搜索该二进制中的 `chn_floatingcastle`、`rich_dungeon` 和事件怪、奖励标签，未定位到这些字面量的活动处理器。此检索不能排除动态内容加载或按编号分派。参见 [CMD 0x0010](../../../protocol/game/client-to-server/0x0010.md)。

**实机证据**。A21 开放日历与停用时城镇兑换壕罐消失已确认，见 [实机记录](user-test.md)。在仓内协议 traces、`ClientEvidence/traces` 和 ClientHack 静态笔记中检索活动名、DGN、邀请函、袋子及内容路径，未定位到财宝之城专属进图和结算抓包。普通地下城的既有链路作为采样对照。参见 [普通入口流程](../../../protocol/patterns/flow-dungeon-entry.md)。

**内容身份与检索范围**。dev `A97132DD…CFCD2`、release `E1F3A25C…C123F2`、upstream-ref `8FA275A3…DEDFD7`、ServerS4A21 服务端 PVF `E0F24B1C…CFB3F4`。用 PvfProbe 的 `lst`、`dump`、`files` 交叉验证 DGN、WDM、城镇、补发、NPC 及物品注册。扫描 dev 69,982 份 ETC、QST、SHP、DGN、WDM、TWN、MAP、NPC、STK、LST 和 AIC 类型脚本的整数 token，邀请函命中 DGN、日志配置、日补及物品列表。未发现用该模板号直接声明的推荐图发券规则。

**历史国服参照**。2015 年国服体验服记录了财宝之城及兑换。历史报道给出的流程是每角色每日首登送券、合适等级图在 3/6/9 次各送券，单日最多进入 4 次。首领奖励一袋，路上商人和出图后兑换各有用途。PVF 期限与该历史活动时期相符。主线现有的每日补至一张为当前内容配置，历史国服阈值仅用于后续取证对照。[2015 年体验服报道](https://ol.gamersky.com/z/dnf/201501/514398_4.shtml) · [活动规则存档](https://www.downkr.com/news/6267_1.html) · [当期玩法转述](https://www.962.net/wz/119413.html)

## 70 与上游对照

- **70Reference**。查 `1995chen-dnf` `504b4a3721de` 和其中 `other/等级补丁/70/df_game_r`（SHA-256 `CF45F4E8…B2EB7`）。ELF 字符串有 `[required item]`、`[clear reward item]`，通用 `CUser::EventDungeonClearReward` VA `08689576` 会按道具数量尝试插入或更新背包并发送库存更新。资源名及活动怪标签未命中该二进制的字面量。配套关系未证的台服 2013-07-04 PVF `7D136C6A…CFCF`，由研究目录旧格式读取器校验目录 CRC 后检索 321,277 个文件及两个列表，未找到专属路径、4107 注册或两个模板。现有证据仅支持通用物品结算类比。
- **上游参照**。`ServerS4A21` `5ea893b60564` 的服务端 PVF 与 upstream-ref 客户端 PVF 保留 DGN 文件和两个物品，世界图 14 与 `dungeon.lst` 均未注册 4107。检查上游 `Game/Dungeon`、`Data/Pvf`、`Network` 及第三方 v3.3 反编译的副本与 PVF 路径，未见 4107 专门入口、发券、计次或发奖。上游 `DungeonEntryCostService`、`DungeonEntryAdmissionApplicationService` 可对照通用入场物品成本。v3.3 有 `EventMonsterRandomMap`、`EventMonsterPositions` 成员和通用 `EventMonsterConditionCoordinator`，尚未找到绑定财宝之城及商店房的调用链。

## 主线与前轮修复

- **CurrentImplementation**。选角日补由 `DailyRefillEntryParticipant` 经 `SelectCharacterEntryInventoryDomainService` 执行。默认游戏日 06:00（UTC+8），每角色在游戏日内首次处理有效日补，按背包与待领数量补至 1。持券跨日不超发，也未见 4107 专属清券、通关补券或入场次数服务。
- **CurrentImplementation**。普通路由经 `DungeonVisitDomainService` 使用共享准入与副本事务。真实 PVF 下等级、单人、固定难度及票数检查、正常入场扣一张和失败回滚已有覆盖。原主线会在进入共享准入前把练习标记归入 `DungeonEntryFacts.IsPractice`，而检查只读重新组装时为零的 `PracticeMode`。本轮让原准入规则同时识别两种入口提供的练习事实，仍在库存检查和消费之前拒绝。
- **CurrentImplementation（主线基线）**。普通 run 只覆盖通用战斗与结算，缺少 4107 专属房间交易生命周期及 `10004697` 发奖钩子。当前候选的取舍见 [首版规则](candidate.md)。

## 主线基线与前轮验证

- .NET 10.0.302 Release。dev PVF 定向应用回归 115 项通过，release PVF 上 4107 和共享练习规则 4 项通过，协议选图、入场、循环副本回归 151 项通过，以上均无失败或跳过。
- 扩大至 `WorldContentArchiveTests` 的 dev 回归为 143 通过、1 失败。`Clearing_a_quest_removes_it_from_the_offered_set` 在候选和原始主线均为期望 42、实际 30。原主线还复现 4107 的练习请求未返回拒绝，候选通过对应测试。
- 用服务端工作树内真实目录保存构建、临时 SQLite 和日志，外层共享链接只读。日志和 TRX 在本地 `artifacts/a21-activity-532/`。本轮未运行 A21 客户端或连接已有服务。

实机采样和完整恢复验收见 [接手步骤](user-test.md)。
