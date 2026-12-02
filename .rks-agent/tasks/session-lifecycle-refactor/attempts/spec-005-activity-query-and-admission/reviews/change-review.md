---
kind: rks-review
target: d1332709a..e2094cd20
round: 2
verdict: approved
route: complete-result
criteria: [code, deliverable]
governing:
  contract: ../TaskContract.md (revision 3)
  spec: ../spec.md（RQ-008 按 8afbf93d2 修订）
  plan: ../plan.md
reviewer: 独立新上下文，未参与 spec-005 的规划与实现
---

# spec-005 完整交付评审

# 第 1 轮（d1332709a..3d03470ff）：changes_required

## 结论

**changes_required**，有 1 个必改项（R1）。

大部分目标已经达成：
- Activities 读取器是每种活动唯一的读取位置。
- 准入表集中保存了冲突集合，30 余个判定点在原位置查表，并映射回原来的拒绝码。
- 组队、恢复疲劳、公会志愿、仓库整理、账号助战、堆叠物品这些协议命令，已经不为准入去注入或调用占用 owner。
- `PartyRunAdmission` 已删除。
- 两个结构守护有效。
- 表征测试一行没改，并且通过。

问题出在 10 处「只有角色标识」的判定点。它们用的是「有当前选中会话就查表，否则手写原式」的双路径：同一个冲突集合在准入表和判定方里各写了一份。这正好违背本 Spec 的核心结果——「冲突规则只写在一张表里」「种类的读法只在 Activities 写一次」。另外，「没有按角色的入口」只是 Activities 自己的 API 形状缺口，不是架构限制。

本结论只覆盖代码与三处文档。AC-009 要求的 `spec-result.md` 和 AC-010 要求的 `verification/completion-evidence.md` 目前都不存在，见「封存前须补」。

## 依据与核对范围

- 准则：reviewing-work 的 Code 与 Deliverable 准则；`Document/ArchitectureReview.md`（阻断形状、架构限制的判据）；`Document/Architecture.md`（依赖环处理、接口后缀、注册）。
- 读过的材料：
  - TaskContract rev 3、spec、plan、admission-recheck（§2、§3.2、§4、§5、§7）。
  - TASK-04～08 的 Result 与 Quick Review，以及控制器对 Networking 失败的处置。
  - 全部生产 diff，以及测试 diff 中改动既有测试的部分。
  - `ActivityAdmissionSourceTests` 的判据与许可清单。
