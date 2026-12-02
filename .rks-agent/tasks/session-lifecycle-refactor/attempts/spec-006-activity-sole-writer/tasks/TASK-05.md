# TASK-05 — 商店族写方（摆摊、专家商店）与全种类双读对照检查点

## Task Unit Contract

- Revision: 1
- Outcome and references: `PrivateStoreDomainService`（O10：`PrivateStall`）与 `ExpertStoreDomainService`（O11：`ExpertStoreOfSession`／`ExpertStoreOfCharacter`）写入活动存储；3 种加入双读对照后，`Compared` 覆盖全部 16 种；在本单元提交上完成全种类双读对照检查点（运行 Unit、三项守护与全量含 PVF，记录结果）。本单元提交即 AC-006 的对照提交。Spec RQ-002、RQ-003、RQ-006；AC-006；Plan T-005、T-006。
- Owned boundary: 两个 owner 的生产文件；`CharacterActivityReading.Compared`；测试夹具中为共用存储所做的调整与新增测试。不改准入表与准入表征用例。
- Required checks: Release 0 警告（`--no-incremental`）；全部测试工程 `Category=Unit` 全绿；三项非 Unit 守护失败身份不超出基线；全量测试（全部测试工程，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）失败身份都在 `../verification/baseline-failures.txt` 中（已知时序不稳定的单独复跑区分），对照不一致为 0；`python3 -B Tool/ProjectReferences/check.py` 通过。
- Dependencies: TASK-04
- Result review: required — 本单元是切换前的最后一道对照把关：若全量对照有遗漏的测试工程或被误归为基线失败的不一致，切换后存储错误将无对照可发现；两个 owner 的派生口径（在世、两种键）也需核对。

## Detailed Plan

通用规则同 TASK-02／04（只在 owner 可见回答真正变化处以相同条件写；写入方式按回滚语义；写入与清除汇聚在 owner 内部私有方法；只为新变为占用的会话写入占用）。

1. **摆摊（O10）**：读取器口径 `Find(CharacterId)`：`stalls` 中有该角色且 `sessions.IsInWorld(stall.Owner)`。存储已在读取时对 `PrivateStall` 要求持有会话在世（TASK-01），所以写方只需镜像 `stalls` 字典：写入 `Hold(PrivateStall, owner.CharacterId, stall.Owner, …)`，清除 `Drop(PrivateStall, character, …)`。找出 `stalls` 的全部增删点（`OpenAsync` 直接加入；关闭在提交应用中移除；离开参与者撤摊；退还任务等），按各自时点用 Immediate（或若某处随事务暂存则 Staged）。确认替换旧摊位（旧 owner 不在世时被新摊位覆盖）时 holder 更新。
2. **专家商店（O11）**：口径 `HasOpenStore(session)` = `open[c].Owner == session`；`HasOpenStore(CharacterId)` = `open` 含 c。写入点 `TryOpen`（`open.Add`）：`Hold(ExpertStoreOfSession, store.Owner, Immediate)` 与 `Hold(ExpertStoreOfCharacter, c, store.Owner, Immediate)`；释放点私有 `Remove(store)`（`CloseOwned` 与暂存关闭的提交应用都经它）：Drop 两种。确认 `open` 没有其他增删点。表征用例 `P20_an_expert_store_held_under_another_session_of_the_character_still_refuses_crafting`（`TryOpen(other)`，other 非当前选中）须在对照下通过：按角色种类以角色命中，按会话种类不命中。
3. `Compared` 加入 3 种，检查它等于 `CharacterActivityReading.All`（可加一个断言或单元测试）。
4. 测试夹具同前；新增测试（`Category=Unit`）：摆摊开、关、撤摊、持有会话不在世时不命中；专家商店开、关、另一代次持有只命中按角色种类。
5. **全种类对照检查点**：按 Required checks 运行全部测试工程；对每个非基线失败与每个对照不一致归因并修正（写方缺陷修写方；夹具未共用存储修夹具；口径无法复现则停下报告）。在 Result 中记录：运行的测试工程与命令、各工程失败数与是否全在基线、不一致的数量（应为 0）及处置。原始输出放 scratchpad，Result 只写结论。

