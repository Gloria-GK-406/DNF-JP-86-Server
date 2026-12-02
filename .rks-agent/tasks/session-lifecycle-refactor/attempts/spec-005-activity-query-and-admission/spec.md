---
kind: rks-spec
contract:
  path: ./TaskContract.md
  revision: 3
state: ready
---

# Specification: 角色活动只读查询与集中准入表

## Why and Outcome

「这个角色现在是否被某个活动占用」今天由四十余个判定点各自回答：每处自己挑要查的占用 owner、自己拼条件，同一占用在不同判定方口径不同（盘点 11 处不对称），一部分判定还写在协议 CMD 里。新增一种占用时，沿引用找不到所有判定方。

完成后：

- 新领域 `Activities` 是「会话在做什么」的唯一读取入口。每种活动怎样从它的 owner 读出、怎样按会话限定，只在这里写一次。
- 「哪个动作与哪些活动冲突、按什么先后」只写在一张准入表里。表按 Spec baseline 现状逐行填写，现有不对称成为表中不同的冲突集合。
- 判定方只决定在哪一步问哪一行、把冲突映射成自己的拒绝码。协议 CMD 不再为准入直接注入或调用占用 owner。
- 可观察的准入结果与 Spec baseline 一致。

本 Spec 只做只读组合（方案 5a）。活动存储、owner 在事务内写入活动属于 5b。

## Definitions

- **占用 owner**：现有保存某种占用的领域服务，编号 O1～O17 见 [admission-recheck.md](admission-recheck.md) §1。
- **判定点**：现有对占用做拒绝判定的代码位置。P1～P28、Q1～Q19 的位置、条件、拒绝结果与对象见 [admission-recheck.md](admission-recheck.md) §2，它是本 Spec 的现状依据（基于 Spec baseline `846304195`；原盘点 `inventory-dungeon-admission-outbox.md` 只作索引）。
- **活动（activity kind）**：活动查询返回的一个种类。种类按「能原样表达现有不对称所需的最小粒度」切分，不为 5b 预设更细的种类。下表是现状要求的切分，实施中若证明某个种类可合并或须再拆，以不改变任何判定结果为准，并在 spec-result 中说明。

  | 种类 | 读自 | 为什么单列 |
  |---|---|---|
  | 普通副本占位、幻影塔占位、魔塔占位 | O1 `IDungeonParticipationDomainService.Find` 的 Mode | P3 只拒绝非普通模式，P24 只拒绝魔塔模式 |
  | 幻影塔座位、魔塔座位 | O2／O3 `IsInTower(CharacterId)` | P1 查幻影塔座位，P2、P4 查本塔座位；旧代次座位残留时与占位不同 |
  | 普通副本 run | O4 run 查询的 `Find(CharacterId)` | P25～P28、Q4、P1 镜像分支只问 run |
  | 决斗席、练习房席 | O5 `FindSeated` | Q15 只拒绝练习房 |
  | 交易（未接受）、交易（已接受） | O7 `Find(session)` 的 `Accepted` | 不对称 2：转职只拒绝已接受 |
  | 街决斗邀请、街决斗对局 | O8、O9 `Find(session)` | 根控制器列出的活动；现只被 owner 自身判定使用 |
  | 摆摊 | O10 `Find(CharacterId)`（已按店主是否在世界过滤） | P7 |
  | 专家商店（本会话开设）、专家商店（本角色开设） | O11 `HasOpenStore(SelectedSessionIdentity)`／`HasOpenStore(CharacterId)` | 不对称 3：两种键 |
  | 攻坚招募 | O12 `IsRecruitingMember(session)`（不含留席） | Q3、Q5～Q7 |

- **当前会话**：会话 `s` 是其账号当前的选中会话（`ISelectedSessionDomainService.Find(s.AccountId) == s`）。
- **非活动前提**：城镇站位、真实／虚拟队伍、同频道、在线与否、决斗频道、大厅就绪、守护祭坛选择窗口等。它们仍由各自 owner 回答，不入准入表；判定方按现状在原来的先后位置检查。
- **保留类别**：Constraints 中允许保留对占用 owner 直接调用的（a）本事务暂存预留、（b）运行身份比较的豁免、（c）owner 对自身占用的互斥、（d）判定对象只有角色标识且会话键表达不了。

## Scope

包含：

