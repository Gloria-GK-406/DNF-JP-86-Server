# A21 角色／职业成长支援活动（#531）

核对基线 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。GitHub #531 为开放，无评论或登记的前置依赖，时间线只见总单 #547 的引用。远端分支、PR 搜索及本地历史未找到 #531 的既有专用实现。前项 #525 跟踪跳级建角，检查时其本地分支仍指向同一主线基线。两项协议和角色资格的联动待证，目前无需集成 #525。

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

专题玩法需等同一期证据补齐后才确定活动 ID、角色或账号归属、时限和发奖方式。可复用 `ManagedEvents` 的活动期次及刷新锚点、既有角色升级和邮件或背包结算。优惠资源、碎片来源、预约和领取状态分别由各专题维护。角色升级和奖励状态随同一玩法工作单元提交，通知在提交后投影。

## 本地验证

- 专项 `Capsule_event_experience_items_obey_the_declared_character_mode` 使用开发 PVF 和隔离 SQLite。去掉模式判定时，普通角色两例通过，地狱模式两例误返回 `Used`。恢复判定后四例全部通过，核对返回结果、消费数量及持久经验。
- 完整解决方案构建无警告和错误。Infrastructure 定向用例 25 项、Application 定向用例 193 项、Networking 的 `GrowthCapsuleWireTests` 1 项全部通过。Application 包含专项四例、`IncreaseStatusIntegrationTests`、`UseStackableHandlerTests`、升级券、灵药、结婚胶囊和 CMD 架构守护。涉及真实 PVF 的既有经验用例使用正式建角会插入的 `character_condition` 行。构建和测试通过 `PVF_ARCHIVE_PATH` 读取 ClientStore 开发档案。
- 项目依赖检查通过。协议页保留原机器区，通过本地链接检查。本轮实机取证仍待安排。

## 实机取证顺序

1. 使用 ClientStore 为用户安排的隔离服务生成 `trace` 客户端，固定 DNF.exe、客户端与服务端 PVF 哈希、客户端区服和活动期次。用同一账号的活动角色和非活动角色分别采集选角、入城、回选和重登基线。拿不到历史启用期环境时，现行 dev 只用于核普通入口及本轮道具回归。
2. 若能复现「寻找胶囊宝宝」开放期，先观察一次原生救出和碎片入库。再由胶囊爸爸的许愿入口分别试 Lv49、50、79、80、地狱模式、碎片不足、临界经验上下两种角色。逐笔保存 `CMD 0x0474` 双向、经验同步、背包和邮寄，记录当日重复请求、跨日及停期结果。使用两期资料时分别采样。
3. 若能复现原生全民成长，先用一只新建角色和同账号旧角录选角活动入口、目标选择、确认与进城。分别记录未达档、升级达档、领奖与重复领奖，再切另一角色重登，最后观察活动结束。按方向采集 `0x045F`、`0x0477` 并同时核对 `0x0238`、`NOTI 0x01F1`，保存背包和邮件增量以定位各帧所对应的操作。
4. 验收当前局部修复时，在独立服给 Lv50 的普通角色和地狱模式角色各放入同一枚 3% 胶囊。普通角色右键后减一件，当前等级所需经验增加 3%。地狱模式角色保持经验、数量及冷却不变。再用 Lv49、Lv80 普通角色核对上下边界，并保存原生使用请求、结果和 `NOTI 0x0025`。