记录：Result 中给出 3 种的写入点／释放点（文件:方法）、写入方式、改动的既有测试及类别，以及检查点结论。

## Result

- Outcome: done
- Changed（生产 3 个文件，测试 13 个修改文件 + 2 个新增文件；对照集合 `CharacterActivityReading.Compared` 加入 `PrivateStall | ExpertStoreOfSession | ExpertStoreOfCharacter`，现等于 `CharacterActivityReading.All`，16 种全部对照）：

| 种类 | O | 写入点 | 释放点 | 方式 |
|---|---|---|---|---|
| PrivateStall | O10 | `PrivateStore/PrivateStoreDomainService.cs`：`OpenAsync`（`stalls[c] = stall` 之后，含覆盖持有会话已不在世的旧摊位）→ 私有 `Track(seller)` | `Withdraw`（`stalls.Remove` 之后）；`StallChanges.CommitAsync`（仅当 `stalls[seller]` 仍是所见摊位、实际移除之后；`CloseAsync` 与 `ReturnAbandonedAsync` 都经它）→ 同一 `Track` | Immediate |
| ExpertStoreOfSession／ExpertStoreOfCharacter | O11 | `Sessions/ExpertStoreDomainService.cs`：`TryOpen`（`open.Add` 之后）→ 私有 `Track(store)` | 私有 `Remove(store)`（`open.Remove` 之后；`CloseOwned` 与 `PendingClosures.CommitAsync` 都经它）→ 同一 `Track` | Immediate |

  - `Track` 按 owner 自己的状态重算，结果在就 Hold、不在就 Drop：摆摊镜像 `stalls` 字典，Hold 时 holder 为 `stall.Owner`；在世条件不在写方，由存储读取时对持有会话判 `IsInWorld`，与 `Find` 的 `sessions.IsInWorld(stall.Owner)` 同一条件。专家商店按会话种类用 `FindOwnedLocked(owner)`（即 `HasOpenStore(session)`），按角色种类用 `open.TryGetValue(c)`（即 `HasOpenStore(c)`），Hold 时 holder 为 `open[c].Owner`。两个 owner 的增删点已全部核对：`stalls` 只有上述三处（`Title` 变化不影响 `Find`）；`open` 只有 `TryOpen` 的 Add 与 `Remove` 的 Remove。
  - 写入方式：两个 owner 都在自身锁内直接改字典，关闭的暂存在 owner 自己的提交应用中执行，事务内 `Find`／`HasOpenStore` 看不到未提交的关闭，回滚时也不执行。因此一律 Immediate，与 owner 改字典同处、同时点；在提交应用中写，与 TASK-03、TASK-04 的做法相同。锁顺序是 owner 锁 → 存储锁，存储不回调 owner。
  - 构造：两个 owner 的主构造各加 `CharacterActivityStore activities`，DI 自动解析，注册不变。
  - 新增测试（全部 `Category=Unit`，共 8 例）：
    - `PrivateStore/PrivateStoreVisitTests.Activities.cs`（`PrivateStoreVisitTests` 改为 partial，方法级 Trait），4 例：开摊后命中、`Withdraw` 后清除；`CloseAsync` 回滚后仍命中，提交前仍命中、提交后清除；持有会话离开世界后不命中，新代次在旧摊位上重开后以新会话持有（旧会话回到世界、新会话离开后不命中，证明 holder 已更新）；退还任务撤下无人摊位并提交后，卖家回到世界也不命中（证明条目已删除，而不只是被不在世遮住）。每一步同时断言 `Find`、`ReadCharacter`、`Read` 三者一致。
    - `Sessions/ExpertStoreActivityTests.cs`，3 例：开店后两种都命中、`CloseOwned` 后清除；`StageCloseOwned` 回滚与提交前仍命中、提交后清除；以同角色另一代次 `TryOpen`（P20 表征用例的布置），对当前选中只命中按角色种类，按会话种类不命中，以当前选中 `CloseOwned` 不影响，另一代次关闭后清除。断言经 `CharacterActivityReading.Read` + 真实 `ExpertStoreActivityReader`，同时走对照钩子。
    - `Activities/CharacterActivityReadingTests.Every_kind_is_compared_with_the_activity_store`：断言 `Compared == All`。
  - 改动的既有测试（RQ-009 类别）：
    - 构造补参，与读取共用存储：`PrivateStoreVisitTests.World`（一个存储同时给 reading、摆摊与专家商店，并公开为 `Activities`）、`OccupancyDepartureTests.Stalls`（传 `world.Activities`）、`SessionDepartureHarness`（`Stores` 改用 `Activities`，`Activities` 提前构造）、`ProtocolAlgorithmFixture.Stores`（缺省专家商店改用传入的存储，否则新建）。
    - 构造补参，存储不被读取（离开、相邻入场、写断言等只直接用 owner 的夹具，补一个独立存储）：`GameplayWriteAssertionTests`、`SelectCharacterReturnTests`、`OnlineUserServiceTests`、`PvpBattleDomainTests`、`PvpLobbyEntryTests`、`SelectedSessionPartyCleanupTests`、`SessionAdjacentEntryTests`（4 处）、`SessionGenerationOwnershipTests`（5 处）。
    - 提交改在执行器上：`PrivateStoreVisitTests.A_close_takes_the_stall_down_when_it_commits` 原在执行器外 `CommitAsync`，摆摊关闭的提交应用现在写存储（带写断言），因此改为 `TestGameplay.RunAsync` 内提交，与生产中事务都在执行器作业内提交一致；断言不变。
    - 未改任何 `*AdmissionCharacterization*` 文件（`git diff --stat` 为空），未改准入表。
