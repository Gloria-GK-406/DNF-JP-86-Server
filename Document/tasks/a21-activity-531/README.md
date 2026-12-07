# A21 角色／职业成长支援活动（#531）

首版取证基线为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`，NPC 和物品写入复测时已变基到 `3a82fc34de0ade6934cafe0bba056fe758d5cb5b`。GitHub #531 为开放，无评论或登记的前置依赖。现行主线尚未包含本活动的规则、档位表和 NPC 投影。#525 跳级建角与本候选的自动发奖独立，原生协议联动待证。

## 可玩首版

首版采用全职业成长的等级达成奖励。2015 国服同期说明明确把指定等级达成邮件和预约奖励列为两条路径。2016 日服官方公告也记录了升级里程碑邮件，但当时采用另一套档位和两角色资格。首版的自动登记、账户名额和活动编号是本服规则。 [2015 国服活动说明](https://dj.sina.com.cn/article/fxfpcyp4733572.shtml) · [2016 日服活动公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7661)

- GM 在「全职业成长支援」设置期次和奖励，编号 `2531`，出厂关闭。默认 Lv10、20、30、40、50、60、70、80 各发一个对应的 `10005922–10005929` 礼盒，来源为开发 PVF 的 `decidelevelupevent.evt` 子档。启用时校验物品并固定此期规则。修改已启用过的期次请新建一期。
- 创建时间在配置期内的普通角色，可以在活动开放时通过原有任务、打怪或经验道具达档。每期每账号首个完成档位结算的角色自动登记。该角色跨过的每个档位自动发到自身邮箱，切角色、重登、删信或回落后再次达档都不会追加同一期同一档奖励。停用停止新的进度，已送达的邮件可照常领取。
- 服务端复用活动日历、持久等级变化事件及统一的 `GrantByMailAsync`。达档记录、物品实例和邮件附件在同一个可靠订阅事务内写入，并检查邮件记录和足额发放回执。领取时附件通过普通邮箱路径进入背包。自然到期后，本期已达档的待处理发奖仍可重试。手动停用或新开期次截断旧待处理进度。原生 `0x045F`、`0x0477` 预约窗口及 `0x0474` 胶囊许愿属于后续专题。

### 暗黑城活动广场 NPC

候选使用暗黑城活动广场 `2:2` 的动态点位，NPC `20076`，坐标 `(780,210)`。宿主配置 `GrowthSupport:EnableTownNpc` 默认为关闭。配置开启后，由 GM 活动 `2531` 的当前有效状态控制显隐。开放时 `NOTI 0x027F` 先撤后显，关闭时只撤。同一地图已有静态点位时跳过动态放置。选角、切区、回城和 GM 修改沿用公共活动投影。

开发 PVF 的 `npc/chn_laborday.npc` 定义了「胶囊爸爸」模型，并带有旧期商店 `1241` 与许愿菜单。隔离测试使用 `Tool/PvfGrowthSupportNpcPatch` 从原档派生 `a21-531-npc.1`，仅从该条目移除旧交互。NPC 提示活动在场，玩家从活动日历查看规则，由系统邮箱领升级奖励。该点位和用途是本服候选规则。服务器和客户端须使用同一派生内容来测试这套菜单边界。 [动态显隐协议](../../../protocol/game/server-to-client/NOTI-0x027F.md)

**2026-12-07 ClientVerified。** 用户在 A21 隔离客户端的暗黑城活动广场看到胶囊爸爸。GM 停用活动 `2531` 后，用户确认 NPC 在当前区域消失。GM 已重新启用，服务端状态在修订 4 生效。重新出现时的实体数量仍待用户观察。

### 首版自动验证

解决方案构建零警告和错误。使用真实开发 PVF，`GrowthSupportEventTests` 经正式经验道具命令从 Lv59 达 Lv60，消费可靠事件后走 `CMD 0x0060` 开邮箱及 `CMD 0x005F` 领附件，再次领取被拒绝。其余专项覆盖同账号角色竞争、跨档、期次切换、停用、旧角色、地狱模式及第二封邮件失败后的整体回滚和重试。

首版的 Application 定向测试 108 项、托管活动宿主测试 34 项、数据库迁移测试 88 项及 GM 前端测试 202 项通过。当前迁移边界是 v69 → v70，现有活动表和其他数据在升级时保留。

变基后解决方案构建通过。派生 PVF 上的两项 TCP 回归覆盖 NPC 启停、切区及经验胶囊原协议。Application 定向通过 78 项，3 项需要 Kronos 专用 PVF 的测试跳过。Host 通过 52 项，SchemaOwnership 通过 4 项，迁移通过 94 项，GM 前端通过 204 项且生产构建成功。独立服从 `1123` 的 v55 快照备份升级，核对原角色及 235 个物品槽位。配置独立服后，用 TCP 选中 `GrowthReady` 并进入活动广场，确认收到 `20076` 的 `0x027F` 撤下及显示序列，角色仍为 Lv59，活动档位未发奖。A21 画面中的邮件操作留给实机验收。

### 首版实机演练

1. 用独立 Host 和独立数据库。空库自动初始化为 v70，沿用旧测试快照时先对测试副本运行 `dotnet run --project Tool/DbMigrate -- <测试库路径>`。Host 与 trace 客户端使用同一 PVF。候选活动默认未启用。
2. 打开 GM 的「托管活动 → 全职业成长支援」。设置当前时间位于有效期内，保留默认奖励或在演练期只配 `[{"level":10,"itemId":10005922,"count":1},{"level":20,"itemId":10005923,"count":1}]`。保存后启用，确认状态为「生效中」。已有启用记录时先新建一期。
3. 用测试账号新建普通角色，入城检查活动日历列出的期次和档位。用任务、打怪或已有经验道具升到 Lv10。收到系统邮件后打开邮箱领取，核对 `10005922 × 1`。退出重登一次，确认同一档只送一封。
4. 同账号新建另一角色并升到 Lv10，邮箱应为空。原角色升到 Lv20 后领取 `10005923 × 1`。停用活动后对另一测试账号重复达档，确认无新增奖励邮件。另用活动开始前创建的普通角色核对资格拒绝。
5. 回传测试期次、角色和档位、邮件和实际背包变化。日历或邮件提示异常时，附带选角后的 `NOTI 0x006C` 与升级后邮箱收取范围的日志。

### `1123` 独立服快验

1. 从隔离的 `Client-531-Growth` 启动器登录 `growth531`。本地凭据文件 `artifacts/a21-531/live/test-login.md`。账户副本保留 Lv86 `1123`，并新增 Lv59 普通角色 `GrowthReady`。GM 页为 `http://127.0.0.1:53181/gm/`；启动器端口 53180，频道与游戏端口分别为 53101 和 53111。
2. 用 `GrowthReady` 从暗黑城赛丽亚房间前往活动广场。活动初始已开启，记录是否显示一个胶囊爸爸。留在广场，在 GM 的「全职业成长支援」停用再启用，核对先消失、再出现且只有一个。离开后返回，再核对当前位置与数量。在开始升级前将活动保持开启。
3. 打开 `GrowthReady` 的邮箱，领取演练邮件的经验胶囊 `10005046`，在消耗品栏右键使用。角色应从 Lv59 升到 Lv60，另收到一封活动奖励邮件。领出 `10005927 × 1` 后核对背包，关闭并重开邮箱、重登，确认同一档位只送一封且不能重复领取。
4. 现成测试期只配 Lv60 一档。`1123` 是保留的老角色，用于对照城镇显隐，它的创建时间、等级和物品与原快照一致。演练的经验胶囊通过 GM 系统邮件投递，活动奖励仍由实际升级触发。旧快照里配置的 Lv70 建角会立即产生跨档事件。隔离副本的普通建角恢复为 Lv1，只给 `GrowthReady` 设置 Lv59 临界经验。

