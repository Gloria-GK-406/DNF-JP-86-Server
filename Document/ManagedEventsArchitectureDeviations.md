# Architecture Deviation Report: 托管活动模块

- Baseline map: [ManagedEventsArchitectureBaseline.md](ManagedEventsArchitectureBaseline.md)（base `221e58376`）
- Reviewed commit: `221e58376`
- Mode: full
- Not reviewed: 主干时机点内部实现、GM 前端、回归录制与守护测试（见基线）
- 复核：H 级条目经独立复核员尝试证伪，修正已并入

路径缩写：App = `Server/src/Dfo.Server.Application`，Ab = `Server/src/Dfo.Server.Abstractions`，Proto = `Server/src/Dfo.Server.Protocol/Game`。趋势区间 `ef6fb00eb..221e58376`（约 47 个活动 PR）。

## Summary

活动框架（声明、通用配置、开放判定、日历组帧、参与者锚点）承接良好。偏离集中在主干时机点：通关结算、NPC 商店、聊天、城镇 NPC 四处靠手写名单直接调用具体活动，且这些名单几乎全部在本区间内从零长出。最重的是通关结算：活动字段进入主干结果记录，刷新判断靠手写 OR 链，漏写不报错。其次是表层数据仍由每个活动手写（日历 51 处、NPC 23 段），以及“哪个活动控制哪个副本”存两份。

## Findings

### D-01 通关结算逐个调用活动，主干结果记录带活动字段

- Kind: trunk deviation + role-semantic leak + incomplete interface
- Baseline says: E6a 提供观察型／贡献型登记点；主干结果不出现活动字段；活动帧由活动参与者发出
- Actual: 构造函数注入约 20 个活动服务，调用签名 7 种以上，全部在写单元 `grant-clear-experience` 同事务内，顺序写死；`ClearExperienceResult` 含 `AttendanceChanged`、`FourDayChallengeChanged`、`GrowthEquipmentChanged`、`PairPuzzleChanged` 等；协议侧手写 OR 链决定刷新、手写回执数组
- Evidence: App/World/DungeonClearSettlementDomainService.cs:21-44,185-287；Ab/World/IDungeonClearSettlementDomainService.cs:18-28；Proto/DungeonClear/GameSetPlayResultCommandHandler.cs:203-205,282；GameSetPlayResultCommandHandler.Grant.cs:14
- Bypassed mechanism: 已有可靠领域事件订阅 `AddDomainSubscriber<TEvent, TSubscriber>(id, DomainEventDeliveryPolicy.Reliable)`，通关结算已在同事务发布 `DailyChallengeDungeonSettled`（:271，仅每日挑战订阅，App/Quests/QuestsRegistration.cs:61）；房间通关 `DungeonMapCleared` 已有任务、婚姻等 4 个订阅者。约 20 个活动无一走订阅
- Counter-evidence checked: TerraRace、CaptureAntonie、Despair 属副本玩法结果，不计；幸运星、公会三项是主干；`IDungeonBossClearHook` 按 `DungeonRunKind` 登记，只服务副本机制；`EventsAndNotifications.md` 未授权结果记录放活动标志；SlotMachine、Mahjong 丢弃返回值但其参与者只响应配置变更，未见漏刷新缺陷
- Change closure: 以 PairPuzzle（df8effbd6）为例需改 6 处；按活动名搜不到 4 处：调用应放入哪个过滤分组、OR 链、回执数组、Slice 中的刷新原因判断
- Trend: growing（区间起点 1 个活动 → 约 20 个；服务改 25 次，结果记录改 7 次）
- Severity: high — 主干路径，每个记进度的活动必改，且有编译不报错的漏改点；活动异常会回滚经验发放
- Confidence: confirmed
- Misplaced responsibility belongs in: E6a 登记点；活动帧归 E5

### D-02 NPC 商店逐个询问活动准入，两份名单已漂移

- Kind: trunk deviation + role-semantic leak + duplication（同生命周期被分开）
- Baseline says: 承接型按商店／NPC 键登记，宿主构建时校验唯一
- Actual: 注入约 18 个活动服务；购买以 `||` 串 17 个 `CanAccessShopAsync`，各活动遇非己 NPC 放行；查询购买次数另有 15 项名单；所有限购计数键经 `snorkeling.ScopePurchaseCounterAsync`；商店 175 的替代货币按 AdventurerTraining 写死；购买 CMD 有 Snorkeling 过期判定
- Evidence: App/Inventory/NpcShopDomainService.cs:32-46,61-82,221-235,282；NpcShopRuleService.cs:69-70；Proto/BuyItem/GameBuyItemCommand.cs:42；App/Events/Features/Farm/FarmDomainService.cs:34
- Counter-evidence checked: gothicParty、crane 依赖 shopId，查询缺它们是结构性的；crane 不是托管活动；BossTower、公会大厅是主干。mahjong 只进了购买名单（4ef50f71b），属遗漏，后果仅为查询多返回计数
- Change closure: 新增商店活动需同时改两份名单，已漏过一次
- Trend: growing（0 → 32 处调用，19 个合并改过）
- Severity: high — 两份同生命周期名单已漂移；主干计数键被单一活动接管
- Confidence: confirmed
- Misplaced responsibility belongs in: E6c 登记点（承接型 + 计数范围贡献）

