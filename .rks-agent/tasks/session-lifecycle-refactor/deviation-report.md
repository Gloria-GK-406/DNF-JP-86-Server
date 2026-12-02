# Architecture Deviation Report: 86JP 服务端（Server/src）

- Baseline map: `Document/ArchitectureBaseline.md`（base commit e147abefe，用户 2026-12-02 接受；决策 D1～D3）
- Reviewed commit: e147abefe（趋势对照 T0 = a634cd571，2026-10-30）
- Mode: full
- Not reviewed: `Dfo.Server.Utilities`（空）、`Dfo.Pvf`、测试项目（只作证据）；`protocol/` 知识库只记录接入成本
- 方法：4 个分片审查（A 集中声明／B 会话与活动状态／C 协议切片／D 领域与契约），高严重度候选由 2 名独立复核者对抗式核实并重算数字；H3 由整合者复核。

## Summary

分层、依赖方向、执行器主干、内容源边界依然成立；没有服务定位器滥用和静态可变状态。偏离集中在「扩展时没有落点」：会话与副本的进出没有参与者注册点，协议功能群没有共享层，多个 peer 功能挤进同一个 CMD，协议侧状态借用领域契约后缀穿过判据——于是每个新功能都回到同一批文件追加。最要紧的是结构守护测试不在 PR 门禁里，主干已带着两条守护失败，上面这些漂移因此没有被拦下。

## Findings

### D-01 结构守护测试不在 PR 门禁，主干已有两条守护失败
- Kind: hidden channel（守护存在但不执行）
- Baseline says: Layers/Trunks 以 `DependencyGraphArchitectureTests`、`CommandHandlerArchitectureTests` 等结构测试为证据；C2 契约不得带传输／会话身份。
- Actual: PR CI 只跑 `Category=Unit`；`*Architecture*Tests` 15 个文件中 10 个无 Unit 标记，只在 `v*` 标签发布时运行。
- Evidence: `.github/workflows/ci.yml:49`；`validate.yml:69`。HEAD 实跑：`PartyBoundaryArchitectureTests.PublicPartyContractsContainNoTransportOrSessionIdentity` 失败（`Abstractions/Parties/IAuraPartyTeleportDomainService.cs:9-16`，c1253ea33／PR #478）；`ItemIdentityArchitectureTests.AnIdentityIsAlwaysOptionalWhereverAnItemIsDescribed` 失败（`Abstractions/Inventory/IEquipmentLockDomainService.cs:12`，1c78d8910／PR #447；另含 `AuraPartyTeleportInvitation.Aura`）。Application 109 项架构测试中仅这 2 条失败。
- Counter-evidence checked: `server-ci-release.md:126` 规定 Unit 范围；但已有 5 个架构测试标了 Unit，口径不一。两条测试均为反射扫描，与环境无关。
- Change closure: #478、#447 均通过 PR 门禁；下一次 `v*` 发布才会暴露（最近 v0.3.5 早于两者）。
- Trend: growing（主干守护失败 0 → 2，均在 11-30、12-01）
- Severity: high — 已观察到违规越过守护进入主干；本报告其余漂移的放大器
- Confidence: confirmed
- Misplaced responsibility belongs in: 结构判据的门禁归属；map 无此位置（缺「哪些判据必须进 PR 门禁」的规则）