- 检查点结论（AC-006，全种类双读对照）：
  - 运行的测试工程（解决方案中的全部 9 个）：Application、Protocol、Networking、Host、Persistence、Infrastructure、HttpApi、Pvf、`Tool/DbMigrate.Tests`；命令为逐个 `dotnet test <工程> -c Release --no-build`，带 `PVF_ARCHIVE_PATH=$HOME/Downloads/Script.pvf`，在 `--no-incremental` 的最终构建上运行。
  - 失败数：Application 25、Protocol 27、Networking 17、Host 3、Persistence 4、Infrastructure 1、HttpApi 0、Pvf 0、DbMigrate 0。逐个比对 `baseline-failures.txt`，全部在基线中（Persistence 两个 Theory 的参数跨行，按首行前缀与基线第 50、51 行对上）。已知时序不稳定的用例没有出现在基线之外，不需要单独复跑。
  - 对照不一致：在全部输出中搜索钩子文本 "Activity store disagrees"，数量为 0。本单元过程中也没有出现过对照报错。
- Why：
  - 写入集中在 owner 改字典的同一私有点，条件就是 owner 自己的读法，所以任何时点存储都复现读取器的回答。摆摊只镜像字典而不复刻 `Find` 的在世判断：在世判断由存储在读取时对持有会话做（TASK-01 已落），这样持有会话离开世界不需要任何写入，也不会出现「离开时没人写」的窗口。
  - Hold 只发生在新变为占用的时点（`OpenAsync`、`TryOpen`），释放点只 Drop，所以不会在 `EndSession` 之后把已离开会话的条目写回。