### D-03 城镇 NPC 显隐为手写名册

- Kind: role-semantic leak + hidden channel
- Baseline says: NPC 点位是声明数据，框架按开放统一组帧；部署开关统一键约定
- Actual: 23 段活动判断、27 个依赖；部署开关 5 种来源（13 项集中开关记录、活动自身配置、服务 `.Enabled`、直接读 `IEventPersistence` 判断配置行存在、活动服务内部判定）；点位常量分散在 24 个文件
- Evidence: App/World/ActivityTownNpcDomainService.cs:9-12,30-123；App/World/DungeonContentsRegistration.cs:53-66
- Counter-evidence checked: `TownEventNpcVisibility.md` 要求“在活动所属玩法登记”，与代码相反，非刻意例外；改动集中、可搜索，未见缺陷
- Change closure: b6e6574a4（#597）：开关记录、构造参数、判断块、注册字符串键；从活动声明出发搜不到
- Trend: growing（区间内新建，22 个活动 PR 改过，36 次提交）
- Severity: high — 泄漏点持续增长，每个带 NPC 的活动必改；复核员认为可判中高，因无缺陷
- Confidence: confirmed
- Misplaced responsibility belongs in: A 层 NPC 声明 + E3 框架

### D-04 聊天按字符串前缀顺序分派活动

- Kind: trunk deviation + hidden channel + incomplete interface
- Baseline says: 承接型按指令键登记并校验唯一
- Actual: 注入约 14 个活动服务；13 个活动 14 个分支按序 if 匹配字符串前缀，另有 3 个活动 partial、7 个 `*Chat.cs`；截获位置不一致（YundyRun 在会话与长度检查之前，HugePumpkin 在会话检查之前）；开关判断各异；无唯一校验
- Evidence: Proto/SendChat/GameSendChatCommand.cs:67-83,95-106,134-214；Proto/SendChat/PhantomAnvilChat.cs:20
- Counter-evidence checked: 公会贡献、PublicUpgrade 是主干；`ChatPreSendChecks.Passes` 目前恒真、分支均限区域频道，故当前无行为差异，风险是潜在的
- Change closure: 新指令的优先级与所经检查取决于插入位置，搜索无法得知
- Trend: growing（13 个分支全部区间内新增；37 次提交；文件 7 → 19）
- Severity: high — 主干路径、持续增长、闭包依赖插入位置（复核员倾向中高，因暂无行为差异）
- Confidence: confirmed
- Misplaced responsibility belongs in: E6d 登记点

### D-05 道具使用与任务完成券写死活动分支，键不唯一

- Kind: trunk deviation + role-semantic leak + incomplete interface
- Baseline says: 承接型按物品 ID／动作码登记并校验唯一；主干结果不带活动字段
- Actual: 道具使用逐个尝试 LuckyBalloon、Bingo 的开盒；`ItemUseApplication` 带 `LuckyBalloon`、`BingoNative` 字段，主干 CMD 组活动帧；内容记录含 `BingoMaximumNumber`、`"[bingo]"`。完成券注入 7 个活动服务，动作码 switch 与常量在主干，0x83 由 Beanstalk 与 JewelryBattle 共用、靠物品检查决定归属；结果类型带活动字段
- Evidence: App/Inventory/ItemUseEffectDomainService.cs:36-39；Ab/Inventory/IItemUseEffects.cs:43-44；Proto/UseStackable/UseStackableSlice.cs:219-220；GameUseStackableCommand.cs:81-99,190；Proto/QuestClearCoupon/GameQuestClearCouponCommand.cs:48-50,89-105,276-288,424；QuestClearCouponSlice.cs:29-41
- Counter-evidence checked: 复活币、入场券、经验道具、StoryBook 等是主干；已有按物品 ID 登记的先例 `IPackageOpeningParticipant`，活动未用
- Trend: growing（完成券分支 10 → 17、活动服务 0 → 7）
- Severity: medium — 尚可搜索找全，但已出现键冲突，下一个盒子类活动会再加主干字段
- Confidence: confirmed
- Misplaced responsibility belongs in: E6e 登记点；活动帧归 E5／E2