### D-02 选中会话与副本的进入／离开缺注册式参与者扩展点，离开清理分裂成多种机制
- Kind: incomplete interface + duplication (true apart)
- Baseline says: C12；Trunk「选中会话的进入／离开」目标为注册式参与者扩展点，当前缺失（D3）；D2 将选角工作流列为枢纽。
- Actual:
  - 进入：选角 CMD 构造参数 33 → 49，逐个注入约 30 个领域参与者并 `new` 4 个其他切片对象；准备服务 30 → 34。
  - 离开：清理服务依赖 18 → 27；新增一种「离开要通知谁」需同改 4 处（清理服务、`SelectedSessionCleanupNotificationPlan`、`CleanupNotificationStages`、选角 CMD）。
  - 分裂：T0 后新增的占用状态中，交易把失效钩子植入位置运行态（`OnlineCharacterRuntimeDomainService.cs:27-28,53,89,108`，a70e93adb）+ 每秒扫描；街决斗与光环传送邀请靠惰性有效性 + 扫描；摆摊只靠惰性 `IsInWorld` + 每分钟退货，主动关店会发 `ForceClosed` 给来访者（`GamePrivateStoreCommand.cs:146-169`），断线／回选的清理计划无对应步骤，而同类专家商店有。
  - 副本离场：`DungeonBuffProjection.ClearAsync` 手工追加在 6 条离场路径；#392 与 #487 三天内改同一批离场文件（共 9 个协议文件）；安图恩、守护祭坛离场未调用。
- Evidence: `Protocol/Game/SelectCharacter/GameSelectCharacterCommand.cs:120-143,162-165`；`Application/Sessions/SelectCharacterLifecycleServices.cs:39-66`；`Data/World/SessionEntryModels.cs:170-195`；同提交共改 67e8d23ea、14b0343f5、22ab85848；133 个主干合并中 25 个改了这组中心文件。
- Counter-evidence checked: 三条离开路径（断线、回选、顶替）已统一到同一清理实现与阶段（#352），问题在「哪些状态进了清理」。`ProtocolCommands.md:29-33`、`DailyRefillSettings.md:38` 当前只许补票注册，属有意约束。交易对方约 1 秒内由扫描通知。
- Change closure: 最近队友（#497）— 4 处找到，入场／离场两条通知无共同声明点；交易 #397 — 从清理服务沿引用追不到交易失效；摆摊来访者离场关闭在离场路径上找不到。
- Trend: growing
- Severity: high — 主干上的替换点，每个功能都改同一组文件，闭包追踪失败
- Confidence: confirmed（摆摊来访者的客户端可见影响、安图恩／祭坛是否带 Buff：needs check）
- Misplaced responsibility belongs in: no home in map — 缺 C12 的进入／离开参与者注册点（带帧序与工作单元元数据），以及副本离场的协议投影参与者注册点

### D-03 协议功能群没有共享层：切片间直引大增，功能群临时以某个切片为共享宿主
- Kind: trunk deviation + divergent naming
- Baseline says: C9 切片不跨协议引用，共享上提到 C10 或领域服务；D1 所有切片间直引按偏离审查。
- Actual: 切片间（源文件,目标类型）引用 355 → 611，切片→切片边 127 → 253；公会群内 0 → 61、PvP 0 → 29。公会以 `GuildCreation`（编解码被 10 个切片用）、`GuildInfo`（9 个）为宿主；`StateSynchronization` 被 57 个切片引用且反向引用 11 个切片。Game 根 50 → 67 个文件，约 11 个只服务单切片、17 个只服务一个功能群，根→切片引用 156 → 172；`ProtocolModule` 直接登记 40 → 47。线上 UTF-8 编码在 17 个文件各写一次（T0 8）。
- Evidence: 复核者以「endpoint 下一级目录 = 切片」口径在 T0 精确复现 355/127。增量最大：#392 公会 +87、#387 决斗 +53、#474 +22、#395 +21、#386 +18。`GuildRedPackets/GuildRedPacketSlice.cs:122` 自写 UTF-8，改公会文本规则沿引用找不到。
- Counter-evidence checked: 抽查 15 条边均为真实绑定；跨切片逐字复制只有 4 组；`ITowerRunKind` 位于 Party 有文档（`DungeonRunKinds.md:21`）；#362 曾上提共享。#379～#383 仍开，#381/#382 扩散，#383 的切片检查未落地。
- Change closure: #466 修改共享 `GuildRoster` 编码器，「无指定代表取首角色」规则只存在于该编码器；改公会文本编码沿引用找不全。
- Trend: growing
- Severity: high
- Confidence: confirmed
- Misplaced responsibility belongs in: no home in map — 缺「功能群协议共享层」（D1 待用户依据本结果决定）；真正 endpoint 级的同步帧、文本编码归 C10；单切片文件归各自切片

