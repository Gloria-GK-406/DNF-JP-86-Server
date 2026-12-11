# 托管活动开发指南

托管活动是由 GM 配置有效期和启停、由服务端按查询时刻判定开放的运营功能，例如周签到、骑士马战和定时副本入口。角色在交易、副本或决斗中的运行态占用由 [角色活动准入](CurrentCharacterFacts.md#活动准入与同频道) 管理。

## 新增托管活动

1. 在 `Application/Events/Features/<活动>/` 中实现 `IManagedEventDeclaration`。在 `Definition` 中定义唯一的数字 `EventId`、稳定的 `TypeKey`、初始配置和 `SupportsNewSeason`。消费者通过 `Definition.EventId` 引用编号，活动自身玩法用 `IEventManagementDomainService.IsOpenAsync<TDeclaration>` 判定开放。随活动开放的副本、任务和城镇写进 `ControlledContent`，内容服务按内容 ID 查询 `IContentGate`，不引用活动。
2. 仅实现所需的可选能力。宿主构建时读取声明、检查配置并验证 ID、类型键及各类定时行的顺序无冲突。
3. 主干事实发生后才记的进度，订阅主干发布的事实，在提交后的独立事务中处理：通关后进度用 `AddManagedEventClearProgress<TEvent, TSubscriber>()`，其他事实订阅对应的领域事件（可靠投递）。需要在主干流程中参与时，在机制的登记点上登记，见 [扩展点](#扩展点)。
4. 在活动目录的 `<活动>Registration.cs` 中提供 `Add<活动>()`，其中调用一次 `services.AddManagedEvent<YourEvent>()` 并登记活动服务；领域的登记文件只调用它。公用列表、变更和基础投影从登记读取贡献。活动的契约、存储、协议切片与内容源分别放在 `Abstractions/Events/Features/<活动>`、`Persistence/Events/Features/<活动>`、`Protocol/Game/<活动>` 与 `Infrastructure/Content/Pvf<活动>*`，公共文件留在框架目录。
   - 活动借用副本等主干机制时，机制留在所属领域，活动只在机制的登记点上声明自己的部分（见 [扩展点](#扩展点)）。活动目录不得与机制的协议目录同名，否则机制的协议文件会被当作活动文件；副本入口类活动的目录取 `<机制>Entrance`。
   - `ManagedEventTrunkIsolationArchitectureTests` 守护三条规则：主干代码（活动目录、Host 与 `*Registration.cs`／`*Module.cs` 组合登记以外）不得引用具体活动；`IManagedEventDeclaration` 的实现只能位于 `Application/Events/Features/`；该目录下每个活动目录都有 `<活动>Registration.cs`，其中声明扩展方法 `Add<活动>(this IServiceCollection …)`。
5. 需要专属协议帧时，在玩法对应的 Protocol 切片登记编码器和一个 `IManagedEventClientParticipant`，为所用锚点声明各自的顺序。
6. 重新生成类型清单 `Web/gm-admin/src/events/managed-event-types.json` 并运行前端测试；每新增或修改一个声明都必须做这一步，清单过期时 `ManagedEventTypeManifestTests` 会失败。需要标签、专属设置页或参数编辑器时，再按类型键接入 GM 页面登记表。具体入口见 [GM 活动页面](gm-web-admin.md#托管活动)。比武轮次等玩法专属 HTTP 接口沿用现有 GM 路由方式，在 `GmWebModule` 登记玩法端点，并绑定相应的 `HttpRouteOperation`。玩法端点归入 `GmWeb/ManagedEvents/Features/<玩法>`。
7. 用隔离宿主测试公共管理和专属贡献。最小示例见 [ManagedEventExtensionTests](../Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline/ManagedEventExtensionTests.cs)，其中声明带一个 JSON 参数、一个定时副本和一个入场／刷新参与者。测试通过 GM HTTP 配置、拒绝非法参数和启停，经选角和刷新验证帧及锚点。

| 声明能力 | 提供内容 |
|---|---|
| `IManagedEventParameters` | 校验、规范化提交的 JSON，定义向 GM 返回的参数。默认值存于初始配置 |
| `IManagedEventActivationCheck` | 解释本活动能否启用，可提供启用时冻结的内部状态 |
| `IManagedEventConfigurationConstraint` | 在当前期次改期前执行专属约束。可读取世界状态，例如签到进度 |
| `Definition.Calendar` | 活动开放时可能发送的全部 EVENT_INFO 行，由框架生成：详细行可改写客户端编号、带链接键和客户端设置；无详情行不发送标题与说明；标记行（`ManagedEventCalendarRow.Marker`）只告诉客户端该编号开放，并清空公告。详细行编号只属于一个活动，标记行编号可由多个活动共用 |
| `Definition.ScheduledTargets` | 定时行在各帧类型中的独立顺序。`DungeonOrder`、`QuestOrder` 按声明顺序发送 `ControlledContent` 中的全部副本或任务，ID 不再重复书写；`Activities` 列出（类别，内容）对。关闭时仍发送关闭状态 |
| `Definition.TownNpcs` | 由框架经 `0x027F` 放置的城镇 NPC，按活动开放状态显隐。地图或其 `(r)`／`(f)` 变体已有同一静态点位时不放置。同一城镇区域的同一 NPC 只属于一个活动 |
| `Definition.TownNpcsAwaitConfiguration` | 本活动及 `TownNpcsOpenWith` 中的活动都从未保存过 GM 配置时，框架不下发该活动的点位，保留 PVF 或客户端的原有显示 |
| `Definition.TownNpcsOpenWith` | 共用同一 NPC 的其他活动 ID。点位只由本活动声明，其中任一活动开放时显示，任一活动变更都会刷新；引用的活动必须已登记 |
| `Definition.ControlledContent` | 随活动开放的副本、任务和城镇 ID，是服务端准入的唯一来源：内容服务经 `IContentGate.IsAvailableAsync` 查询，客户端定时行也从这里生成。每个 ID 只属于一个活动，宿主构建时校验；未被任何活动控制的内容始终开放。入场以外的查询（剩余次数、活动商店）用同一活动内任一受控内容代表，由内容所属规则服务提供 |
| `Definition.Deployment` | 部署分节名（PascalCase，全局唯一）及可单独关闭的表层，开关键为 `<分节>:Enable<表层>`，未配置时关闭。`Fallbacks` 可为表层指定同分节的另一个键，主键未配置时读取它 |
| `IManagedEventDynamicSurface` | 依赖配置或内容的表层部分：按部署或参数从声明的日历行中选择，并改写说明或客户端设置；只对部分账号开放的活动（如网吧资格）用 `ShowsCalendarTo` 限定收到日历行的账号；城镇 NPC 的额外内容前提，以及从内容解析出的额外点位。会出现的客户端编号都在 `Calendar` 中声明，宿主构建时按声明校验归属 |
| `ManagedEventEvidence` | 日历行、NPC 点位可选登记所依赖客户端信号的证据等级，等级定义见 [协议知识库](../protocol/README.md#证据等级)；未登记时为空 |

## 城镇活动 NPC 显隐

新增或调整活动 NPC 时，按专项规范选择放置方式，接入活动状态并验收。 [城镇活动 NPC 显隐规范](TownEventNpcVisibility.md)

## 回归录制

`ManagedEventBaselineTests` 的五份录制保护既有活动的线上字节、GM 行为和有效玩法参数。全关、全开和单开场景只配置录制覆盖的活动，其他登记保持出厂关闭。新增出厂关闭的活动通常无需更新原录制。

新增活动若引入定时状态行或其他关闭时也发送的帧，会改变原场景的线上字节。确认变更符合预期后，从仓库根目录显式重录。对既有活动的有意行为变更也执行同一命令。

```bash
UPDATE_MANAGED_EVENT_BASELINE=1 dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --filter 'FullyQualifiedName~ManagedEventBaselineTests'
```

默认运行只比较录制。重录后逐行审阅 diff，核对预期变化后再提交。新活动引入独立的 GM 校验、有效参数、专属帧或刷新时机时，补充覆盖这些行为的专属场景。若活动需要出厂启用，先明确把该默认状态纳入录制覆盖，再重录。

## 通用变更与开放

`ManagedEventConfigurationDomainService` 在可写事务内校验修订号，统一处理配置、新建期次、启用和停用，保存递增修订号、修改人和时间。新建期次生成新期次键并默认停用，清除上一期冻结的内部状态。配置当前期次时执行声明提供的改期约束。

有效期须成对提交、开始早于结束，且落在协议可表达的 Unix 秒范围内。展示字段去掉首尾空白，标题 1–80、短名 1–40、说明 0–1000、开始与结束公告各 0–200 个 .NET 字符单位。拒绝空字符和无法以 UTF-8 编码的值。停用和常规启用请求只携带动作、活动 ID 和修订号。变更中出现未声明的专属参数、夹带不受支持的启停字段、缺少有效期的常规启用请求或不可用规则时，统一拒绝。周签到与比武也遵循这些检查。

声明 `DefaultNewSeasonDurationDays` 的活动从停用状态启用时，新建期次、设定有效期和冻结规则在同一事务提交。GM 页面可提交完整的起止时间。仅携带启用动作时，如有未使用且尚未过期的配置有效期则沿用，否则用服务端当前时间和声明的默认天数。默认保留旧期次玩法数据。需要清理旧进度的活动通过 `IManagedEventSeasonReset` 在换期事务中清理自己的记录，已发奖励仍按原来的归属保存。

`IEventPeriodRuleService` 计算包含开始、排除结束的有效区间。开放判断还检查声明是否可用。通知协调进度与玩法实际生效分开，见 [托管活动通知](EventsAndNotifications.md#托管活动通知)。

## 扩展点

活动接入主干只有四类方式，主干不引用具体活动：

| 类型 | 用途 | 契约 |
|---|---|---|
| 纯声明 | 身份、日历、定时行、城镇 NPC、受控内容、部署开关 | 写在声明的 `Definition` 中，框架按开放状态执行，见上文声明能力表 |
| 事件吸收（观察型） | 主干事实发生后记本活动的进度 | 主干发布判定好的事实，活动在提交后的独立事务中处理；活动失败不回滚主干 |
| 登记贡献型 | 往主干结果中追加（奖励、掉落、收益、豁免、期次） | 在主干事务内返回通用贡献，合成与顺序由机制规定 |
| 登记认领型 | 认领一个请求（指令、物品、NPC、任务、城镇、副本） | 按键登记，键全局唯一，重复登记多数在宿主构建时失败；认领方负责完整处理。装备强化没有键，按登记顺序询问，第一个认领目标的参与者处理 |

活动借用原生机制时，在该机制提供的登记点上声明自己的部分。登记写在活动自己的 `<活动>Registration.cs` 中，与活动服务的登记放在一起。

| 机制 | 类型 | 登记点 | 键与唯一性 | 活动提供 |
|---|---|---|---|---|
| 通关结算奖励 | 贡献 | `IDungeonClearRewardContribution` | 按 `Order` 排序 | 结算事务内发放并返回物品回执 |
| 通关后进度 | 观察 | `AddManagedEventClearProgress<TEvent, TSubscriber>()` | 每个活动一个可靠订阅者 | 接受条件与记录，见 [托管活动通知](EventsAndNotifications.md#托管活动通知) |
| NPC 商店准入 | 认领 | `AddNpcShopParticipant<TOwner>(npcIds, shopIds, admits)`，或实现 `INpcShopParticipant` | NPC ID 与商店 ID 各自全局唯一，重复登记在构建登记表时失败 | 准入判定；需要时声明拒绝过期请求 |
| NPC 商店限购计数 | 认领 | `INpcShopCounterScope` | 按 NPC ID 唯一 | 改写计数键，例如按期次分开 |
| NPC 商店替代货币 | 认领 | `INpcShopPriceContribution` | 按 NPC ID 与商店 ID 唯一 | 某种材料可由另一物品代付 |
| 区域聊天指令 | 认领 | 实现 `IChatCommandParticipant`，在活动协议切片中 `AddChatCommand<T>()` | 指令词（行首第一个词，不区分大小写）全局唯一，重复登记在构建分派表时失败 | 截获阶段与指令处理；不属于本指令的写法返回 null，按普通聊天发送 |
| 背包使用道具 | 认领 | 实现 `IStackableUseParticipant`，`AddStackableUseParticipant<T>()` | 按物品 ID 全局唯一，重复登记在构建登记表时失败 | 使用效果与扣除；需要额外帧时返回自己的 `ItemUseOutcome` 子类型 |
| 道具使用结果帧 | 认领 | 实现 `IStackableUseOutcomeFrames`，在活动协议切片中 `AddStackableUseOutcomeFrames<T>()` | 按结果类型唯一；每个 `ItemUseOutcome` 子类型都必须有登记，由登记测试守护 | 回包之后的帧，可保留、追加或替换普通的背包帧 |
| 堆叠动作（CMD 0x0204） | 认领 | 实现 `IQuestClearCouponAction`，在活动协议切片中 `AddQuestClearCouponAction<T>()` | 按动作码唯一；共用动作码时由次要方按来源物品 ID 认领，物品认领优先；不得与主干自己判定的动作码重叠 | 写单元内的结算、操作数校验、失败错误码与提交后的回包 |
| NPC 传送落点 | 认领 | 实现 `INpcTeleportDestination`，`AddNpcTeleportDestination<T>()` | 按 NPC ID 全局唯一，重复登记在构建登记表时失败 | 在活动开放、NPC 可放置时给出 NPC 旁的落点，否则返回 null |
| 活动城镇 | 认领 | 实现 `ITownAccessParticipant`，`AddTownAccess<T>(TownAccessRules)` 登记 | 按城镇 ID 唯一；参与者与规则成对登记，缺一或重复在构建登记表时失败 | 进入（含城内移动）与离开的准入，拒绝时给出提示文字；规则声明返回点、同城可见与按账号分实例 |
| 活动任务规则 | 认领 | 实现 `IQuestRuleParticipant`，`AddQuestRule<T>()` 登记 | 按任务 ID 唯一，重复登记在构建登记表时失败 | 是否可见（取代目录的 NPC 曝光）、接受地点、客户端上报、服务端事实推进与交付时的领取；登记的任务由服务端计数 |
| 副本入场路由 | 认领 | 实现 `IDungeonEntryRoute`，`TryAddEnumerable` 登记 | 按副本 ID 唯一，重复登记在构建路由时失败 | 城镇选择的授权与入场；路由排在主干自行处理的副本种类之后、遗迹之前 |
| 回放状态 | 认领 | 实现 `IManagedEventReplayParticipant`，`TryAddEnumerable` 登记；协议切片继承 `ManagedEventReplayStateFrames<TState>`，`AddManagedEventReplayFrames<T>()` 登记 | 按状态类型唯一，重复登记在构建登记表时失败；回放快照带出未登记帧的状态时投影失败 | 请求 `ReplayProjectionNeeds.ManagedEventStates` 时提供本活动的状态（`ManagedEventReplayState` 子类型），协议切片按它组帧 |
| 疲劳消耗豁免 | 贡献 | 实现 `IFatigueConsumptionWaiver`，`TryAddEnumerable` 登记 | 不需唯一；任一豁免生效即不扣疲劳 | 自己的生效判定，例如活动期间 |
| 首领塔结算 | 贡献 | 实现 `IBossTowerCompletionParticipant`，`AddSingleton` 登记 | 不需唯一；按登记顺序在每名成员的塔结算奖励之后调用 | 在塔结算事务内追加本活动的奖励；失败会回滚整次结算 |
| SAO 塔期次 | 贡献 | 实现 `ISaoTowerSeasonSource`，`TryAddEnumerable` 登记 | 不需唯一；取第一个给出开放期次的来源，没有则塔关闭 | 当前开放的期次；塔的进度按期次保存，新期次从第一层开始 |
| 捕获目标任务 | 贡献 | 实现 `ICaptureObjectMissionSource`，`AddSingleton` 登记 | 至多一个来源，客户端只配置一个任务；多于一个时构建失败 | 普通副本开局时是否出任务及目标、奖励行；任务成功时在结算事务内发放奖励。目标投放、捕获判定、时限与 `0x0266`/`0x0267` 帧由副本机制负责 |
| 手动地狱入场优惠 | 贡献 | 实现 `IHellEntryOfferSource`，`TryAddEnumerable` 登记 | 取第一个给出优惠的来源 | 一种额外门票（排在免费券之后）及是否减半邀请函；采用的优惠记在入场计划上，供结算时识别 |
| 幸运角色期次 | 贡献 | 实现 `ILuckyCharacterPeriodSource`，`TryAddSingleton` 登记 | 恰好一个来源 | 当前期次的修订号与幸运职业；选角列表、入场与回城的投影、福利与疲劳燃烧由幸运角色机制负责 |
| 装备强化 | 认领 | 实现 `IEquipmentReinforcementParticipant`，`TryAddEnumerable` 登记 | 按登记顺序询问；第一个认领目标的参与者决定结果 | 在强化事务内认领自己的强化目标并按自己的规则结算，或拒绝某种材料用于该目标 |
| 强化后进度 | 观察 | 订阅 `EquipmentReinforced`（可靠投递） | 每个活动一个订阅者 | 提交后按物品标识重读装备并记录；需要刷新时发本活动的 `EventSignal` |
| 活动强化券内容 | 认领 | 实现 `IPvfUpgradeTicketReader`（Infrastructure），`TryAddEnumerable` 登记 | 按物品 ID 唯一，重复登记在构建强化内容源时失败 | 读取只有本活动内容描述的强化券定义 |
| 世界掉落 | 贡献 | 实现 `IWorldDropContribution`，`AddSingleton` 登记 | 不需唯一；按声明的 `Position` 与登记顺序并入地面掉落 | 本活动的掉落，各自使用独立种子；只追加，不改动其他来源 |
| 玩法收益 | 贡献 | 实现 `IGameplayBenefitSource<TContext>`，`TryAddEnumerable` 登记 | 不需唯一；收益按上下文类型合成 | 从自有状态读出的收益，例如副本经验加成、全局掉率 |
| 疲劳消耗 | 贡献 | 实现 `IFatigueSpendParticipant`，`TryAddEnumerable` 登记 | 不需唯一；至多一个参与者给出客户端的燃烧进度 | 在扣除事务内返还部分疲劳并记录自己的进度 |
| 经验发放 | 观察 | 实现 `IExperienceAwardObserver`，`AddSingleton` 登记 | 不需唯一 | 在发放事务内、等级变化之后记录自己的进度，不改动发放结果 |
| 礼包开启 | 认领 | 实现 `IPackageOpeningParticipant`，`AddSingleton` 登记 | 按来源物品 ID 唯一；重复时开启该礼包失败 | 在开启写单元内改写发放内容与投递方式，并按实际回执完成自己的记录 |
| 副本首领通关 | 贡献 | 实现 `IDungeonBossClearHook`，`AddSingleton` 登记 | 按 `DungeonRunKind` 至多一个，种类集合见 [地下城玩法种类](DungeonRunKinds.md) | 该玩法种类的首领通关奖励，与击杀同事务提交或回滚 |
| 选角入场 | 贡献 | 实现 `ISessionEntryParticipant`，按 `SessionEntrySlots` 选槽位登记 | 按槽位编排，见下文选角入场说明 | 登录记录、登录发放与寄信等入场写入；只展示的帧改用客户端参与者 |

聊天指令只处理不带物品链接的区域聊天。截获阶段在登记处声明：`BeforeChecks` 在会话、长度与发送前检查之前，指令自己检查会话，目前只有勇士酷跑使用；`AfterChecks` 在这些检查之后。分派按去掉首尾空白后的第一个词查表，各指令再按自己的语法解析。

背包使用道具先问物品的登记方，再走复活币、入场券、经验道具等主干道具。登记方返回的 `ItemUseOutcome` 由主干原样带到协议层，再交给同类型的结果帧登记方；主干不读取其内容。

堆叠动作在动作码分派之前先判定史诗之路入场券（按物品认领，仍在主干入场券服务中）。动作码有登记方时，操作数校验、写单元名、失败错误码与回包都由登记方决定；主干不再为这些动作码保留常量或分支。0x83 由豆茎拥有，宝石对战按碎片物品 ID 认领。

登记了规则的任务，可见性只看参与者的回答，世界内容主体以 `RegisteredQuestOffers` 携带全部登记任务的当前答案；没有角色的主体一律不可见。客户端上报先交参与者处理，参与者不认领时按服务端计数回答已存值。服务端事实（如 `QuestPlacedObjectDestroyed`：副本放置规则在运行时放入的物件被破坏）在主干处理后逐个交给参与者，参与者返回的进度变化并入同一份进度报告。

活动城镇的准入在主干城镇规则之前判定：落点在该城镇时问它的进入准入（含城内移动），从该城镇去别处时问它的离开准入，并传入角色已存的返回点。拒绝原因统一为 `TownCrossingRefusal.TownAccess`，提示文字由参与者给出。返回点、同城可见与分实例是不依赖任何服务的固定规则 `TownAccessRules`，只由入场落点规则服务解释（`StoredPositionAfterCrossing`、`AreaInstance`、`SharesTownPresenceAsync`），城镇切换等业务服务只传入位置与账号并执行结果。入场落点规则被角色持久化依赖，只读这张规则表，不解析参与者，避免依赖循环。

选角入场的槽位按时机与边界命名，不按活动命名：活动记录登录放在发布前的 `LoginRecords`，登录发放物品放在发布后各自开事务的 `LoginGrants`，登录寄信放在 `LoginMail`，城镇帧之后按需写入的步骤放在 `AfterTownSteps`。只展示的帧不占入场槽位，登记在客户端组帧的 `PublishedAfterTown`。槽位目录与边界规则见 `SessionEntrySlots`。

装备强化先确认目标存在、未锁定且是请求的物品，再依次询问参与者：认领目标的一方（如幻影铁砧的本期武器）自己结算，回执沿用强化回执；其余尝试读取材料后，由参与者逐个准入材料（如成长强化券只用于登记的成长武器），之后才报价与扣除。提交的强化只要目标仍在，主干就发出 `EquipmentReinforced`，携带物品标识与本次前后等级；观察者不在强化事务内写入，也不在强化回包中追加帧。

NPC 传送药水（`[npc teleport potion]`）属于原生传送机制：内容源接受所有此类物品，请求须带上 NPC 所在城镇与区域，落点由登记了该 NPC 的一方给出，区域不符或无登记方时拒绝。活动可按物品 ID 自行限定接受哪些药水。到达 NPC 旁时按活动到达时机投影，见下文客户端组帧中的城镇切区。

堆叠物品内容记录只保留通用字段：`Action` 是 `[action type]` 的动作名，`ActionOperands` 是其后的整数操作数（含非整数时为空）。动作名与操作数的含义由使用它的规则服务解释，例如宾果盒的最大号码、猜数字道具的数字；内容记录不为活动设专属字段。

商店准入同时用于购买和限购查询。一次访问交给拥有该 NPC 和该商店的登记方，每一方都准入才放行。限购查询不带商店 ID，只交给 NPC 的拥有方；需要商店 ID 才能判定的登记方按自己的商店回答。主干领域（如宝藏城、圆桌、娃娃机兑换）使用同一登记点。

## 客户端组帧

参与者接受精确会话、同一时机采样的时间及相应上下文，只读取领域事实并返回帧。禁止参与者写状态、开启自己的事务或直接发包，外层负责组帧与登记。锚点顺序沿用协议流程，每次登记只允许一个相同锚点和顺序组合，回传的锚点必须已登记。参与者在某个时机只登记了一个锚点时，回传贡献可省略锚点，由投影取该时机唯一登记的锚点；同一时机登记了多个锚点的参与者必须逐条写明。

| 时机 | 输入和锚点 | 事务边界 |
|---|---|---|
| 选角入场 | 使用选角快照及其 `PreparedAt`。`EntryBeforeSkills` 在技能帧之前，`EntryAfterInformation` 在日历之后，`EntryAfterSchedules` 在定时行之后，`EntryFatigueAcceleration` 可用一个加速状态帧覆盖默认帧 | 参与者随发布前写事务读取，框架事务栅栏跨异步调用，阻止参与者另开事务。提交后按入场槽位登记 |
| 选角发布 | 会话发布、城镇帧发出后，且本次入场发送完成标记后的帧时运行；传入精确会话和选角的 `PreparedAt`，帧接在 `PublishedAfterTown` | 由主干的 `AfterTown` 入场槽位组帧，不开事务，帧按显式投递登记 |
| 在线刷新 | 共享投影一次取时，传入精确会话及刷新原因。锚点是 `RefreshAfterInformation`、`RefreshAfterSchedules`、`RefreshTail` | 投递侧按收件人组帧，开始及返回前核对会话。通知处理遵循只读边界 |
| 回城 | 用调用方交付的角色快照、其采样时间和会话。帧接在 `AfterTownReturn`，缺活动快照时跳过 | 复用回城命令的投影及交付边界 |
| 随身库存变动 | 邮件附件成功入包后，按精确会话交付变动的物品 ID；活动按需在 `AfterCarriedItemsChanged` 补发自身帧 | 保持领取 ACK 在前，不重发活动日历 |
| 疲劳投影 | 换房、疲劳刷新与副本入场发出疲劳帧后，传入精确会话和本次采样时间；帧紧接在 `AfterFatigue`，须是通知帧 | 沿用调用方的发送边界，刷新侧与疲劳帧同批登记 |
| 城镇切区 | 切区成功后传入目的区域和本次切区时间，仅运行登记了 `AfterTownAreaArrival` 的参与者 | 共享显隐从 `IActivityTownNpcDomainService` 读取，玩法状态由对应参与者读取。通知按精确会话组帧 |

活动可发出 `EventRefreshReason.EventSignal`，携带本活动 ID 和由活动定义的种类；每日重置统一使用 `EventSignal.DayResetKind`。处理该信号的参与者按 ID 与种类选择是否返回专属帧。刷新原因与通关后的刷新见 [托管活动通知](EventsAndNotifications.md#托管活动通知)。

入场栅栏保护发布前事务和快照一致性。刷新、回城与城镇切区是只读投影，允许领域读口使用自己的读快照，沿用参与者依赖守护检查事务和出站接口。

## 数据归属

`event_configuration` 按活动 ID 保存修订号、通用配置、专属参数 JSON 和内部状态。通用配置负责期次与排期，参数由声明解释，内部状态用于冻结规则等内部用途。缺行时读声明的初始配置。通知协调水位保存在 `event_activation_state`。签到进度、赛况及其他玩法记录各归所属领域，数据库升级边界见 [迁移说明](DatabaseSchemaMigration.md)。
