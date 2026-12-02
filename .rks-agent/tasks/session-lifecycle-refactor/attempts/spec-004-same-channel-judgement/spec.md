---
kind: rks-spec
contract:
  path: ./TaskContract.md
  revision: 4
state: ready
---

# Specification: 同频道具名判定

## Why and Outcome

「两个会话是否同频道」现在由各领域自己比较：有的比两个会话的监听端口，有的比城镇区域键里的频道号。要改「同频道」的口径，没有一个具名判定可搜，需要逐处改两组字段。

完成后：

- World 位置 owner（`OnlineCharacterLocationDomainService`）是唯一回答者。它在会话进入世界时记下解析出的频道号，离城期间保留，会话结束时随位置记录一起清除。
- 它经一个 Abstractions 契约提供同步的具名判定。
- 两个会话之间的同频道比较都改调这项判定。
- 结构守护阻止 Application 非 Pvp 目录重新比较监听端口。

## Definitions

- **当前在世界中的会话**：在位置 owner 处拥有当前位置记录的会话。位置记录由 `OnlineCharacterRuntimeDomainService` 在进入世界时建立（`Begin`），会话结束时清除（`End`）；记录属于建立它的那个会话身份。
- **会话频道号**：建立位置记录时所在城镇区域键的频道号，也就是进入世界时由 `IChannelEntryDomainService` 解析出的频道号。离城（`Depart`）后、再回城（`Arrive`）或区域切换（`Transfer`）时，这个值都不变。
- **同频道**：两个会话都是当前在世界中的会话，且会话频道号相等。

## Scope

包含：具名判定与契约、离城期间频道号的保存、盘点表所列「改调」项的迁移、结构守护、频道号 0 前提的测试，以及因改名或删除而失效的现行文档语句的最小修正。

不包含：决斗场按端口的划分；与登记地点（教堂房间、婚礼会场、摊位）的比较；解析频道与区域一致性校验；频道解析规则；GM 查询；`PvpLobbyDomainService` 的目录归属（留给阶段 7）；阶段 7 的完整文档同步。

## Inventory

基于 Spec baseline `1980f9750`，在 `Server/src` 中检索 `ListenerPort` 与 `ChannelId` 的 `==`／`!=` 比较，归类如下。spec-result 记录完成提交上的最终表。

### 改调具名判定（两个会话之间）

| # | 位置 | 现比较 |
|---|---|---|
| M1 | `Application/Chat/ChatScopeDomainService.cs` `ChannelOf` | 端口 |
| M2 | `Application/Marriage/MarriageEligibility.cs` `SameTown` | 端口 + 区域相等 |
| M3 | `Application/Marriage/MarriageTravelDomainService.cs`（伴侣传送校验） | 端口 + 区域频道号 |
| M4 | `Application/Characters/OtherCharacterDetailQueryDomainService.cs` | 端口 |
| M5 | `Application/Guilds/GuildPartyTeleportDomainService.cs`（成员聚齐校验） | 端口 + 区域相等 |
| M6 | `Application/Trade/PlayerTradeDomainService.cs` `CanMeet` | 区域频道号 |
| M7 | `Protocol/Game/AccountRoster/OtherCharacterDetailSlice.cs`（交付时复核目标） | 端口 |
| M8 | `Protocol/Game/TitleBook/GameQueryTitleBookCommand.cs`（两处） | 端口 |

### 保留

| 类别 | 位置 | 理由 |
|---|---|---|
| 决斗场按监听端口划分 | `Application/Pvp/*`、`Protocol/Game/PvpTotalMatchTeam/PvpTotalMatchCandidateProjection.cs` | `Document/PvpDuel.md` 规定大厅受众为同监听端口 |
| 决斗大厅（不在 Pvp 目录） | `Application/Sessions/PvpLobbyDomainService.cs` | 同上；守护的具名许可项，目录归属留给阶段 7 |
| 与登记地点比较 | `Marriage/ChurchRooms.cs`（5 处）、`Marriage/MarriageDomainService.Venue.cs`（4 处）、`Marriage/GuestList.cs` `Candidates`、`PrivateStore/PrivateStoreDomainService.cs` `In`、`Protocol/.../GamePrivateStoreCommand.cs` `EnterAsync` | 比较的是角色当前位置与持久登记的房间、会场或摊位地点，不是两个会话。GuestList 用候选人位置比对婚礼房间的登记频道 |
| 队伍目录范围（不含会话身份） | `Application/Parties/PartyService.cs` `ValidateTownPair` | 队伍契约刻意不携带会话身份（e8daef8a2）。比较的是协议层按当前会话的城镇站位生成的 `PartyDirectoryScope`，它只在双方站在共享城镇区域时存在，频道号就是位置 owner 区域键的频道号。频道比较只用来在「同区域」校验中区分失败原因（`NotInSameGameChannel`／`NotInSameTownArea`），不是独立的同频道判定，与具名判定口径一致 |
| 解析频道与区域一致性 | `World/GuildTravelRuleService.cs`、`Marriage/MarriageTravelRuleService.cs` | 同一会话的解析结果与所在区域互相校验 |
| 会话与自身连接一致性 | `Protocol/.../MercenaryOperationsSlice.cs`（2 处）、`Protocol/.../GameAccountStrikerSkillInfoCommand.cs`、`Protocol/.../AccountStrikerSelectSlice.cs` | 按连接找到的会话与该连接的端口是否一致，不是频道判定 |
| 位置 owner 自身、频道配置、GM | `World/OnlineCharacterLocationDomainService.cs` `Query`、`Channel/ChannelEntryDomainService.cs`、`Administration/*`、`Protocol/.../GameGuildInfoCommand.cs` | owner 的过滤、配置识别或目录查询 |