- Checks（原始输出在 `/private/tmp/claude-501/-Users-puxianguo-project-DNF-JP-86-Server/bd77a8c2-fd2b-4029-95f7-b19912636fc1/scratchpad/spec006/task05/`）：
  - `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告 0 错误（`build.txt`）。
  - `Category=Unit`：Application 1646 通过 0 失败（含新增 8 例），Protocol 1155、Networking 28、Host 25、Infrastructure 23、HttpApi 1、Pvf 37 全部通过；Persistence、DbMigrate 没有 Unit 用例（`unit-*.txt`）。
  - 守护（`guards.txt`）：`GameplayWriteEntryTableTests` 未分类 8 个、`GameplayStateCensusTests` 未登记 14 个、`ItemLifetimeSourceTests` 为 `CeraShopRuleService.cs:123`，与 TASK-04 的 `guards-final.txt` 逐行相同，即与基线相同。新增的 `Track` 都是私有成员，不进写入口表；两个 owner 在普查中仍是已登记的 write entry。
  - 全量（含 PVF）：见检查点结论（`full-*.txt`，比对脚本 `compare.py`）。
  - `python3 -B Tool/ProjectReferences/check.py` 通过（`check.txt`）。`git ls-files --eol` 显示两个 CRLF 文件（`PrivateStoreDomainService.cs`、`PrivateStoreVisitTests.cs`）仍为 CRLF，其余为 LF；`--ignore-cr-at-eol` 统计与普通统计相同，没有整文件改写；新文件为 ASCII／LF。
- Remaining：
  - 交控制器处置（与 TASK-03 Remaining 及其评审发现 1 同类，属 Spec 层的行为变更，不是写方缺陷）：专家商店按角色种类在离开步骤失败时会分叉。如果 `ExpertStoreDepartureParticipant` 的 `CloseOwned` 失败，owner 的 `open[c]` 仍记着已离开的会话，`HasOpenStore(c)` 仍为真；而 `EndSession` 照常删除 holder 为该会话的 `ExpertStoreOfCharacter` 条目。同角色的后继会话被按角色询问时，存储不再回答占用，直到该店被关闭。双读对照在这种情况下会报错；本次全量没有用例触及。摆摊没有这种分叉：旧摊位的持有会话不在世，`Find` 与存储都不回答。
  - 只直接使用专家商店 owner、不经读取的夹具（离开、相邻入场等）各自补了一个独立存储，对照对它们没有检验力，也不需要；TASK-07 切换后读取只问存储，届时若有测试经这些夹具表达专家商店占用，须改为与读取共用存储。
  - 偏离计划：专家商店测试放在新文件 `Sessions/ExpertStoreActivityTests.cs`（轻量夹具 + 真实读取器经对照钩子），没有放进离开夹具；计划没有要求离开路径的用例，故未新增。另把一个既有摆摊测试的提交移到执行器上（见上）。

## Quick Review

### Independent Quick Review R1

- 评审对象：TASK-05 执行第 1 轮的 Result；合同 Revision 1，无修订；归属改动为 HEAD `0e8e6b25a` 之上的未提交工作区（生产 3 个文件、测试修改 13 个、新增 2 个）。
- 范围与依据：Task Unit 快速评审，加 Code 准则，只看本单元的局部范围；对照 Spec RQ-002／003／006／009、`CharacterActivityReaders.cs` 的读取口径、`CharacterActivityStore` 的语义，以及 `verification/baseline.md` 与 `baseline-failures.txt`。

```yaml
kind: rks-review
verdict: approved
```

**核对结论（决定性证据）**

1. **摆摊（O10）的增删点完整。** `stalls` 只有三处增删：`OpenAsync` 的赋值、`Withdraw` 的 Remove、`StallChanges.CommitAsync` 的 Remove。三处之后都在 `gate` 内调用 `Track`，`Title` 的变化不影响 `Find`。
   - 覆盖旧代次摊位：`OpenAsync` 只在旧摊位的持有会话不在世时覆盖，`Track` 随后以新的 `stall.Owner` 写 Hold，holder 随之更新。
   - 退还任务：`ReturnAbandonedAsync` 经 `Pending.Remove`，在提交时移除。提交应用里有 `ReferenceEquals(current, stall)` 守卫，已被新代次替换的摊位不会被 Drop，与字典的变化一致。
   - 回滚：`StallChanges.RollbackAsync` 只动 `reservations`，字典不变，存储也不写，两边一致。
   - 读取口径：存储的 `Stall()` 对 holder 判 `IsInWorld`，与 `Find` 的 `sessions.IsInWorld(stall.Owner)` 是同一条件。离开时 `EndSession` 删除条目后，旧会话已经释放，`Find` 也不会再回答，两边一致。
2. **专家商店（O11）的增删点完整。** `open` 只有 `TryOpen` 的 Add 和私有 `Remove` 的 Remove 两处；`CloseOwned` 与 `PendingClosures.CommitAsync` 都经 `Remove`。暂存关闭在回滚时不改 `open`，存储也不写。
   - 按会话：`Track` 用 `FindOwnedLocked(owner)`，即 `HasOpenStore(session)`，写入 BySession 种类。
   - 按角色：用 `open.TryGetValue(c)`，即 `HasOpenStore(c)`，holder 取 `current.Owner`，写入 ByCharacter 种类。
   - 另一代次持店：P20 布置下只命中按角色种类；`ExpertStoreActivityTests` 第 3 例经对照钩子验证了这一点。
3. **写入方式与时点。** 一律 Immediate，与 owner 改字典处在同一把锁、同一时点。提交应用里的写入依赖执行器写断言：`CloseAsync`、`ReturnAbandonedAsync`（由调度任务经 `WriteResultAsync` 调用）、`Withdraw`（离开参与者）、`StageCloseOwned` 这几个入口本身都断言 `Writing`，它们的事务也在同一作业内提交，所以生产中提交时不会因写断言抛出。锁顺序是 owner 锁 → 存储锁，存储不回调 owner。
4. **`Compared == All` 成立。** 新增的 3 种补齐了对照集合，`Every_kind_is_compared_with_the_activity_store` 断言两者相等，并在 Unit 运行中通过。
5. **检查点可信。**
   - 覆盖面：`run-full.sh` 运行了 `86JP.Server.slnx` 中全部 9 个测试工程，与解决方案中的 `Project Path` 逐一对应。
   - 失败数：用 `compare.py` 复跑 scratchpad 原始输出，Application 25、Protocol 27、Networking 17、Host 3、Persistence 4、Infrastructure 1，其余为 0。基线外只有 Persistence 两项，都是 Theory 参数被截断的显示差异，按前缀与基线第 50、51 行对上。
   - 对照报错：钩子 `Agree` 抛出的文本以 `Activity store disagrees with` 开头，脚本按子串 `Activity store disagrees` 搜索能够命中；全部输出中计数为 0。
   - 构建：0 警告 0 错误。
6. **测试改动在许可类别内。**
   - 修改文件中，`CharacterActivityReadingTests` 只新增一例；另有 11 个只做构造补参或改为共用存储。`ProtocolAlgorithmFixture.Stores` 优先复用传入的存储，`SessionDepartureHarness` 只调整了构造顺序。
   - `PrivateStoreVisitTests` 改为 partial 并新增 `Activities` 属性，属于夹具调整。
   - 唯一的语义性改动是把 `A_close_takes_the_stall_down_when_it_commits` 的 `CommitAsync` 挪进 `TestGameplay.RunAsync`，断言不变。这样做是因为提交应用现在会写存储，而存储写入带执行器写断言；挪进执行器与生产中「事务在作业内提交」一致，判为允许的夹具调整（见发现 1）。
   - `*AdmissionCharacterization*` 文件零改动；准入表征夹具（`TownAdmissionCharacterizationWorld` 等）经 DI 取服务，存储自然共用。
7. **换行符没有整文件改写。** `git diff --numstat` 与 `--ignore-cr-at-eol` 的结果完全相同；两个 CRLF 文件仍为 CRLF，新增文件为 ASCII／LF。

**发现**

1. （不阻塞）RQ-009 列出的许可类别没有字面包含「把既有测试的提交挪到执行器上」。本改动不改断言，只是让测试与生产的执行上下文一致，判为可接受。但它必须作为单独一条，写进 spec-result 的测试改动记录，供 AC-009 逐条核对。
2. （不阻塞，残余风险）按输出文本搜索对照报错，只能发现以测试失败形式暴露出来的不一致。如果某条路径吞掉钩子抛出的 `InvalidOperationException`，并把它变成测试恰好期待的结果，搜索就看不到。本次没有发现这类证据；这是对照方法本身的边界，不是本单元的缺陷。
3. （不阻塞，已在 Remaining 中上交）离开步骤 `CloseOwned` 失败时，`ExpertStoreOfCharacter` 会分叉：owner 仍记着已离开的会话，存储条目却已被 `EndSession` 删除。这与 TASK-03 的同类行为变更一起，交控制器在 Spec 层处置。本次全量没有用例触及这条路径。
4. （不阻塞）仓内还有 `Tool/CrapMeter.Tests`、`Tool/GmIconPack.Tests` 两个测试工程，不在解决方案中，也不引用服务端，与对照无关。Result 中「全部 9 个」指的是解决方案内的工程，口径成立。
