# Refactoring Plan: 选中会话与副本的生命周期、角色活动状态

- Baseline map: `Document/ArchitectureBaseline.md`（base e147abefe；决策 D1～D12）
- Deviation report: `scratchpad/review/deviation-report.md`
- Selected findings: D-02（会话／副本进出缺参与者登记）、D-06（角色活动无 owner）、D-07（同频道两套口径）；落实决策 D9（服务保障边界）、D10（生命周期机制）、D11（活动状态）、D12（幽灵发现）
- 现状清单：`scratchpad/plan/inventory-session.md`、`scratchpad/plan/inventory-dungeon-admission-outbox.md`（下文 GSC/LCS/CNS/L1～L10/O1～O17/P、Q 编号均引自这两份清单）

## 总原则（所有阶段共用）

- **D9 失败语义**：业务失败若无重复处理逻辑 → 回滚当前事务并关闭连接；残局由断线时的离开生命周期处理。只保障持久化数据安全；不为运行态做补偿与自我恢复。保护持久化资产的机制（摆摊托管退还、决斗补结算）保留。
- **事务归协调者**：参与者拿到的上下文不含工作单元与事务入口；结构测试禁止参与者类型注入 `ICommandWorkUnits`、`DomainTransactionScope`／`IDomainTransactionAccessor`；参与者执行期间开新事务运行期即抛错。事务策略写在协调者的阶段表里，不在参与者里。
- **帧**：参与者不直接写发件箱。发给自己的帧按槽位登记到协调者的帧收集器；发给他人的帧只能作为「提交后通知」交出，由协调者在对应事务提交后按阶段顺序登记。
- **可重复执行**：每个参与者重跑必须安全（重登会重跑进入；幽灵清理可能对同一会话重复离开）。
- **行为保持**：结构迁移与行为变更分开。本计划中凡改变可观察行为的步骤都单列并注明。

## Order

| Order | 阶段 | Finding / 决策 | Disposition | Depends on | Reason for position |
|---|---|---|---|---|---|
| 0 | 表征测试 | D-02、D-06 | — | — | 先固定将被迁移的行为，后续每步才有可失败的检查 |
| 1 | 会话离开生命周期 | D-02、D9、D10 | create a home | 0 | 离场缺陷已出现（摆摊来访者）；进入侧的顶替与幽灵清理都依赖它 |
| 2 | 副本离开生命周期 | D-02、D10 | create a home | 1 | 会话离开里的「副本」参与者要改为触发它 |
| 3 | 会话进入生命周期 | D-02、D9、D10 | create a home | 1 | 顶替时旧会话改走离开生命周期后，进入才能去掉嵌套清理与补偿 |
| 4 | 同频道具名判定 | D-07 | return home | 0 | 活动准入有一处依赖同频道；体量小，独立 |
| 5 | 角色活动状态 | D-06、D11 | create a home | 1、4 | 释放依赖离开生命周期；准入口径依赖同频道判定 |
| 6 | 幽灵发现 | D12 | create a home | 1 | 清理 CMD 调用离开生命周期，要求它可重复执行 |
| 7 | 文档与基线同步、偏离复查 | 全部 | change the baseline | 1～6 | 最后统一更新权威文档，再做 diff 模式偏离检测 |

每个阶段一个 PR（阶段 5 可拆为 5a/5b 两个 PR），按 Order 依次合并。

---

