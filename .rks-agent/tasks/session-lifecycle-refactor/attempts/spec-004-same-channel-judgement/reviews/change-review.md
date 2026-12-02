---
kind: rks-review
verdict: approved
target: cd81c0c92（实现提交）
range: 6cd731eb5..cd81c0c92
round: 1
review: complete-result（代码准则）
reviewer: Claude Opus 5.5（claude-opus-5-5），根控制器新起的独立评审子代理，未参与本 Spec 的合同、规格或实现
---

# 结果评审：同频道具名判定（spec-004，第 1 轮）

## 范围与依据

- 评审对象：`git diff 6cd731eb5 cd81c0c92`，共 21 个文件（Abstractions 新契约 1 个，Application 8 个，Data 1 个，Protocol 2 个，测试 9 个）。
- 依据：`TaskContract.md` revision 4（SC-1～SC-6）、`spec.md`（RQ-001～005、AC-001～006、Inventory）、`routing-decision.md`、根控制器的四项裁定、仓库 `AGENTS.md`。
- 采用的评审准则：reviewing-work 的 Code 准则。SC-6 的构建、全量测试、PVF 对照与 `check.py` 由验证阶段对照 Spec baseline 给出，不在本评审结论内。
- 自行运行的聚焦测试（Release，带 PVF）：
  - Application.Tests 中 SameChannel*、ChatScope、SendChat、OtherCharacterDetailQuery、OccupancyDeparture、TitleProtocolCommandFlow、PlayerTrade、Marriage*、GuildPartyTeleport，以及 `ConnectedGame_WithUnresolvedListener`：363 个测试中 362 个通过。唯一失败的 `MarriageEngagementTests.Current_PVF_trial_hand_in…` 在 `verification/baseline-failures.txt` 第 15 行，属于基线失败。
  - Protocol.Tests `OtherCharacterDetailFlowTests` 8/8 通过。
  - `GameplayWriteEntryTableTests` 的失败与基线相同，都是未分类成员（`EntryService.*`、`PartyService.*`）；输出中没有 `OnlineCharacterLocationDomainService`／`AreOnSameChannel`，新读成员已正确登记。

## 结论

结论为 **approved**，没有阻塞性缺陷。具名判定的归属、口径和各改调点都满足合同与 Spec。在启动器部署（频道号互不重复）下，各改调点的可观察结果不变。结构守护有效。下面的「交接条件」须在 spec-result／验证阶段完成，它们不是本轮的必改点。

## 逐项核对

### SC-1 / RQ-001 / AC-001：具名判定

- `ISameChannelDomainService`（Abstractions/World）由 `OnlineCharacterLocationDomainService` 实现。`TownsRegistration` 把它转发到同一个单例，与 `ITownAreaDomainService` 的注册方式相同。
- 频道号记在 `Location.ChannelId` 中。`Begin` 取进入区域的频道号；`Arrive`／`Transfer` 沿用记录原值；`Depart` 只清区域（用的是 `with { Area = null }`），频道号保留；`End` 随记录一起删除。离城期间仍能回答，符合根控制器裁定 3。
- 判定在 `lock (sync)` 内经 `Owned()` 核对记录归属。被顶替的会话、已结束的会话、从未进入世界的会话都判为假。
- `SameChannelJudgementTests` 覆盖了 AC-001 的六种情形：同频道、不同频道、不同端口同频道号、离城、无记录／已结束、被顶替。测试经公开写入口构造会话。
- 频道号 0 的前提（AC-005）：Spec baseline 上已有 `OnlineUserServiceTests.ConnectedGame_WithUnresolvedListener_RemovesRegisteredIdentityAndSendsNothing`。它构造频道号 0 的解析结果，断言连接时抛出 `InvalidOperationException`、在线登记被撤回、不发送任何消息，正好对应 AC-005「抛错且在线连接登记被撤回」。本提交没有新增这类测试，spec-result 应引用这个既有用例作证据。

### 「当前在世界中」与位置记录的一致性（关键核对）

- 生产中 `SessionEntryCoordinator.PublishAsync` 先同步调用 `sessions.EnterWorld(session)`，紧接着调用 `publication.Publish` → `runtime.Begin`，两步之间没有 await。所以不存在「已在世界中但还没有位置记录」的可观察窗口，决斗端口会话也走同一路径。
- 会话离开时，记录可能比「在世界中」状态晚清除。各改调点都保留了 `IsInWorld`／`TryGetInWorld` 的同步核对：ChatScope 经 `InWorld` 过滤，Trade 用 `IsInWorld`，称号簿在单元内外都复核，详情交付时也复核 `IsInWorld(target)`。所以判定在这个窗口内为真不会改变结果。`TitleProtocolCommandFlowTests.Query_requires_target_listener…` 在 ReleaseExact 后仍然通过，证明了这一点。