- 复跑（Release，`--no-build`；dll 晚于全部源文件；`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）：
  - Application.Tests `AdmissionCharacterization`＋`Activities`：143 例通过。
  - Protocol.Tests `AdmissionCharacterization`＋`ActivityAdmissionSourceTests`＋`DungeonOwnerRoutingSourceTests`＋`CommandHandlerArchitecture`：60 例通过。
  - 未跑 Networking 与全量测试，全量结果以 TASK-08 和控制器处置为准。

## 核心关注逐项

1. **Spec 目标**
   - 读取器（`CharacterActivityReaders.cs`）逐一包装了 owner 原来的查询方法和键。魔塔只调用 `IsInTower`。
   - 当前会话限定只写在 `CharacterActivityReading` 一处。
   - 准入表的每一行都注明了来源 P／Q，行内按原判定的先后排列。
   - 判定方在原位置把冲突映射为原码，例如 P9 先判站位，再把 `TradeAccepted` 映射为 Trading、其余冲突映射为 WrongPlace。
   - 协议命令只做回包映射。`IDungeonParticipationDomainService` 是三种占位种类的唯一来源。
   - **例外**是 R1 所说的 10 处双路径。

2. **行为保持**
   - `git diff 66c1184d0 3d03470ff -- '*AdmissionCharacterization*'` 为空。这些表征测试从宿主组合的容器取服务（`ProtocolAdmissionCharacterizationServer`、`TownAdmissionCharacterizationWorld`），不依赖本 Spec 改过的夹具，所以「零改动仍通过」是有效的证据。
   - 既有测试的改动只有三类：
     - 补构造参数：`null!`，或包装同一个替身的读取器。
     - 改指向：`ProtocolAlgorithmFixture.PartyAdmission` 用同一批替身构造真实的准入。
     - 替身对齐生产契约：`ScriptedPvpRooms.IsSeated ⇔ FindSeated is not null`；新的非默认成员，装饰器转发、纯替身回答 null。
     - 没有看到改断言的地方。
   - 抽查等价性的结果：
     - P1：豁免时改问 RaidTransferEntry；镜像时另问 MirrorEntry。
     - P9：拒绝码映射与先后。
     - P10：扫描 `IsUsable` 也经同一个 `EligibleTownMember`。
     - P27 巨龙：「冲突 ∧ ¬(重挑 ∧ run 已结算)」与原式等价。
     - P5：同码内读取顺序有调整，所读 owner 无副作用。
     - Q4：由快照改为会话判定，前面已有 `DemandCurrent`，所以会话必是当前会话。
     - Q8：候选都由 `FindByConnection`／`TryGetInWorld` 取得。
     - 以上均与原式等价。
     - 行内命中即停，保证所问的 owner 和读取次数与原来的短路一致，避免可写事务里多登记空参与者。

3. **保留的直接调用与窄入口**
   - 归类属实的保留项：
     - （b）：安图恩换图豁免、巨龙重挑豁免。
     - （a）：幻影塔的 `Pending.OrdinaryEntries`。
     - （c）：塔本座位、摆摊已开、`TryOpen`、街决斗 `active`、P11～P16，以及攻坚小队编组的 run 检查（`Squads.cs:58、110`）。
   - 窄入口只包装判定方原本就依赖的 owner，缺少读取器或读取器重叠时直接抛异常。这满足修订后的 RQ-008，没有隐藏准入判定。
   - 不当的双路径见 R1。南部溪谷的窄入口理由见 S1。

4. **架构**
   - Abstractions／Application 的 `Activities/` 位置正确；注册按领域放在 `AddActivities()`。依赖方向是判定方 → Activities → owner，项目引用检查通过。
   - `IPartyAdmissionDomainService` 放在 Activities，属于 Architecture.md「出现依赖环时抽出上层服务」的做法：决斗席、攻坚、run 三个 owner 都依赖 `PartyService`，队伍契约又被 `PartyBoundaryArchitectureTests` 禁止携带会话身份，而 CMD 只能注入 `*DomainService`。它不是用来绕开依赖环的转发门面，可以接受。
   - Q11～Q15 的 `*Conflict` 成员放在同一时点已被调用的领域服务上，符合 RQ-005。
   - 除 R1 外，没有发现架构漂移。

5. **11 处不对称**：都保留了，并且都有用例锁定。

   | # | 锁定用例 |
   |---|---|
   | 1 | `*_A1_*`，覆盖 P6、P7、P10、P15、P16、P17 |
   | 2 | `P9_A2`、`P10_A2`、`P12_A2` |
   | 3 | `P6_A3`、`P7_A3`、`P20_…another_session`、`P21_A3`、`P5_…underAnotherSession` |
   | 4（部分成立） | `P5_a_private_store_does_not_refuse…`、`P9_A4…`、`P10_A4…`、`P12_A4…`、`P7_A4` |
   | 5 | P1～P4、P24、P26～P28、Q4 的各条用例，以及 `Q4_A5_a_participation_without_a_run_does_not_refuse` |
   | 6 | `Q1_A6`、`Q5_A6`、`P9_P10_A6`、`A6_A7_…not_recovery_sort_or_striker` |
   | 7 | `Q3`／`Q5`／`Q6`／`Q7_A7` |
   | 8 | `P10_A8` |

   - 第 9 条（判定所在层）按可观察结果锁定。
   - 第 10 条（释放方式，部分成立）的代码未动。
   - 第 11 条（拒绝码）由各用例的码断言锁定。

## 必改项

### R1 「只有角色标识」的判定点同时保留表与手写原式，同一冲突集合有两个来源

**证据**：以下 10 处都写成 `sessions.FindByCharacter(c) is { } current ? <查表> : <手写 owner 原式>`：

- `DungeonAdmissionDomainService.cs:276-285`：手写部分复刻了 DungeonEntry、RaidTransferEntry、MirrorEntry 三行。
- `IllusionTowerDomainService.cs:68-70`：复刻 OrdinaryEntryReservation。
- `CharacterItemUseDomainService.cs:77-79`：复刻 TownItemAction。
- P27 的 7 个引擎，都复刻 RunKindEntry：`AltarDungeonEngine.cs:48`、`GoldSilverHornDomainService.cs:39`、`SealedTreasureDomainService.cs:31`、`SouthernDaleDomainService.cs:44`、`HerasDungeonDomainService.cs:29`、`LostLandDungeonDomainService.cs:44`、`TournamentDungeonDomainService.cs:69`。

`FindByCharacter` 返回的就是该账号当前选中的记录（`OnlineStateRegistry.cs:220`），这些行里的种类又都按角色读取。所以两个分支在任何状态下答案相同，查表分支没有带来新的语义，只是把同一个冲突集合多写了一份。

**后果**：
- 这是 `ArchitectureReview.md` 所列的阻断形状「同一判定另写一套口径」，也与本 Spec 的 Outcome 不符：「冲突只写在一张表里」「种类读法只在 Activities 写一次」。
- 根控制器下一步要把 11 处不对称交给用户裁定，5b 还要把查询改成只读活动存储。这两步都只会去改表和读取器，这 10 处的手写分支不会跟着变，会悄悄保留旧口径。例如裁定 P27 也要拒绝塔占位后，只改 RunKindEntry 一行，7 个引擎里「没有选中会话」的分支仍然只问 run。
- （d）分支目前没有任何测试（TASK-05 Remaining 已承认），这种漂移不会被发现。
- 「Activities 没有按角色的入口」是 Activities 自己的 API 缺口，按审核规范不算架构限制。（d）类允许保留对 owner 的直接调用，但并不要求在判定方里另写一份冲突集合。

**最小改法**：
1. 在 Activities 中提供一个按角色的准入入口，例如 `CharacterActivityReading.ConflictOfCharacter(ActivityAdmission, CharacterId, params ReadOnlySpan<ICharacterActivityReader>)`，必要时在完整准入上提供对应入口。
2. 这个入口只接受「行内种类都按角色读取」的行，遇到按会话键的种类直接抛程序错误。
3. 它按行内顺序、命中即停，用读取器按角色读取。可以让按角色读取的读取器多一个 `Read(CharacterId)`，也可以在入口内部先尝试 `FindByCharacter` 再回落；两种写法都与原式等价。
4. 10 处判定方改为只调用这个入口，删除手写的 owner 原式和为它保留的 owner 注入（P1 的 `runs` 仍供（b）类豁免使用）。
5. 补单元测试：没有选中会话但占用残留的角色，经这个入口仍然被拒绝。这样锁住（d）的现状。

这样（d）的语义没有变（仍按角色命中），冲突集合与种类读法回到唯一来源。

## 建议项（不阻塞）

- **S1 南部溪谷的窄入口理由。** 修订后的 RQ-008 写的是「新增依赖、使部分模块组合无法解析」。南部溪谷改用窄入口，实际原因是完整准入在进入世界时多构造一批 owner，改变了 Networking 用例的时序。spec-result 里应如实写出这个理由，或者顺手把 RQ-008 的措辞补上。另外，完整准入和窄入口现在各有十余处使用方，选哪一种由夹具和时序决定。建议在 `ActivitiesRegistration` 的注释或阶段 7 的文档中写明选择规则，避免后来者随意挑选。
- **S2 守护的已知缺口。** `ActivityAdmissionSourceTests` 的 `OwnerQuery` 可以补上 `FindOwned`（专家商店 `HasOpenStore` 的同义读法）；不补的话，在类注释的已知缺口中写明。
- **S3 `ICharacterActivityQuery` 目前没有生产调用方。** 这是 RQ-002 要求的结果，为 5b 准备，已有单元测试。spec-result 中写一句，避免它被当成空壳抽象。
- **S4 生产注释中的 `spec-005 RQ-008`／`category d`／P、Q 编号。** 这些编号离开 `.rks-agent/` 就读不懂。建议在阶段 7 改成能独立读懂的表述，TASK-08 的 Quick Review 已提过。

## 封存前须补（不属本轮代码判定）

- `spec-result.md`（AC-009／RQ-011）需写入以下内容：
  - 准入表 ↔ P／Q 对照表，包括 P20 拆出的 ExpertJobCraft 行，以及不入表的理由。
  - AC-005 清单，可直接用 TASK-08 的表。R1 修正后，（d）项要同步改写。
  - 窄入口清单及各自理由：依赖环、部分模块组合、南部溪谷时序。
  - 攻坚小队编组 run 检查，归（c）。
  - Q4 在 `await` 之后改为会话判定，单执行器下不可达。
  - 11 处不对称清单与锁定用例（见上表）。
  - 测试改动的逐条记录。
- `verification/completion-evidence.md`（AC-010）需写入：Networking 时序不稳定用例的处置（`CeraShopRecipientWireTests`、`EquipmentUpgradeWireTests.Lucky_tickets…` 等）。R1 修正后，要在新的完成提交上重新取得新鲜证据。

# 第 2 轮（3d03470ff..e2094cd20）：approved

```yaml
kind: rks-review
round: 2
verdict: approved
```

## 范围

本轮只核对 R1 是否已解决，以及修正是否带来新的核心问题。

- 依据：`git diff 3d03470ff e2094cd20` 的生产代码与测试改动。`reviews/remediation-r1.md` 只作为线索，未作为证据。
- 复跑：Release，`--no-build`，dll 晚于全部源文件，带 PVF。Application.Tests 中以下测试共 325 例，全部通过：`AdmissionCharacterization`、`Activities`（含新增的 `CharacterActivityAdmissionByCharacterTests`）、`CharacterItemUseTests`、`MirrorDungeonEntryTests`、`DungeonEntryMaterialTests`、`IllusionTowerDomainServiceTests`、`DependencyGraphArchitecture`。
- 遵照控制器要求，未跑 Networking 和全量测试。

## R1：已解决

**单一路径**

- Activities 新增 `CharacterActivityReading.ConflictOfCharacter`，与 `Conflict` 共用同一张表的同一行、同一套读取器覆盖校验，以及同一个「按行序、命中即停」的 `FirstConflict`。唯一的区别是不做当前会话限定。
- 「按角色读取」只写在 `ICharacterKeyedActivityReader.Read(CharacterId)` 里。各读取器的 `Read(session)` 都委托给它，所以按会话和按角色读到的是同一个 owner 查询。
- 原来的 10 处双路径都改成只调用这个入口，手写的 owner 原式全部删除：P1、P3、P22 物品场所、P27 的七个引擎。检索结果显示，`World/` 与物品场所中已经没有 `FindByCharacter ? … : …` 形状；唯一剩下的 `GuardianAltarDomainService.cs:92` 是取本会话，用于 `IsSelecting`，不属于（d）类。
- 随之删除的多余注入：P1 的 `tower`、`participation`；物品场所的 `participation`、`sessions`；四个引擎的 `runs`、`sessions`。P1 的 `runs` 仍用于（b）类安图恩换图豁免，保留合理。

**行为等价**

- 原来的（d）分支本来就按角色读取。查表分支取到的是 `FindByCharacter` 返回的当前选中会话，读取器也按角色读取，所以两条分支原本就等价，改成按角色读取不改变结果。
- P1 的三种情况逐一核对：
  - 豁免时问 RaidTransferEntry，即只问幻影塔座位，与原式 `F ∧ ¬豁免 ∨ Ti` 中 F 被豁免的情况一致；
  - 非豁免时问 DungeonEntry，依次读三种占位和幻影塔座位；
  - 镜像时另问 MirrorEntry，即 run。
- P3 问 OrdinaryEntryReservation，只看两种塔模式，等价于原来的 `Mode: not Ordinary`。
- P27 问 RunKindEntry，只看 run。
- 表征测试在本轮零改动，仍然通过。

**新增守护有效**

- 传入按会话读取的读取器，或某行含有按会话读取的种类时，直接抛程序错误。交易、街决斗、专家商店、攻坚招募都不能用角色查询，这一点有用例锁定。
- 有用例从注册表反推「按角色读取的读取器集合」，新增或修改读取器时能察觉。
- 有用例锁定「没有选中会话但占位残留的角色，物品场所仍判为副本」，补上了第 1 轮所说的（d）类无测试缺口。

**既有测试改动**

只删去被移除的构造参数，或补传按角色读取的读取器，没有改任何断言。`CharacterItemUseTests` 只新增了上面那条用例。

## 新问题

没有阻断问题。

一处轻微不一致，作为建议记录：赫拉斯、失落之地、封印宝藏三个引擎原来注入完整的 `ICharacterActivityAdmission`，现在改成 `CharacterActivityReading` 加 run 读取器。原因是按角色查询只有带读取器参数的入口，没有完整准入版本；而它们本来就依赖 run 存储，没有新增依赖边。这个理由不在修订后 RQ-008 列出的情形中（依赖环、部分模块组合无法解析）。建议在 spec-result 的窄入口清单中写成「（d）类按角色入口只接受显式读取器」，或者补充 RQ-008 的措辞。它与第 1 轮的 S1 属于同一类，可以一并处理。

第 1 轮的 S1～S4 和「封存前须补」仍然有效：`spec-result.md`、`verification/completion-evidence.md` 尚未产出，需要在完成提交 `e2094cd20` 或之后的提交上取得新鲜证据。