## 阶段 0 表征测试

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 0.1 | expand | 断线／回选／顶替三条路径的离开：断言领域效果（位置持久化、塔离场入队、决斗离座、队伍移除、专家商店关闭、会话释放、容器清除）与 CNS 9 段帧的顺序、受众、必达性 | 现行离开语义 | 新测试在 e147abefe 上全绿 | 删除新测试 |
| 0.2 | expand | 选角进入：断言本人帧完整顺序（进入批→补货增量→发布前补充→……→尾部装备锁、任务、宠物、配额）与他人帧（城镇、好友、公会、决斗大厅）；顶替同连接与跨连接的旧会话离场帧 | A21 入场帧序 | 同上（已有测试只补缺口） | 同上 |
| 0.3 | expand | 副本离场 L1～L10：每条路径的收尾矩阵（登记表移除、Buff 清除、卡牌取消、生命周期记录）按现状断言 | 现行离场收尾（含不一致之处） | 同上 | 同上 |
| 0.4 | expand | 准入矩阵：对 P/Q 各判定方按现状断言「哪些占用会被拒绝、回什么码」 | 现行准入口径（含 11 处不对称） | 同上 | 同上 |

---

## 阶段 1 会话离开生命周期（D-02、D9、D10）

- Disposition: create a home
- Target: 新组件「会话生命周期」（Abstractions `Sessions/Lifecycle` 契约 + Application `Sessions/Lifecycle` 协调者）。离开由协调者编排；各领域以参与者登记；通知由 Protocol 侧按「通知种类 → 投影器」登记并按固定段序交付。
- Variation shape: 共享流程 + 变化点（每个领域在离开时做自己的事并可交出通知）；参与者之间只有「先采样、后改动」的数据依赖。
- 关键设计：
  - 参与者两阶段：`Capture`（只读，采样本参与者需要的事实，例如城镇受众、所在副本、好友观察者）→ `Depart`（改动自己的领域，交出通知）。全部 Capture 先于任何 Depart，消除现在「第 1 步必须在第 16 步之前采样」这类跨步依赖，参与者之间不传数据。
  - 事务：每个参与者的 `Depart` 由协调者各开一笔事务并提交；失败回滚本参与者、记日志、继续（D9 不补偿）。会话结束本身（运行态结束、释放选中、容器清除）是协调者固定尾步，不是参与者。
  - 顺序：`SessionDepartureSlots` 一张集中顺序表只给有依赖的槽位排序；无依赖参与者归入「通用」槽，槽内顺序无语义。
  - 通知：参与者交出 `ISessionDepartureNotice` 实例（领域类型，不含协议）；Protocol 侧每种通知一个投影器，在投影器登记时声明所属通知段；通知段顺序表保留在 Protocol endpoint 层（现 9 段），首段必达语义不变。新增一种通知只需：领域通知类型 + 本切片投影器登记，不改中心文件（除非新增段）。
  - 三条入口（断线、回选、顶替）统一调用同一协调者 API；顶替时不再把清理并入新会话的准备事务（D9），而是先独立完成旧会话离开再继续（与阶段 3 衔接，见 1.6）。