### SC-2 / RQ-002 / AC-002：改调与盘点

在完成提交上重新 grep `Server/src` 中 Application 与 Protocol 的 `ListenerPort`／`ChannelId` 比较，结果与 Spec Inventory 一致：

- M1～M8 的端口与频道号自比较都已删除，改为调用判定。M8 的两处都已改调。M2、M5 保留了区域相等判定；M6 保留了「双方站在城镇区域且记录属于本会话」的前提；M3 删除了 `origin.Area.ChannelId != target.Area.ChannelId`，由判定承接。
- 剩余的端口比较有四类：Pvp 目录内的比较、`PvpTotalMatchCandidateProjection`、`Sessions/PvpLobbyDomainService:40`，以及会话与自身连接的一致性校验（Mercenary 两处、AccountStriker 两处）。这些都在保留表中。
- 剩余的频道号比较也都在保留表中：教堂房间、会场、宾客、摊位等登记地点比较，解析频道与区域一致性的校验，GM 查询，owner 自己的 `Query`，`PartyService.ValidateTownPair`，以及区间校验。

**重点核对 a）`PartyService.ValidateTownPair` 保留：理由成立。**

- 它比较的是两份 `PartyDirectoryScope`，即协议层按当前城镇站位生成的区域范围，只在双方都站在城镇时存在。频道号只用来把「不同区域」细分出 `NotInSameGameChannel`。
- 区域的频道号与会话频道号一致：所有进城与跨区路径的目标频道，要么是监听端口解析结果，要么是经 `ChannelOf(actor) == room.ChannelId`／`room.ChannelId != member.Area.ChannelId` 核对过的房间频道。所以只要两个 scope 都存在，这里的结果就与 `AreOnSameChannel` 相同，不构成第二套口径。
- 队伍契约刻意不携带会话身份（e8daef8a2），硬改调要么引入会话依赖，要么在协议层多一次查询，反而偏离队伍的分层。保留且不改，SC-2「失败结果保持区分」自然满足。
- 阶段 7 同步架构文档时，应把它记为「区域范围比较中的频道分级，不是同频道判定」的已知例外（见非阻塞建议 2）。

**GuestList 保留：** 它比较候选人站位与婚礼房间的登记频道，符合根控制器裁定 2「比较登记地点就保留」。

### SC-3 / RQ-003 / AC-004：结构守护 `SameChannelSourceTests`

- 扫描范围是 `Server/src/Dfo.Server.Application` 中 Pvp 目录以外的 `*.cs`，并排除 bin/obj。
- 防空扫有三条断言：扫描到的文件数大于 100；必须包含 `Chat/ChatScopeDomainService.cs` 与 `Sessions/PvpLobbyDomainService.cs`；不得包含 `Pvp/`。
- 反例有四种形态：左侧 `==`、右侧 `!=`、`is` 模式和 `.Equals`，四种都被报告。许可用例（`ResolveAsync(x.ListenerPort, …)`、按端口作键、复制端口、调用判定）都不报告。
- 许可项 `PvpLobbyDomainService` 带具名理由，并钉住比较次数为 1：多一处或少一处都报告，两个方向都有测试。这比单纯的文件白名单更严，能防止许可文件里混入新的端口比较。
- 跨行比较时，第二行开头的 `== x.ListenerPort` 仍能命中。`object.Equals(a.ListenerPort, b.ListenerPort)`、`GroupBy(x => x.ListenerPort)` 这类形态不在扫描范围内；Spec 只要求拦截 `==`／`!=`，这里不作为缺陷。

### SC-4 / SC-5 / RQ-005：行为保持与测试改动

在频道号互不重复的部署下，各改调点逐一核对：

- M1、M4、M7、M8：在端口与频道一一对应时，端口相等等价于判定为真（进入世界时的频道号由端口解析而来）。
- M2、M5、M3：原来的「端口相等（且区域频道相等）」与新的「判定为真（且区域相等）」等价，依据是上面的区域频道一致性。
- M6：原来比较双方区域的频道号，现在比较会话频道号，依据同上，两者等价。

结论：启动器部署下结果不变。唯一的有意行为变更是：两个监听端口配了相同频道号时，M1～M5、M7、M8 改判为同频道。M6 与 M3 的区域频道比较原本就把这两个会话视为同频道。

测试改动逐条核对如下，都没有削弱断言：