## Requirements

| ID | Requirement |
|---|---|
| RQ-001 | 位置 owner 记录会话频道号，并经 Abstractions 契约提供同步判定 `两个会话是否同频道`，语义按 Definitions。契约由位置 owner 实现，在组合中注册为同一单例 |
| RQ-002 | M1～M8 改调具名判定，原有的端口与频道号自比较删除。原本还比较区域相等的地方（M2、M5）保留区域判定；M6 保留「双方都站在城镇区域」的前提 |
| RQ-003 | 结构守护扫描 `Server/src/Dfo.Server.Application` 中 Pvp 目录以外的源文件，拒绝对 `ListenerPort` 的 `==`／`!=` 比较。`Sessions/PvpLobbyDomainService.cs` 是带具名理由的许可项；把端口交给频道解析（`ResolveAsync(x.ListenerPort, …)`）等非比较用法不受影响 |
| RQ-004 | 频道号 0 的前提有测试：监听端口解析出频道号 0 时，游戏连接在建立时被拒绝 |
| RQ-005 | 频道配置中频道号互不重复时（启动器部署的正常配置），所有改调点的可观察结果不变。唯一有意的行为变更是：两个监听端口配了相同频道号时，原按端口判定的 M1～M5、M7、M8 改判同频道 |

## Acceptance Criteria

| ID | Covers | Criterion |
|---|---|---|
| AC-001 | RQ-001 | 单元测试经位置 owner 的公开写入口（`Begin`、`Depart`、`End`）构造会话，判定结果满足：同频道 → 真；不同频道号 → 假；不同监听端口、频道号相同 → 真；一方 `Depart` 离城、双方同频道 → 真；任一方没有位置记录或已 `End`，或传入的会话身份不是记录所属身份（被顶替）→ 假 |
| AC-002 | RQ-002 | 完成提交上，M1～M8 的位置不再出现两个会话之间的 `ListenerPort` 或 `ChannelId` 比较，改为调用判定；重新检索的结果与 spec-result 盘点表一致 |
| AC-003 | RQ-002、RQ-005 | 每个改调点涉及的既有测试照常通过。凡是因测试夹具「不同端口、同一频道号」而改变结果的，逐条列入 spec-result，按 RQ-005 归为有意行为变更。以不同端口对应不同频道号构造的测试，测试体不改 |
| AC-004 | RQ-003 | 结构测试：（a）对当前代码通过；（b）对一段含 `a.ListenerPort == b.ListenerPort` 的违规样例源文本报告违规；（c）对许可项与 `ResolveAsync(session.ListenerPort, ct)` 不报告；（d）扫描到的文件数大于 0，且包含已知的改调文件 |
| AC-005 | RQ-004 | 测试：监听端口解析为频道号 0 时，连接建立被拒绝（抛错且在线连接登记被撤回） |
| AC-006 | RQ-005 | spec-result 逐项列出 M1～M8 的改前口径、改后口径与受影响情形 |

## Success Evidence

- EV-001（AC-001、AC-004、AC-005）：`Category=Unit` 测试运行结果。
- EV-002（AC-002、AC-006）：spec-result 盘点表与完成提交上的检索输出。
- EV-003（AC-003）：迁移提交区间内测试文件的 `git diff`，以及完成提交上的测试结果。
- 合同 SC-6 的构建、守护、PVF 对照与 `check.py` 由验证阶段对照 Spec baseline 给出。