### D-06 “活动控制哪个副本”存两份

- Kind: competing authority
- Baseline says: 活动声明受控内容一次，客户端投影与服务端准入同读
- Actual: 9 个声明的 `ScheduledTargets.Dungeons` 只用于客户端定时行；服务端准入由各副本服务另行 `IsOpenAsync<具体活动>`，副本服务因此认识具体活动
- Evidence: App/Events/EventManagementDomainService.cs:55-59；调用点 TauKingdomDomainService.cs:27、KronosDungeonDomainService.cs:25、KronosTicketRefillDomainService.cs:21、TownTransitDomainService.cs:63、MoroLaboratoryEntryDomainService.cs:33、MoroLaboratoryTestEntrance.cs:19、HerasDungeonDomainService.cs:30、SouthernDaleDomainService.cs:33、SouthernDaleQuestDomainService.cs:16、SealedTreasureDomainService.cs:22、BossTower/BossTowerDomainService.cs:104,319、GoldSilverHornDomainService.cs:39、GothicPartyDungeonDomainService.cs:48,89
- Counter-evidence checked: 两侧副本 ID 用同一常量，ID 本身不会分歧；分歧的是“哪个活动管哪个副本”的关系
- Trend: stable
- Severity: medium — 可出现客户端显示开放而服务端无对应准入，或反之（目前未见）
- Confidence: confirmed
- Misplaced responsibility belongs in: A 层受控内容声明 + E1 通用开放门

### D-07 “有效通关”判定散成多份

- Kind: duplication（observe → 倾向同生命周期）
- Actual: 基础判定（通关有效、非练习、普通副本、本人参与）至少 5 种写法，一半在主干、一半在活动；四日挑战在经验发放里另判一次；唯一的通关事件 `DailyChallengeDungeonSettled` 以消费者命名，且发布条件与上述口径又不同
- Evidence: DungeonClearSettlementDomainService.cs:190,211,214,230,262；Bingo/BingoRuleService.cs:74-77；GrowthEquipmentDomainService.cs:117-120；RecommendedClearDomainService.cs:19-21；FarmRuleService.cs:35-37；Characters/CharacterExperienceAwardDomainService.cs:34-36；Ab/Quests/IDailyChallengeDomainService.cs:27
- Counter-evidence checked: 推荐等级、消耗疲劳等附加条件是合理的活动差异
- Severity: medium — 基础口径一变需改十来处
- Confidence: likely
- Misplaced responsibility belongs in: E6a 发布判定好的通关事实

### D-08 经验、疲劳、强化中的活动渗入（含 HotTime 绕过锚点）

- Kind: role-semantic leak + incomplete interface
- Actual: 疲劳服务注入 HotTime 具体类，疲劳结果记录带 `HotTimeConsumed`；HotTime 直接注入地图载入、状态刷新、选择地下城、入场阶段四处协议代码（E2 缺“疲劳变化”时机）；经验发放引用 FourDayChallenge；强化服务按序问 PhantomAnvil、按道具识别 GrowthEquipment、含 `EquipmentReinforcementMode.PhantomAnvil`；强化 CMD 同事务观察 PhoenixWeapon 并发其面板；传送 CMD 写死 PhantomAnvil 物品 ID
- Evidence: App/Characters/CharacterFatigueDomainService.cs:14,36,74-75；Ab/Characters/ICharacterFatigueDomainService.cs:10,16；App/World/DungeonFatigueCosts.cs:43；App/World/ExperienceBenefitSources.cs:111；App/Inventory/EquipmentReinforcementDomainService.cs:30,32,62,69,187；Proto/ReinforceItem/GameReinforceItemCommand.cs:30,84-86,112-113；Proto/Teleport/TeleportSlice.cs:60,178；Proto/GameMapLoadingCommandHandler.cs:209；Proto/StateSynchronization/SelectedSessionRefreshCommands.cs:133；Proto/DungeonEntry/GameSelectDungeonCommand.cs:93；Proto/DungeonEntry/DungeonEntryCommandPhases.cs:324
- Counter-evidence checked: 经验来源已走通用 `IGameplayBenefitSource`，只是实现放在主干文件；DropRate、UnlimitedFatigue 经玩法参数接入有文档记录（`掉落抽取倍率.md`），不计
- Change closure: #604 同时改疲劳记录、疲劳服务、疲劳消耗、经验来源、结算 5 个主干文件
- Severity: medium
- Confidence: confirmed
- Misplaced responsibility belongs in: E6h 贡献／承接登记点；E2 时机锚点