### D-04 协议投影状态在 Abstractions 中冒名 `*DomainService`，穿过 CMD 注入判据与切片规则
- Kind: role-semantic leak + divergent naming
- Baseline says: C2 后缀即类别，`*DomainService` 读写世界状态；`Architecture.md:149` 对外暴露「取出来、改一改、塞回去」的类型不是领域服务。
- Actual: 7 个 `*DomainService` 契约（T0 4）只由 Protocol 实现与引用，内容是欠帧、离场投影队列、观察快照；`IPartyProjectionStateDomainService` 暴露可写的 `LatestRevision`、`CurrentPartyId` 与 `HashSet`。判据 `CommandHandlerArchitectureTests.cs:290-295` 只看后缀与程序集；CMD 例外名单 19 → 25。
- Evidence: `Abstractions/Networking/IPartyProjectionStateDomainService.cs:6`、`IDungeonRunProjectionDomainService.cs:7`、`Abstractions/Pvp/PvpBattleProjections.cs:16,31`、`IStreetAssaultTownObservationQueryDomainService.cs:7`、`Abstractions/World/TowerDepartureProjectionServices.cs:8`；实现之一 `Game/DungeonEntry/DungeonRunDeliveryRegistry.cs:18` 目录与命名空间不一致。
- Counter-evidence checked: 无文档许可；例外名单已有为协议投影具名放行的正规途径；塔离场 Sink 供 Application 写入的部分合理。
- Change closure: 新增协议侧投影状态只能「新建冒名契约」或「往中央例外表加一行」；沿接口引用找不到实现所在切片，需反查 DI。
- Trend: growing
- Severity: high — 位于 CMD 注入主干、在增长，并使 D-03 的统计漏计
- Confidence: confirmed
- Misplaced responsibility belongs in: C10（或 D-03 所缺的功能群共享层）的协议投递状态；不属于 C2

### D-05 REQUEST_PEER／RESPONSE_PEER 多路复用 CMD 吸纳交易、街决斗、决斗、安图恩
- Kind: role-semantic leak（一个 CMD 承担多个领域的用例）
- Baseline says: C9 一个协议一个目录、CMD 在本切片内；嫌疑「交易、街决斗放在 `Game/Party/`」。
- Actual: `GameRequestPeerCommandHandler` 构造依赖 9 → 17，`GameResponsePeerCommandHandler` 8 → 25（含一个具体的 `StreetAssaultBattleProjection`）；交易协议代码分布在 Party 与 Trade，街决斗分布在 Party 与 StreetAssault。
- Evidence: `Protocol/Game/Party/PartyProtocolCommands.cs:163-169,334-344,183-186,359-361`；`Party/PeerTradeCommands.cs`、`PeerStreetAssaultCommands.cs`、`StreetAssaultInvitationSlice.cs`；增量来自 #397、#474、#387、#386。
- Counter-evidence checked: 同 opcode 按 `RequestType` 复用是线协议事实，解码层必须多路分派；决斗邀请走此处有文档（`PvpDuel.md:21`）；交易、街决斗、安图恩无文档。
- Change closure: 新增一种 peer 类型需改 Party 解码器、两个 CMD 的构造与分支和自身切片；可沿引用找到，但没有一处说明某功能的完整入口。
- Trend: growing
- Severity: high — 主干入口上、依赖快速增长，每个 peer 功能都改同一个类
- Confidence: confirmed
- Misplaced responsibility belongs in: 用例归各自切片（C9）；共用的 REQUEST_PEER 解码与分派归 C10