- Change closure after refactoring: 「最近队友离线通知」这类变更只改：好友领域的离开参与者（Capture 观察者、交出通知）+ Protocol 好友切片的通知投影器登记。不再改清理服务、通知计划记录、CNS、选角 CMD 四处。
- Decision needed before starting: none

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1.1 | expand | 新增参与者契约、上下文（无事务入口）、顺序表、协调者（每参与者独立事务；登记 `ScopeBeginSites`）、通知种类与 Protocol 投影器登记机制；协调者先委托现有 `SelectedSessionCleanupService` 全量执行（新机制空跑） | 现行离开语义 | 阶段 0 全绿；新结构测试：参与者不得注入事务／工作单元／发件箱，参与者必须登记槽位 | revert 1.1 |
| 1.2 | migrate | **先做**：选角顶替（GSC:692、727、752）改为：预检 → 调用离开协调者完成旧会话离开（不再嵌套在 `PrepareSelectedCharacterSession` 单元内，旧清理整体以现有方式独立执行）并交付其通知 → 复核连接代次 → 再开新会话准备单元。完成后再无「离开嵌在外层事务里」的调用方，后续参与者才能独立提交（`DomainTransactionScope` 拒绝嵌套） | 顶替时旧会话离场帧与新会话进入 | 阶段 0 的顶替用例 | revert 1.2 |
| 1.3 | migrate | 迁移纯运行态步骤为参与者：攻坚断线、队伍清理、婚房、决斗大厅、会话（私聊）结束 | 同上 + 队伍 XO-6 顺序 | 阶段 0 + 各领域测试 | revert 1.2 |
| 1.4 | migrate | 迁移持久化步骤：位置持久化、生物离场、两座塔离场（含 sink 入队）、决斗房离座与结算（保持「离座先提交、结算单独提交、失败交截止调度」）、副本离场（本阶段先保持现调用，阶段 2 改为触发副本离开生命周期） | 同上；决斗补结算保留 | 同上 + Pvp/塔/副本测试 | revert 1.3 |
| 1.5 | migrate | 迁移通知类：城镇离场受众、专家商店关闭、好友／最近队友离线、公会离线；`SelectedSessionCleanupNotificationPlan` 的字段改为通知列表，CNS 改为按段迭代已登记投影器 | CNS 9 段顺序、受众、首段必达 | 阶段 0 的 9 段帧断言 | revert 1.4 |
| 1.6 | migrate（**行为变更**） | 绕开清理的占用改为参与者：交易（删除 `OnlineCharacterRuntimeDomainService` 中 `trades.Invalidate` 三处钩子：离开时由交易参与者关闭交易并交出「对方被关闭」通知；跨区／离城失效改为交易订阅城镇区域变化事实，在跨区或离城**当次**标记失效——不能退化为惰性 `CanMeet`，同频道换区后它仍成立会放行旧交易）、街决斗邀请与对局、光环组队传送邀请、摆摊（离开时向来访者发 ForceClosed、向区域发 Closed，与主动关店一致；托管退还机制不变） | 对方通知从「≤1 秒扫描」变为离开时立即；摆摊来访者在店主断线／回选时收到关店（新增） | 新测试：四类占用的离开通知；扫描任务只保留业务到期职责后仍通过原测试 | revert 1.5 |
| 1.7 | contract | 删除清理加入外层事务的分支（`SettleStepAsync` 的 join 分支、决斗 `RegisterAfterCommit` 分支）、`SelectedSessionCleanupService` 单体、旧计划字段、`ICleanupNotificationDelivery` 与静态 CNS 的双入口（统一到协调者）、三个离场 sink 中只为清理存在的旁路接口（若已无调用方）；`CommandHandlerArchitectureTests` 中对应豁免收紧 | — | 全量测试；`git grep` 证明旧类型无引用 | revert 1.7 |

Risks: 交易跨区失效必须保持「跨区当次失效」时点（订阅城镇变化事实，不用惰性判定）；摆摊新增离场通知需 A21 实机确认客户端能处理（列入完成后的注意事项）。

---

## 阶段 2 副本离开生命周期（D-02、D10）