- 准入矩阵表征测试（方案 0.4），在任何迁移之前提交。
- `Activities` 领域：活动种类、只读活动查询、准入表与按动作查表的入口，及其单元测试与登记（DI、写入口表、状态普查等现有守护要求的登记）。
- 判定方迁移：P1～P17、P19～P28 中做占用判定的部分；Q1、Q3～Q8、Q11～Q15 下沉到 Application 后经准入表回答；`PartyRunAdmission` 删除。
- 删除被替代的自拼查询；新增 Protocol 侧结构守护；同步改动受影响的既有源码守护（`DungeonOwnerRoutingSourceTests` 的许可清单）。
- 因改名、移动、删除而失效的现行文档语句的最小修正。

不包含：5b 的活动存储与写入；占用 owner 存储方式的任何改变；非活动前提的回答者；只用于按所在副本分派或决定投影内容的查询（`DungeonLocator` 及其调用方、P29 等）；「要求处于某活动」的前提（Q12 的「须在 run 中」、Q18）与离场流程内部判定（Q19）；拒绝码与协议回包本身；阶段 6、7。

## Requirements

| ID | Requirement |
|---|---|
| RQ-001 | 迁移前，以表征测试锁定每个做占用判定的判定点的现状：对其每个冲突活动，至少一个「被拒 + 拒绝码／失败原因」用例；对 11 处不对称中涉及该判定点的「不查」一侧，至少一个「不被拒」用例。测试经判定方对外入口（领域服务接口或协议命令）断言，不调用将被删除的内部类型，不断言帧细节。 |
| RQ-002 | `ICharacterActivityQuery`（Abstractions）以 `SelectedSessionIdentity` 为键，返回该会话当前的活动种类集合。查询只组合现有 owner 的现有查询方法，不持有可变状态，不写任何 owner；查询的会话不是当前会话时返回空集；离线与频道不作为活动。在可写事务内调用时，读到的与原判定方在同一时点直接调用 owner 读到的一致（含事务暂存）；不得调用有登记副作用的 owner 查询（如魔塔 `Find(session)`）。 |
| RQ-003 | 准入表是一份数据：每行一个动作，给出按先后排列的冲突活动；按动作和活动集合查询时返回排在最前的冲突种类（无冲突为空）。每行注明来源 P／Q 编号。拒绝码映射不在表中。 |
| RQ-004 | P1～P17、P19～P28 中对占用的判定改为：取活动（RQ-002，或 RQ-008 的窄查询）→ 按本判定点的动作查表 → 把冲突映射为原拒绝码。判定点内原有的先后次序（含与非活动前提交错的次序）与拒绝码保持不变；需要在不同步骤问不同冲突集合时，用不同的行。 |
| RQ-005 | Q1、Q3～Q8、Q11～Q15 中的占用判定移入 Application：有对应且已在同一时点被调用的领域服务时移入该服务，否则由 Activities 提供的准入入口回答；Protocol 只把领域结果映射成原回包。`PartyRunAdmission` 删除。Q2、Q9、Q10、Q12 的「须在 run 中」、Q16～Q19 不入表，理由在对照表中写明。 |
| RQ-006 | 「在副本中」的各种拼法（P1、P2、P3、P4、P5、P25、P26、P27、P28、Q4，以及只问占位的 P9、P19、P20、P22、P24、Q8、Q11～Q14）全部经活动查询的占位、座位、run 种类回答；各拼法的差别写成准入表中不同的冲突集合，占位种类的唯一来源是 `IDungeonParticipationDomainService`。 |
| RQ-007 | 判定方不再直接调用占用 owner 做占用判定，仅保留属于（a）～（d）类的直接调用，每处写明类别与理由；（d）只用于「判定对象是他人且只有角色标识」或「角色已断线而占用仍在」，当前会话自己的判定不归入（d）。owner 对自身占用的检查（如交易互斥、摆摊已开、决斗房入座、攻坚成员、塔本塔座位、街决斗 `active`）属（c），可保留也可改经表。 |
| RQ-008 | 若某判定方注入完整活动查询会造成依赖环（判定方本身是占用 owner，或被某个 owner 依赖），或会给判定方新增它原本没有的依赖、使既有的部分模块组合（如只组合 Application、Infrastructure、Persistence 的测试夹具）无法解析，它可改用 Activities 提供的、只含所需种类的窄查询；窄查询只包装判定方原本就依赖的 owner，种类的读法与会话限定仍只写在 Activities 中一次。 |
| RQ-009 | 新增结构守护：Protocol 生产代码不得为准入直接注入或调用占用 owner；守护以具名许可清单区分分派／路由、投影内容、owner 自身流程与非冲突前提，未列入的新用法失败。`DungeonOwnerRoutingSourceTests` 的许可清单随迁移同步收紧。 |
| RQ-010 | 可观察准入结果与 Spec baseline 一致：对每个判定点，被拒与否、拒绝码／失败原因、回包与日志以外的副作用不变。判定移入写单元带来的并发时序差异（如 `Document/PvpDuel.md` 记载的组队查决斗席窗口消失）可以接受，须在 spec-result 中列出。无法在不改结果的前提下统一之处保持现状并列出。 |
| RQ-011 | spec-result 给出：准入表 ↔ P／Q 对照表（含不入表理由）；与原盘点的差异；保留直接调用清单及类别；11 处不对称的现状清单与锁定测试；表征测试对照表；测试改动逐条记录；行为差异与需实机确认事项。 |