### D-09 任务系统写死成长支援救援任务

- Kind: role-semantic leak + incomplete interface
- Actual: 5 处比对 `GrowthSupportRescueRuleService.QuestId`；活动事实进入主干任务进度类型与世界入场记录（同类还有 RoundTable 字段）
- Evidence: App/Quests/QuestAcceptanceDomainService.cs:35；QuestAvailabilityRuleService.cs:130；QuestObjectiveAuthority.cs:126；QuestTriggerDomainService.cs:43；App/Settlement/QuestCompletionSettlementService.cs:68；Ab/Quests/QuestProgressFacts.cs:27；App/World/MonsterDeathDomainService.cs:60-61；Data/World/WorldEntryModels.cs:56-57；App/Effects/ReplayStateDomainService.cs:45,156-157
- Severity: medium — 任务系统无按任务 ID 登记的入口
- Confidence: confirmed
- Misplaced responsibility belongs in: E6f

### D-10 城镇切区与入场落点写死具体活动

- Kind: trunk deviation + role-semantic leak
- Actual: 切区写死 AdventurerTraining、Farm、Kronos、ThreeKingdoms；入场落点拒绝原因枚举含活动专属值；入场路由在 :64 把副本运行交给活动服务 `training.EnterVacationAsync`，方向与 D-ME1 相反
- Evidence: App/World/TownTransitDomainService.cs:51-93,128,277；EntryPlacementRuleService.cs:89,108；Ab/World/IEntryPlacementRuleService.cs:19+；DungeonEntryRoutingDomainService.cs:64
- Counter-evidence checked: 入场路由其余部分按副本分派，属副本机制
- Trend: 切区 10 次、入场路由 15 次改动
- Severity: medium
- Confidence: confirmed
- Misplaced responsibility belongs in: E6g；Kronos、ThreeKingdoms 部分并入 D-06

### D-11 掉落：LuckyBalloon 绕开已有贡献接口

- Kind: trunk deviation
- Actual: 4 个活动走 `IWorldDropContribution`，LuckyBalloon 写死在掉落服务；贡献之间无显式顺序与合成规则；接口为 internal
- Evidence: App/World/MonsterDropDomainService.cs:31,46-48,62-64；WorldDropRuleService.cs:8
- Severity: medium（孤立，闭包容易）
- Confidence: confirmed
- Misplaced responsibility belongs in: E6b

### D-12 日历表层由每个活动手写，另有第二条写入路径

- Kind: trunk deviation（迁移残留）+ duplication（同生命周期被分开）
- Actual: 51 处 `ProjectInfo`，形态 7 类，约 37 处（73%）可纯数据化，14 处需动态；`IEventInfoEntryDomainService` 绕过声明直写日历（PcRoomTimePoint 托管活动、AntonRaid 非活动）
- Evidence: App/World/SharedEntranceEventInfo.cs:9；App/Events/EventManagementDomainService.cs:85-98；App/Events/Features/PcRoomTimePoint/PcRoomTimePointDomainService.cs:16；App/ApplicationModule.cs:193
- Counter-evidence checked: `ManagedEvents.md` 把 `ProjectInfo` 列为现行能力；基线已标迁移中；PcRoomTimePoint 按账号过滤，确需动态
- Severity: medium — 限于活动自身文件
- Confidence: confirmed
- Misplaced responsibility belongs in: A 层日历声明 + E2

### D-13 标题与说明不只来自 GM 配置

- Kind: competing authority
- Actual: 8 处由代码生成或改写标题、说明（DropRate、DailyBossTower、GrowthSupport、Fishing、DiceBoard、FatigueReward、HotTime、RecommendedClear）
- Evidence: App/World/DropRateEvent.cs:19；App/Events/Features/HotTime/HotTimeEvent.cs:21-23
- Severity: medium
- Confidence: confirmed
- Misplaced responsibility belongs in: E1（GM 配置）；按参数拼接归可选动态提供者

### D-14 活动声明散在 World 等目录，部分与副本机制同文件

- Kind: duplication（不同生命周期被合并）
- Actual: World 21 个、Characters 2 个、Guilds 1 个声明；4 个声明与副本机制同文件；`DropRateEvent` 是效果叠加不是副本；`Abstractions/Events` 根混入 `Fishing.cs`、`HotDealContracts.cs`、`PhantomAnvil.cs`
- Evidence: App/World/GothicPartyDungeonDomainService.cs:23；RoundTableDungeonRuleService.cs:83；TerraRaceDomainService.cs:26,155；ThreeKingdomsDungeonRuleService.cs:91
- Counter-evidence checked: `ManagedEvents.md` 第 1 步“在玩法所属领域实现声明”与 D-ME3 冲突，属迁移残留
- Severity: medium
- Confidence: confirmed
- Misplaced responsibility belongs in: E4 `Events/Features/<活动>`