| 文件 | 改动 | 判断 |
|---|---|---|
| `ChatScopeDomainServiceTests`、`OccupancyDepartureTests` | 只补传构造参数（位置 owner 实例） | 属于 SC-4 明列的「补传判定依赖」 |
| `OtherCharacterDetailQueryDomainServiceTests` | 夹具 `Admit` 补建位置记录，频道号按「端口 − 10000」一一对应；`DifferentListener` 改名为 `DifferentChannel` | 改动在夹具里，测试体只有枚举改名，属于 SC-4 允许的类型名调整。原用例仍以 10011 对 10010 断言拒绝，夹具保持「每个端口各自一个频道」的构造，没有削弱 |
| `OtherCharacterDetailFlowTests` | 补传恒为真的判定替身 | 文件内所有会话都在同一端口 10011，原端口比较也恒为真，等价。替身是恒真的，所以 M7 交付复核中判定为假的分支不由这个文件覆盖；被顶替目标的拒绝仍由 `IsInWorld` 覆盖。这里不作为缺陷 |
| `TitleProtocolCommandFlowTests` | 夹具让目标会话进入世界时也建立位置记录 | 原夹具中的目标「在世界中却没有位置记录」，这在生产中不会出现（见上文 EnterWorld→Begin）。改动在夹具 lambda 里，断言不变，属于合同 Assumptions「改调点遇到未进入世界会话」需要说明的情形 |
| `SendChatCommandTests`（频道喇叭用例） | c 从「决斗端口 10100、站在频道 1 的区域」改为「决斗端口、频道 2 的区域」 | 原夹具正是「不同端口、同一频道号」的情形：按新口径 c 会收到喇叭，所以这是 RQ-005 的有意行为变更，原断言依赖旧口径。改后仍断言「异频道收不到」，没有削弱。按根控制器裁定 4，须在 spec-result 中作为旧口径测试差异逐条列出 |
| `GameplayWriteEntryTableTests` | 把 `AreOnSameChannel` 登记为读成员 | 必要的登记；本地输出确认它不在未分类清单中 |

### 架构漂移

- 职责归属正确：「同频道」由 World 位置 owner 唯一回答，契约放在 Abstractions/World。Application 与 Protocol 只依赖契约，不依赖实现，与 `ITownAreaDomainService` 的组合方式一致。
- 命名 `ISameChannelDomainService` 满足处理器依赖须以 DomainService 结尾的守护（重点核对 b），可以接受。
- 没有新建领域或重复事实：频道号作为位置记录的字段，随记录一起生灭，符合根控制器裁定 3。
- 分层：Protocol → Abstractions 的依赖方向不变，Application 没有新增对 Protocol 的引用。

## 交接条件（spec-result／验证阶段必须完成，不阻塞本轮）

1. spec-result 中要有完成提交上的最终盘点表，以及重新 grep 的输出（SC-2、AC-002），与本评审核对的结果一致。
2. spec-result 要逐个改调点列出改前口径、改后口径和受影响情形（SC-5、AC-006）。M3、M6 要说明原本已按区域频道号比较，在重复频道号的部署下结论与新口径相同。
3. 测试差异要逐条列出（SC-4、SC-5）：
   - `SendChatCommandTests` 频道喇叭用例，归为有意行为变更；
   - `TitleProtocolCommandFlowTests`、`OtherCharacterDetailQueryDomainServiceTests` 的夹具补建位置记录，属于「在世界中即有位置记录」的生产前提；
   - `DifferentListener` → `DifferentChannel` 的改名；
   - 两处补传构造参数，以及 `OtherCharacterDetailFlowTests` 的恒真替身。
4. AC-005 引用既有用例 `OnlineUserServiceTests.ConnectedGame_WithUnresolvedListener_RemovesRegisteredIdentityAndSendsNothing` 作证据，并确认它属于 `Category=Unit` 运行。
5. 基线失败 `GameplayWriteAssertionTests.OnlineCharacterLocationDomainService_refuses_a_write_off_the_executor_and_reads_anywhere` 与本 Spec 修改的类有关，按 baseline.md 的要求说明失败原因是否不变。
6. 交给根 SC-12 的实机注意事项：两个监听端口配了相同频道号时，频道喇叭、他人详情、称号簿、婚姻与公会传送会把这两个端口视为同一频道。

## 非阻塞建议

1. `StandAs` 在 `Arrive`／`Transfer` 时沿用记录原有的频道号，不核对目标区域的频道号。目前所有跨区路径都能保证两者一致，但这个不变量只靠调用方维持。可以在 owner 内对 `member.Area.ChannelId != current.ChannelId` 加断言或注释，防止以后新增的跨频道路径让判定与区域悄悄分歧。
2. 阶段 7 同步架构文档时，把 `PartyService.ValidateTownPair`（区域范围比较中的频道分级）记为同频道判定之外的已知例外。同时记下结构守护只覆盖 Application 的端口比较，Protocol 的改调点（M7、M8）没有守护。