### D-06 「角色当前在做什么」无 owner，准入口径不对称，部分判定在协议层
- Kind: competing information authority
- Baseline says: 应有唯一 owner，当前缺失（D3）；副本占用只问 `IDungeonParticipationDomainService`（`DungeonRunKinds.md:89-91`）。
- Actual: 约 8 个准入判定方各自组合活动集合。无文档的不对称：专家商店拒绝真实队伍而摆摊不拒（`ExpertStoreGameplayDomainService.cs:23-24` vs `PrivateStoreDomainService.cs:76-78`）；「在交易中」两种口径（改职业只看已接受交易，街决斗看任意交易）。协议层 CMD 中「在副本／决斗席即拒绝」3 → 7 处（严格计拒绝方向）；副本占用仍有 5 处拼接（`DungeonAdmissionDomainService.cs:54`、`GuardianAltarDomainService.cs:52-53`、`PartyProtocolCommands.cs:506-512`、`IllusionTowerDomainService.cs:79`、`BossTowerDomainService.cs:86`）。
- Counter-evidence checked: 进入对局类活动会离开城镇，多数准入本就要求在城镇，因此街决斗 #474 未改其他准入不构成闭包失败；待处理邀请由 `IsUsable` 再查；组队查决斗席有文档（`PvpDuel.md:77-79`）；`PartyRunAdmission` 注释说明今天不可达。判定方需要知道活动种类以映射拒绝码。
- Change closure: 新增一种「在城镇内的」占用状态（如摆摊类）时，沿引用找不到各判定方。
- Trend: growing（占用状态 T0 约 4 种 → 约 10 种）
- Severity: medium — 真实且在增长，但对局类活动有「离城」兜底，尚未观察到缺陷
- Confidence: likely（业务是否应对称：needs check）
- Misplaced responsibility belongs in: no home in map — 缺 D3 所述的活动状态 owner；`IDungeonParticipationDomainService` 是其现成子集

### D-07 传输身份进入领域判定，「同频道」两套口径且可实际分歧
- Kind: role-semantic leak + duplication (true apart)
- Baseline says: C4 不认识具体协议；位置与区域归 `OnlineCharacterLocationDomainService`。
- Actual: 非 PvP 的「监听端口直比」2 → 5 个文件（PvP 按端口有文档 `PvpDuel.md:168`）；另一组按 `TownAreaKey.ChannelId`。`MarriageTravelDomainService.cs:101-102` 两者并用，婚姻领域内部两版。旧式部署下频道目录未登记的端口频道号均为 0（`ChannelEntryDomainService.cs:57,90`），城镇区域键合并（`SelectCharacterLifecycleServices.cs:597`）——交易／摆摊会判同频道，聊天／婚姻判不同频道。
- Counter-evidence checked: 启用启动器时启动校验端口与频道一一对应（`PublicEndpointSource.cs:40-45`）；约 10 处经 `channels.ResolveAsync` 解析，正当；线级用户号由 `CharacterId` 无损换算，风险低。
- Change closure: 调整「同频道」规则无具名判定可搜，需改两组字段多处。
- Trend: growing（小幅）
- Severity: medium
- Confidence: likely（分歧可在旧式部署出现；实际部署形态：needs check）
- Misplaced responsibility belongs in: C4 World 位置 owner 或 Channel 入场域的具名「同频道」判定

### D-08 建表使用全局线性版本号，单文件承载全部领域表
- Kind: hidden channel（全局序号作为跨分支共享状态）
- Baseline says: C7 唯一建表者；D2 将 Schema 列为枢纽。
- Actual: `Version` 1 → 62，文件 436 → 1240 行、173 张表；28 个改 Schema 的 PR 全部同改 `Tool/DbMigrate`，`Migrator.cs` 文件 64 → 535 行。撞号实证 3 次：v7（#327 与拍卖）、dda6fe28a（顺延到 v10，旧测试库作废）、公会分支 14–40（`GuildBranchUpgrade.cs:6-7`、`Migrator.cs:509` 的 `version == 21` 特例）。
- Counter-evidence checked: `DatabaseSchemaMigration.md:109-115` 明确接受冲突后重排；集中建表是为消除构造顺序决定表形状的旧缺陷，单一权威本身正确；`SchemaVersionTests` 守住迁移与建表一致。
- Change closure: 每个持久化功能 6 处（Schema 版本、Declare、DeclareTables、Migrator 步骤、PersistenceModule、SchemaVersionTests）＋文档版本号；版本号冲突只能在变基时发现。
- Trend: growing
- Severity: medium — 实现未放错位置，代价已被文档接受，但已留下迁移特例和作废库
- Confidence: confirmed
- Misplaced responsibility belongs in: C7 内部（缺按领域分片的表声明与不依赖全局序号的迁移身份）