- Disposition: create a home
- Target: 「副本离开」生命周期：单一触发点 `DungeonDeparture`（run ID、离开成员的冻结会话标识、离开原因 `DungeonDepartureReason`；run 快照按需提供，run 已删除时为空——安图恩延迟离场 L8 即如此）。时机：域离场在工作单元内时于**提交后**触发；无事务的直接中止（入场中止 L6）在中止成功后立即触发。参与者必须能在无快照时完成自己的收尾（例如投递登记表按 run ID 撤销）。共享收尾（投递登记表移除、Buff 清除、卡牌取消）成为参与者；路径专属收尾（回城投影、守护祭坛背包恢复、祭坛结算等）留在各路径。
- Variation shape: 共享流程 + 变化点；不同原因下部分参与者不执行（参与者按原因声明适用范围，保持现状矩阵）。
- Change closure after refactoring: 新增一种副本离场收尾（如新 Buff）只加一个参与者；新增一种离场路径只调用触发点。
- Decision needed before starting: none（L6/L8/L9/L10 是否补 Buff 清除属行为变更，本计划不做，列入注意事项）

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 2.1 | expand | 新增触发点、原因枚举、参与者契约与协调者（提交后执行）；参与者：登记表移除、Buff 清除（按现矩阵的原因集合）、卡牌取消（L1/L2/L4） | 阶段 0.3 矩阵 | 阶段 0.3 + 新结构测试 | revert |
| 2.2 | migrate | L1～L9 九个协议路径改为调用触发点，删除各自直接调用 | 同上 | 同上 | revert |
| 2.3 | migrate | 会话离开的副本参与者（L10）改为调用触发点，并改为提交后执行（统一时机） | L10 现语义；时机由「不等提交」改为「提交后」（因 D9 离开参与者独立提交，二者等价） | 同上 | revert |
| 2.4 | contract | 删除 `IDungeonRunParticipantDepartureSink`（仅会话清理使用）与路径中残留的直接调用；把 `DungeonRunDeliveryRegistry` 从冒名 `IDungeonRunProjectionDomainService` 移回 Protocol 内部类型（若 D-04 的其他实例不在本计划范围，只处理本类） | — | 全量；`git grep` | revert |

---

## 阶段 3 会话进入生命周期（D-02、D9、D10）

- Disposition: create a home
- Target: 进入由协调者按固定阶段编排：`预检（含频道准入拒绝）→ 旧会话离开（阶段 1）→ 复核连接 → 发布前阶段 → 发布（协调者自己做 EnterWorld/Publish）→ 发布后阶段`。参与者按阶段登记：
  - 发布前阶段：一笔事务（过期物品清理、契约人偶、婚房初始化、角色状态准备、每日补货等）；提交后按槽位顺序登记本人帧。
  - 发布后阶段：每个参与者一笔事务（遗迹奖励、在线补票、任务同步、宠物复活、公会出勤／贡献、志愿者等）；纯投影参与者（城镇、好友、公会上线、决斗大厅、配额、SAO、成长胶囊、公会地下城……）无事务，只交出帧。
  - 本人帧顺序由「进入帧槽位表」决定（A21 帧序，集中一张表），他人帧作为提交后通知交出。
- Variation shape: 共享流程 + 变化点（每个功能在入场时写自己的领域、交出帧）。
- 失败：任一参与者失败 → 回滚其事务 → 协调者登记关闭连接（频道准入拒绝、过期物品所有权拒绝这类**业务拒绝**仍回拒绝帧再关闭，保持现状）；不再执行 `CompensateAsync`，残局由断线触发的离开生命周期处理。
- Change closure after refactoring: 新功能在入场时要做事 → 在自己领域加一个进入参与者并声明阶段与帧槽位；选角 CMD 不变。
- Decision needed before starting: none

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 3.1 | expand | 进入参与者契约、阶段表、帧槽位表、协调者；选角 CMD 改为调用协调者，协调者先以「内置旧流程」作为唯一参与者运行 | 阶段 0.2 帧序 | 阶段 0.2 | revert |
| 3.2 | migrate | 发布前写类参与者迁出；`SelectCharacterPreparationService` 中的功能写入（装备锁到期完成、成就／称号／每日挑战准备、专家技能对账、助战选择完成等）逐个拆为独立的发布前参与者，排在「快照读取」槽之前；准备服务收缩为协调者的固定快照读取步骤。`SelectedCharacterStateMessageFactory` 中按功能组装的首批帧改由各功能参与者按帧槽交出，工厂只保留与入场本体相关的帧 | 帧序、准备结果、快照读取先后依赖 | 同上 | revert |
| 3.3 | migrate | 发布后写类参与者迁出；`OnlineTicketRefillRegistration` 并入进入参与者机制（补票成为普通发布后参与者，保留持久领取去重与 06:00 复查语义） | 同上；补票去重 | 同上 + 补票测试 | revert |
| 3.4 | migrate | 纯投影参与者迁出（含构造期 new 的四个跨切片投影） | 帧序与受众 | 同上 | revert |
| 3.5 | migrate（**行为变更，D9**） | 失败处理改为「回滚 + 关闭」，删除 `CompensateAsync`、`SelectCharacterPhaseFailure` 及失败计划投递；断线离开生命周期覆盖半进入状态（以测试证明：发布前／发布后各一处注入失败后，断线清理留下一致的持久状态，且不留运行态） | 失败时客户端看到的仍是拒绝／断开；持久数据一致 | 新失败注入测试 | revert |
| 3.6 | contract | 选角 CMD 构造参数收敛为协调者及少量机制依赖；删除 `ProtocolCommands.md`、`DailyRefillSettings.md` 中「选角只许补票注册」的规则与 `CommandHandlerArchitectureTests` 中对应豁免，改为参与者登记规则与守护 | — | 全量 | revert |