### D-15 活动登记入口形态不统一

- Kind: trunk deviation
- Actual: 至少 6 种：活动目录 `Add*()` 约 29、`XxxEvent.Register` 3、全限定静态调用 1、`ApplicationModule` 内联 1、`DungeonContentsRegistration` 内联 19（含 Features 下的 Beanstalk）、其他领域登记或服务文件 7
- Evidence: App/ApplicationModule.cs:105-135；App/World/DungeonContentsRegistration.cs:31-101
- Trend: `DungeonContentsRegistration` 47、`ProtocolModule` 42、`ApplicationModule` 41 次提交
- Severity: medium
- Confidence: confirmed
- Misplaced responsibility belongs in: E7

### D-16 主干入场槽位目录按活动命名

- Kind: role-semantic leak
- Actual: 入场槽位目录有 10 个以活动命名的槽位；8 个是登录观察型（基线允许的接缝用法），发展示帧的只有 HotDeal、Sao 与 Fishing 补发库存帧
- Evidence: Proto/SelectCharacter/Entry/SessionEntrySlots.cs:164-234
- Severity: medium
- Confidence: confirmed
- Misplaced responsibility belongs in: E6k 登记接缝（槽位不应以具体活动命名）；展示帧归 E2 锚点

### D-17 活动面向客户端的编号命名分歧

- Kind: divergent naming
- Actual: “客户端可见编号”有 12 个以上名称（NativeEventId、NativeHudEventId、WindowEventId、VisibilityEventId、NpcVisibilityEventId、ClientVisibilityEventId、ClientEntryEventId、ShopVisibilityEventId 等），另有字面量 2290、69；`EventId` 同时指托管活动 ID 与客户端编号
- Evidence: App/Events/Features/HotDeal/HotDealRegistration.cs:38；Ab/Events/PhantomAnvil.cs:30
- Severity: medium — 搜索漏命中
- Confidence: confirmed
- Misplaced responsibility belongs in: A 层（统一的客户端编号声明）

### D-18 低严重度汇总

| # | 内容 | Kind | Evidence |
|---|---|---|---|
| a | 刷新信号种类用字符串，`"day-reset"` 与 `"daily-reset"` 并存；3 个参与者不看 ID 与种类一律丢弃 | hidden channel | App/Events/Features/PhantomAnvil/PhantomAnvilDailyRefresh.cs:22；Proto/FourDayChallenge/FourDayChallengeSlice.cs:135 |
| b | 参与者锚点在登记时声明、在 `ComposeAsync` 再算一次；两个 Slice 写不带默认分支的穷尽 switch，新增时机被迫改动（#608） | duplication | Proto/Beanstalk/BeanstalkSlice.cs、FourDayChallengeSlice.cs |
| c | 配置键分歧：`SheepFarm:` 对应 Farm；Fishing、Bingo 开关互相回退；`GrowthSupport:EnableTownNpc` 读两次 | divergent naming | App/Events/Features/Fishing/FishingEvent.cs:39-40 |
| d | `GetEventInfoListAsync` 公开但无外部调用者 | hollow abstraction | Ab/Events |

## Baseline Issues

- 日历贡献实为 51 处（基线写约 40）；NPC 部署开关来源 5 种（写 4 种）。
- 走 `ISessionEntryParticipant` 的活动为 10 个，多数是合法的登录观察型接缝；基线“约 8 个活动改走通用入场参与者”的迁移方向需收窄为“展示帧走 E2 锚点，登录观察可走 E6k 登记”。
- E6i `DungeonRunStore` 按活动命名的 partial 均按 `DungeonRunMode`／`ModeState` 划分，属副本机制（D-ME1），应从 Suspected 中移除。
- Phoenix 渗入在强化 CMD（协议侧），不在强化领域服务。
- `ManagedEvents.md` 第 1、3 步与 `TownEventNpcVisibility.md` 的登记位置描述与 D-ME3 不一致，需同步。

## Decisions Requested

| Finding | 建议处置 |
|---|---|
| D-01～D-05 | address now（进入重构方案） |
| D-06～D-17 | address now，排在 D-01～D-05 之后 |
| D-18 | 随相关任务顺手处理 |
| Baseline Issues | 更新基线与文档 |