### D-09 入口「陈旧帧丢弃」由各 CMD 手写，全局登记表只管位置不管遗漏
- Kind: incomplete interface
- Baseline says: 客户端状态变更主干。
- Actual: `GameRequestFreshness.IsStale` 调用 15 → 73；登记表 `DungeonOwnerRoutingSourceTests.cs:64` 中 Stale 5 → 67 条（名为副本路由，实为全局登记，`ProtocolCommands.md:85-93` 有说明）。漏判已发生：a51b0084e（#405 改名）。
- Counter-evidence checked: 效果账本对陈旧帧是重放而非丢弃，不能在入口统一丢弃；7f964c776 是及时补登记而非漏判。
- Change closure: 「此命令需防陈旧」在切片注册与 CMD 声明中都不可见；登记表拒绝未登记的判定，但不发现应判未判。
- Trend: growing
- Severity: medium
- Confidence: likely
- Misplaced responsibility belongs in: C3／C9 的命令注册元数据（缺可声明的入口策略）

### D-10 重放投影是按功能增长的中央标志枚举 + 允许名单
- Kind: incomplete interface（中央名单）
- Actual: `Abstractions/Effects/IReplayStateProjection.cs:15-26,34` 标志 20 → 23，一个月 6 次提交，其中 4 次同改 `ReplayStateDomainService.cs`、`ReplayStateProjectionDelivery.cs`；漏改允许名单只在运行期抛错。
- Severity: medium ｜ Confidence: confirmed ｜ Trend: growing
- Misplaced responsibility belongs in: no home in map — 缺可重放投影类别的注册点

### D-11 `ApplicationModule` 直接登记领域服务，Raids、Trade 无领域注册入口
- Kind: role-semantic leak（组合模块承载领域登记）
- Actual: 直接登记 11 → 28 行（安图恩一整组、交易、佣兵、任务、通知）；违反 `Architecture.md:167-168`；`RegistrationArchitectureTests` 不检查位置。
- Severity: medium ｜ Confidence: confirmed ｜ Trend: growing
- Misplaced responsibility belongs in: C4 各领域 `<领域>Registration`

### D-12 组队切片以协议层装饰器 `Replace` 领域服务 `IPartyService`
- Kind: hidden channel + competing authority（线上 PartyId 两条分配路径）
- Actual: `Game/Party/PartyRegistration.cs:32` 为生产代码唯一 `Replace`；Application 中注入 `IPartyService` 的文件 9 → 18，运行时都拿到协议装饰器；`AntonRaid/AntonRaidRuntimeProjection.cs:16` 直接用 `PartyClientIdRegistry` 给租约小队编号。
- Severity: medium（机制稳定、消费者增长）｜ Confidence: confirmed（租约路径回收遗漏：needs check）
- Misplaced responsibility belongs in: C9 Party 切片的投影出口

### D-13 A21 客户端槽位布局进入领域服务与契约
- Kind: role-semantic leak
- Actual: Application 使用 `A21InventoryLayout` 7 → 10 文件；`EquipmentLockDomainService.cs:93,111-112` 按客户端布局反推并写死虚拟槽；契约传 `ContainerId + int Slot` 而非 `BusinessSlot`。`InventorySlotBoundaryArchitectureTests` 未覆盖且不在 PR 门禁。
- Severity: medium ｜ Confidence: confirmed ｜ Trend: growing
- Misplaced responsibility belongs in: C9 协议边界的 GameSlot↔BusinessSlot 换算