## A21 和内容的适用范围

| 候选 | 已确认的入口与行为 | 仍缺的证据 |
| --- | --- | --- |
| 「寻找胶囊宝宝」许愿，`CMD 0x0474` | **ClientStatic / High**。原生交互提交前检查角色等级、地狱模式和碎片堆。应答会按结果值显示支援窗口或替代反馈。开发和上游客户端 PVF 都保留 `ui/event/chn_event_2015/levelgodgrowthsupport/` 两个窗口和两期国服材料。2015 期碎片 `10005066`、勉励罐 `10005050`，2016 期对应 `490000631`、`490000630`。两期的 3% 胶囊均声明 Lv50–79、地狱模式禁用。国服历史流程是地下城救出胶囊宝宝 → 得碎片 → 找胶囊爸爸许愿，另有商店兑换。按期次区分奖励，2015、2016 勉励罐的绑定方式不同。 [协议](../../../protocol/game/client-to-server/0x0474.md) · [2015 国服活动报道](https://dnf.17173.com/zt/live/0420tyf/) | **Unknown**。缺现行日服 NPC 菜单或活动开关、同版碎片来源与消耗量、成功升级与安慰奖的判定、频次和结束清理。同一资源树留有两期配置，原生客户端校验和道具说明不足以确定服务端应选哪一期。 |
| 全民／全职业成长，`NOTI 0x045F` + `CMD 0x0477` | **ClientStatic / Confirmed**。专用窗口接收活动数据，非零使能值允许发出至少一条窗口操作，结果提示区分领奖成功、已领、非参与／已结束。**Content / High**。`ui/event/decideallcharaclevel/` 是窗口候选，`event/decidelevelupevent.evt` 声明全职业、六个预约主档 Lv35/45/55/65/75/85、八个等级子档 Lv10–80。主／子档奖励位于 `chn_event_20150730_growup`，另有 `Main Reward For UI` 引用不同期次的道具。2015 国服规则记录同六档，新建角色后于选角预约，活动中达成档位通过邮件发奖。 [通知](../../../protocol/game/server-to-client/NOTI-0x045F.md) · [操作](../../../protocol/game/client-to-server/0x0477.md) · [2015 国服六档活动](https://dj.sina.com.cn/article/fxfpcyp4733572.shtml) | **Unknown**。缺原生选角报名、资格和入城数据样本，尚不能把整个 PVF 表绑定到该协议族。`CMD 0x0238`、`NOTI 0x01F1` 也有旧预约入口，需同时取样。2016 日服有目标达成活动，账号可用两角且支持再设目标，条件与 2015 国服版本有别。 [2016 日服公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7661) |

**WireCaptured / ClientVerified**。针对以上两个专题，检查了协议单帧目录、索引和已归档文本抓包，未找到可归因于这里的原生双向样本或实机结论。档案匹配需同时判定帧方向和 selector，同号 `NOTI 0x0474` 是限时特卖。

源 PVF 只读复核使用 `Tool/PvfProbe` 的 `files`、`dump`、`lst` 和 `pool` 命令。开发版 SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`，`content:upstream-ref` 客户端档案 SHA-256 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`。搜索 `levelgod`、`where_is_son`、`decideall`、`decidelevel` 及 `event/japan/`。两份 `event/eventlist.etc` 都列旧 `LevelUpReward.etc` 条目，开发 `event/ingameeventlist.evt` 只列旧对象培育，均未建立此处两个专题的日服启用关系。专用活动仍可能由服务器下发动态状态。

## 70 与上游对照

- **70Reference**。`Research/1995chen-dnf` `504b4a3721dea6eb151d3fd536549ba3edbcdeeb` 的 `build/dnf_data/home/template/init/df_game_r` 有较早的升级支援。`Dispatcher_LevelupSupportReqestItem::dispatch_sig` `0x0825FC3A` 检查活动并读取整数入参，按档位调用 `LevelupSupportEventManger::InsertItem`。`UpdateEventInfo` `0x081471C6` 读角色等级、核档，调用 `DB_SaveEventLevelupSupport::makeRequest` 和 `SendCharacState`。台服 2013-07-04 PVF 同期有 `event/levelupsupport.evt`、`tw_levelupsupport.evt`、`tw_levelupsupport2nd.evt`。ELF 符号检索 `GodGrowth`、`AllUserGrow`、`GrowthSupport`、`HelpGrowth` 未命中。该版提供可参考的档位保存和去重边界。
- **上游参照**。`ServerS4A21` `5ea893b6056426d3e0167963d229a2a7efb7376c` 以及 `Research/third-party-s4a21-v3.3/decompiled/DfoServer` 的协议枚举有这三个名字。查 SDK 源码／反编译树的注册、处理、构包、活动逻辑及精确族号，专题只见枚举。另有 `CharacterLevelUpRewardService` 和 `CharacterLevelUpRewardCoordinator` 消费升级记录，按奖励键、角色和等级去重落库，再发邮件及播报。这是可参考的通用升级发奖流程，两条专用参加和领奖协议仍缺对应处理。
- **CurrentImplementation**。主线 `ProtocolModule` 已接普通经验道具、升级券和账号成长胶囊。#88 的 [实机记录](../growth-capsule-88/live-acceptance.md) 覆盖 `0x025B` 所属账号胶囊。主线无 `0x0474`、`0x0477` 或 `NOTI 0x045F` 的专题处理、活动状态或发奖记录。

## 可独立实施的差额

经验胶囊 `10005046` 和 `490000626` 的 `[expPercentUp] 3`、Lv50–79 及 `[impossible contents] hardcore mode` 都可直接从开发 PVF 核对。复用 `PvfExperienceItemDefinitionSource`、`ExperienceItemDomainService` 和 `ExperienceItemRuleService`，在既有使用事务内，按物品声明读取当前角色模式并判定是否允许消耗。`CMD 0x001E` 与 `CMD 0x002C` 都通过该领域路径。拒绝保留物品和经验，普通角色仍使用原有经验计算与通知。此项复用当前数据库结构和协议注册。

原生预约窗口和胶囊许愿的活动 ID、角色或账号归属、时限和发奖方式继续等同一期证据。首版通过现有活动日历与邮箱提供独立的等级达成奖励。

## 原经验胶囊限制回归

- 专项 `Capsule_event_experience_items_obey_the_declared_character_mode` 使用开发 PVF 和隔离 SQLite。去掉模式判定时，普通角色两例通过，地狱模式两例误返回 `Used`。恢复判定后四例全部通过，核对返回结果、消费数量及持久经验。
- 完整解决方案构建无警告和错误。Infrastructure 定向用例 25 项、Application 定向用例 193 项、Networking 的 `GrowthCapsuleWireTests` 1 项全部通过。Application 包含专项四例、`IncreaseStatusIntegrationTests`、`UseStackableHandlerTests`、升级券、灵药、结婚胶囊和 CMD 架构守护。涉及真实 PVF 的既有经验用例使用正式建角会插入的 `character_condition` 行。构建和测试通过 `PVF_ARCHIVE_PATH` 读取 ClientStore 开发档案。
- 项目依赖检查通过。协议页保留原机器区，通过本地链接检查。本轮实机取证仍待安排。

## 原生协议取证顺序

1. 使用 ClientStore 为用户安排的隔离服务生成 `trace` 客户端，固定 DNF.exe、客户端与服务端 PVF 哈希、客户端区服和活动期次。用同一账号的活动角色和非活动角色分别采集选角、入城、回选和重登基线。现行开发档案可先验收首版及道具规则。
2. 若能复现「寻找胶囊宝宝」开放期，先观察一次原生救出和碎片入库。再由胶囊爸爸的许愿入口分别试 Lv49、50、79、80、地狱模式、碎片不足、临界经验上下两种角色。逐笔保存 `CMD 0x0474` 双向、经验同步、背包和邮寄，记录当日重复请求、跨日及停期结果。使用两期资料时分别采样。
3. 若能复现原生全民成长，先用一只新建角色和同账号旧角录选角活动入口、目标选择、确认与进城。分别记录未达档、升级达档、领奖与重复领奖，再切另一角色重登，最后观察活动结束。按方向采集 `0x045F`、`0x0477` 并同时核对 `0x0238`、`NOTI 0x01F1`，保存背包和邮件增量以定位各帧所对应的操作。
4. 验收当前局部修复时，在独立服给 Lv50 的普通角色和地狱模式角色各放入同一枚 3% 胶囊。普通角色右键后减一件，当前等级所需经验增加 3%。地狱模式角色保持经验、数量及冷却不变。再用 Lv49、Lv80 普通角色核对上下边界，并保存原生使用请求、结果和 `NOTI 0x0025`。