## Acceptance Criteria

| ID | Covers | Criterion |
|---|---|---|
| AC-001 | RQ-001 | 表征测试位于第一个迁移提交之前的提交中，并在该提交上通过。对照表中每个做占用判定的判定点都有至少一条用例，每处不对称都有锁定用例（第 9 条锁可观察后果；第 10 条可引用现有扫描与离开测试；无法锁定的写明理由）。 |
| AC-002 | RQ-001、RQ-010 | 同一批表征测试在完成提交上通过；两个提交之间对它们的改动只限改指向且断言等价、补传构造参数两类，并逐条记录。 |
| AC-003 | RQ-002 | 单元测试：每个活动种类各有命中与未命中；给定一个角色先后两个会话、新会话处于某活动时，以旧会话查询返回空集；查询类型没有可变实例字段（状态普查或反射断言）；魔塔座位的读取不登记观察（在可写事务内调用后，魔塔提交冲突校验与不调用时一致，或以源码断言只调用 `IsInTower`）。 |
| AC-004 | RQ-003 | 单元测试：给定活动集合，查表返回该行排在最前的冲突；不在行内的活动不产生冲突。每行的来源 P／Q 注释与对照表一致。 |
| AC-005 | RQ-004、RQ-005、RQ-006、RQ-007 | 在完成提交上检索 Application 与 Protocol 中占用 owner 的判定方法调用（`IsInTower(`、`HasOpenStore(`、`IsSeated(`、`FindSeated(`、`IsRecruitingMember(`、占位 `Find(`、run `Find(` 用于拒绝、`trades.Find(`、`privateStores.Find(`／`storeQuery.Find(`），每处都在 spec-result 的「迁移／保留／不入表」清单中有归类与类别；`PartyRunAdmission` 不存在。 |
| AC-006 | RQ-008 | 生产组合通过 `DependencyGraphArchitectureTests`、`RequiredDependencyArchitectureTests`、`RegistrationArchitectureTests`；使用窄查询的判定方在 spec-result 中列出，并逐个说明理由（依赖环，或部分模块组合无法解析）。 |
| AC-007 | RQ-009 | 结构测试在 `Category=Unit` 中通过，含：对当前代码通过；一个违规反例被拒绝；许可用例通过；扫描确实找到 Protocol 文件（防空扫断言）；许可清单多一项或少一项都报错（若清单按次数钉住）。 |
| AC-008 | RQ-010 | 现有准入相关测试不改测试体即通过；断言旧内部结构的测试改指向并断言等价内容，逐条记录；只因构造依赖变化补传参数的调整逐条记录。 |
| AC-009 | RQ-011 | spec-result 含所列各节。 |
| AC-010 | 全部 | 完成提交上：Release 构建 0 警告 0 错误；`Category=Unit` 全部通过；三项非 Unit 守护的失败身份是 [verification/baseline.md](verification/baseline.md) 记录集合的子集；带 PVF 的全量测试失败身份是 `verification/baseline-failures.txt` 的子集；`Tool/ProjectReferences/check.py` 通过。 |

## Constraints

- 只改 Application、Protocol、Abstractions 与测试；不改 Persistence、Data 的持久化形状，不改占用 owner 的存储与写入时点。
- 遵守分层与项目引用（Application 不依赖 Protocol）；构造依赖不用 `Func`／`Lazy`／`IServiceProvider` 推迟。
- 判定方的拒绝码、拒绝枚举与协议回包不改名、不合并。

## Success Evidence

- EV-001（AC-001、AC-002）：表征测试提交与完成提交上的测试运行结果；两提交间这批文件的 `git diff`。
- EV-002（AC-003、AC-004、AC-007）：Activities 与守护的单元测试。
- EV-003（AC-005、AC-006、AC-009）：spec-result 的对照表、保留清单与依赖环说明，以及完成提交上的检索输出。
- EV-004（AC-008、AC-010）：`verification/completion-evidence.md`。