Risks: 进入帧序是 A21 硬约束，迁移按小组进行、每组以 0.2 的完整帧序断言把关。

---

## 阶段 4 同频道具名判定（D-07）

- Disposition: return home
- Target: 位置服务（`OnlineCharacterLocationDomainService` 所在 World 位置 owner）提供具名判定「两个会话是否同频道」，口径统一为解析后的频道号（与启动器部署下的端口一一对应一致）。决斗大厅按监听端口划分属文档决定，保留。

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 4.1 | expand | 新增具名判定与测试（含旧式部署频道号为 0 的情形） | — | 新测试 | revert |
| 4.2 | migrate（**行为变更**：仅旧式部署下聊天／婚姻与交易口径统一） | 非 PvP 的端口直比（Chat、Marriage、GuildPartyTeleport、OtherCharacterDetail 等）与 `TownAreaKey.ChannelId` 直比改调具名判定 | 启动器部署下行为不变 | 现有测试 + 新测试 | revert |
| 4.3 | contract | 删除各处自比较；加结构检查禁止 Application 非 Pvp 目录直接比较 `ListenerPort` | — | 全量 | revert |

---

## 阶段 5 角色活动状态（D-06、D11）

- Disposition: create a home
- Target: 新领域 `Activities`：回答「这个在线会话现在在做什么」，返回活动种类（副本、幻影塔、魔塔、决斗席、交易〔已接受／未接受〕、街决斗邀请、街决斗对局、摆摊、专家商店、攻坚招募……）。按会话代次作键，会话结束即失效。离线与频道不写入。准入规则集中为一张「动作 × 冲突活动 → 拒绝原因」表，各判定方只问这张表，拒绝码映射留在各判定方。
- Variation shape: 数据驱动（判定方之间差别只在冲突集合）。
- 5a（PR 1）只读组合与准入表：
  - 5a.1 expand：`ICharacterActivityQuery`（组合现有 owner，不存状态）+ 准入表（按阶段 0.4 现状逐行填写，**保留现有不对称**）。
  - 5a.2 migrate：Application 判定方（P1～P25）改为查准入表；Protocol 层判定（Q1～Q15，含 `PartyRunAdmission`）移入对应领域服务后查准入表；副本占位六种拼法统一为 `IDungeonParticipationDomainService` 经活动查询回答。
  - 5a.3 contract：删除各处自拼查询；结构检查禁止 Protocol CMD 直接注入各占用 owner 做准入。
- 5b（PR 2）唯一写方：
  - 5b.1 expand：活动存储（按会话代次、W 写入口登记）。写入两条路径：有当前事务时暂存、提交生效；无事务的入口（如交易邀请在只读单元结束后创建）在执行器内同步写入，与玩法占用同一时刻生效。
  - 5b.2 migrate：按玩法逐项让占用 owner 在其事务内写入活动存储；只为回答「是否占用」而存在的平行索引删除（逐项论证：仅在该索引不承载领域逻辑时删除，否则保留为领域内部状态，活动存储为对外唯一回答）。
  - 5b.3 contract：活动查询改为只读活动存储；删除组合查询中的委托。