### D-14 玩法写入口分类表集中维护
- Kind: duplication（同一生命周期双写，有自动核对）
- Actual: `GameplayWriteEntryTableTests.cs:141` 表项 345 → 520，13 个 PR 改过；类注释称其为有意的审查绊线。
- Severity: medium ｜ Confidence: likely（有意设计还是失衡属判断问题）

### D-15 规则输入散落四层
- Kind: trunk deviation（规则输入未经规则服务）
- Actual: 祭坛号 11006/11007 在 4 个项目 7 个文件；开包 7615 特例三处；婚房戒指 `10002611 + level` 写在领域服务。
- Severity: medium（稳定）｜ Confidence: confirmed
- Misplaced responsibility belongs in: `AltarDungeonRuleService`、开包规则服务、婚房规则服务

### D-16 低严重度
- 决斗战绩存储计算连胜与人数不变量（`Persistence/Pvp/SqlitePvpRecordDomainStore.cs:120-121,168,265-281`）— low，likely，归 C4 Pvp 结算。
- 两个领域服务绕过 `PeriodDay` 写死 +8（`GuardianAltarDomainService.cs:31`、`LostLandDungeonDomainService.cs:25`）— low，confirmed，归 `IDailyResetRuleService`。
- `InfrastructureModule.cs:316-503` 承载频道配置组件 — low，confirmed，归 C6 独立文件。

## Baseline Issues

- C1「每个 opcode 只登记一次」应为每个方向各一次。
- 「新协议接入」闭包写窄：实际中位 5 个集中声明文件，另有陈旧登记表、`catalog.md` 镜像表（其校验脚本不在 CI）。
- C11 写「ApplicationModule 按序调用」与 28 行直接登记不符（D-11）；`ProtocolModule` 另有 47 项直接登记与 `WorldMaintenanceCommandRegistration`。
- Scope Boundary 漏了 `Tool/DbMigrate`：它经 `InternalsVisibleTo` 直接调用 `CharacterDatabaseSchema.Declare*`，与 C7 共持结构契约。
- C10 应承认 Game 根与切片是双向依赖；7 个 `*DomainService` 由协议实现（D-04）。
- C12 公开接口不全：还包括 `SelectCharacterPreparationService`、`SelectedSessionCleanupNotificationPlan`、`GameReturnToSelectionCommand`、`CleanupNotificationDelivery`；构造参数为 49。
- D3 与现行规则冲突：`ProtocolCommands.md:29-33`、`DailyRefillSettings.md:38`、`CommandHandlerArchitectureTests` 豁免名单只许补票注册；落实前需先改规则。
- 应承认 `IDungeonParticipationDomainService` 是副本占用的既有部分 owner。
- 嫌疑点 `EntryAllowanceItemDomainService.cs:13,18` 实属同文件的规则服务，合规，应移除。
- `Architecture.md` 关于 Persistence/Infrastructure 必须同注册的理由与代码不符（实际跨模块需求是 Persistence 依赖 Application 实现的 2 个契约）。
- `EventsAndNotifications.md:41` 清理阶段 6 段，代码 9 段。
- Layers 的 confirmed 证据依赖不在 PR 门禁的测试（D-01）。

## Decisions Requested

| Finding | 建议 |
|---|---|
| D-01 | address now |
| D-02、D-06 | address now（需先改选角注册规则） |
| D-03、D-04、D-05 | address now（需先就 D1「功能群共享层」做决定） |
| D-07 | address now（先核实部署形态） |
| D-08 | defer 或单独决策（涉及存量数据库与迁移） |
| D-09、D-10、D-11、D-12、D-13 | address 在相关区域改动时 |
| D-14 | intentional（记入基线）或 observe |
| D-15、D-16 | 直接归位 |