- Decision needed: 准入表中 11 处不对称本计划**保持现状**，完成后列给用户裁定（注意事项）。

---

## 阶段 6 幽灵发现（D12）

- Disposition: create a home
- Target:
  - 选中会话进入世界时分配整数会话槽位与绑定代次（会话活性表，Application 写入口，数组 `bindingGeneration[slot]`）；离开生命周期完成时代次加一。连接级槽位不够用：同连接换角色时旧角色条目会匹配新角色的活槽。
  - **角色定向**的出站登记（发给某个选中会话的帧）在登记时冻结目标的选中会话身份与 `(slot, bindingGeneration)`，随条目进入发件箱；**连接级**回包与关闭仍只按物理连接处理，不参与判定。
  - `GameplayOutbox.Complete`（执行器线程）对角色定向条目做 `bindingGeneration[slot] == 冻结代次` 的数组比较；不等即丢弃，并把条目上冻结的会话身份投入内存信箱（按会话身份去重的集合，W 写入口）。
  - 消费端：执行器外 `BackgroundService`（`IGameplayProducerDrain`，census 生产者行）：首条立即，之后约每 3 分钟合并一批，提交内部 CMD `SweepGhostSessionsCommand` → 对每个会话调用离开生命周期（可重复执行）。
  - 只被引用不收消息的占用由阶段 5 的代次校验兜底。

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 6.1 | expand | 会话槽位与活性表、角色定向登记冻结身份与代次、信箱、消费循环与清理 CMD（Complete 中只观察不丢弃） | 出站行为不变 | 单元测试：数组判定、去重、限流（首条立即、3 分钟合并）；census／写入口表登记 | revert |
| 6.2 | migrate（**行为变更**） | Complete 开始丢弃发往幽灵的条目并投递信箱 | 正常会话不受影响 | 注入「离开参与者失败」制造幽灵的测试：下一轮发送后幽灵被清理 | revert |
| 6.3 | contract | 删除只为清理运行态存在的扫描（若阶段 1.5 后仍有残留） | — | 全量 | revert |

---

## 阶段 7 文档与基线同步

| Step | Change | Check |
|---|---|---|
| 7.1 | 更新 `Document/Architecture.md`（新组件、主干、接口类别）、`ProtocolCommands.md`（选角规则）、`GameplayExecution.md`（协调者事务、D9 失败语义）、`EventsAndNotifications.md`（离开通知段与投影器登记）、`CurrentCharacterFacts.md`（活动状态权威、同频道判定）、`DungeonRunKinds.md`（副本离开生命周期）、`DailyRefillSettings.md`（补票并入进入参与者） | 文档链接检查；与代码一致 |
| 7.2 | 更新基线（见下表）并修正偏离报告列出的 12 处基线问题 | — |
| 7.3 | 以 diff 模式重跑 `detecting-architecture-deviations`，确认 D-02、D-06、D-07 消除且无新偏离 | 报告 |

## Baseline Map Update

| Map section | Change | Decision log entry |
|---|---|---|
| Components | 新增 C16「会话生命周期」（进入／离开协调者与参与者登记）、C17「副本离开生命周期」、C18「角色活动」、C19「会话活性与幽灵信箱」；C12 改为「选角／回选协议入口」 | 计划完成记录 |
| Trunk Paths | 「选中会话进入／离开」改为经 C16 的参与者登记；新增「副本离开」主干；新增「幽灵清理」内部来源 | 同上 |
| Authorities | 「角色当前活动」→ C18；「同频道」→ 位置 owner | 同上 |
| Collaboration | 离开通知：领域通知类型 → Protocol 投影器登记 | 同上 |

## After Execution

阶段 7.3：以 diff 模式重跑偏离检测。
