---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# Spec Result: 同频道具名判定

## Delivered

- **唯一回答者**：新增 Abstractions 契约 `ISameChannelDomainService.AreOnSameChannel(first, second)`，由 World 位置 owner `OnlineCharacterLocationDomainService` 实现，并注册为同一单例。
  - 位置记录新增会话频道号：在 `Begin` 时取进入区域的频道号，`Depart`／`Arrive`／`Transfer` 期间不变，`End` 时随记录一起清除。
  - 两个会话都拥有当前位置记录且频道号相等时判为同频道；被顶替的旧会话判为假。
  - 判定同步回答，供聊天这类同步过滤使用。
- **改调**：盘点中 8 处两个会话之间的比较改调判定，原有的自比较已删除。
- **守护**：`SameChannelSourceTests` 禁止 Application 中 `Pvp/` 以外的源文件比较 `ListenerPort`。`Sessions/PvpLobbyDomainService.cs` 是具名许可项，比较次数钉为 1 处。
- **改名**：他人详情失败原因 `CharacterDetailQueryFailure.DifferentListener` 改为 `DifferentChannel`，它只在 Data 与该服务内使用。

### 盘点（完成提交 `cd81c0c92`）

检索 `Server/src` 中 Application 与 Protocol 的 `ListenerPort`／`ChannelId` 的 `==`／`!=` 比较（另外核对了 `is` 模式与区域键整体相等）。

**改调具名判定**

| # | 位置 | 改前 | 改后 |
|---|---|---|---|
| M1 | `Application/Chat/ChatScopeDomainService.cs` `ChannelOf`（频道喊话受众） | 与锚点同监听端口的在世界会话 | 与锚点同频道的在世界会话 |
| M2 | `Application/Marriage/MarriageEligibility.cs` `SameTown` | 同端口 + 双方站立 + 区域相等 | 同频道 + 双方站立 + 区域相等 |
| M3 | `Application/Marriage/MarriageTravelDomainService.cs` `FindPairAsync` | 同端口 + 双方区域频道号相等 | 同频道（伴侣须站立，区域对规则不变） |
| M4 | `Application/Characters/OtherCharacterDetailQueryDomainService.cs` | 目标与请求者不同端口 → `DifferentListener` | 不同频道 → `DifferentChannel` |
| M5 | `Application/Guilds/GuildPartyTeleportDomainService.cs`（成员聚齐） | 成员与队长同端口 + 区域相等 | 同频道 + 区域相等 |
| M6 | `Application/Trade/PlayerTradeDomainService.cs` `CanMeet` | 双方站在城镇 + 区域频道号相等 | 双方站在城镇 + 同频道 |
| M7 | `Protocol/Game/AccountRoster/OtherCharacterDetailSlice.cs`（投递前复核） | 同端口 | 同频道 |
| M8 | `Protocol/Game/TitleBook/GameQueryTitleBookCommand.cs`（入口与只读单元内两处） | 同端口 | 同频道 |

**保留（33 行检索结果中除判定本身以外的全部）**

| 类别 | 位置 | 理由 |
|---|---|---|
| 决斗场按监听端口划分 | `Application/Pvp/` 下 10 行；`Protocol/Game/PvpTotalMatchTeam/PvpTotalMatchCandidateProjection.cs:65` | `Document/PvpDuel.md` 规定大厅受众为同监听端口就绪者 |
| 决斗大厅（不在 Pvp 目录） | `Application/Sessions/PvpLobbyDomainService.cs:40` | 同上；守护的具名许可项。目录归属留给阶段 7（根控制器裁定） |
| 与登记地点比较 | `Marriage/ChurchRooms.cs` 64、75、103、116、129；`Marriage/MarriageDomainService.Venue.cs` 75、220；`Marriage/GuestList.cs:41`；`PrivateStore/PrivateStoreDomainService.cs:271`；`Protocol/.../GamePrivateStoreCommand.cs:173` | 角色当前位置与持久登记的教堂房间、婚礼会场或摊位地点比较，不是两个会话之间的比较。GuestList 用候选人所在频道比对婚礼房间的登记频道（按根控制器规则裁定为保留） |
| 队伍目录范围 | `Parties/PartyService.cs:539` `ValidateTownPair` | 队伍契约刻意不带会话身份（e8daef8a2）。比较的 `PartyDirectoryScope` 只在双方站在共享城镇区域时存在，频道号取自位置 owner 的区域键，与会话频道号相同。频道比较只用来在同区域校验中区分 `NotInSameGameChannel` 与 `NotInSameTownArea`，两种失败原因保持区分 |
| 解析频道与区域一致性 | `World/GuildTravelRuleService.cs:69`；`Marriage/MarriageTravelRuleService.cs:26` | 同一会话的解析结果与所在区域互相校验 |
| 会话与自身连接一致性 | `Protocol/.../MercenaryOperationsSlice.cs` 104、128；`Protocol/.../GameAccountStrikerSkillInfoCommand.cs:32`；`Protocol/.../AccountStrikerSelectSlice.cs:64` | 按连接找到的会话与该连接端口是否一致，不是频道判定 |
| 位置 owner 自身与 GM | `World/OnlineCharacterLocationDomainService.cs` 197（判定本身）、218（`Query` 过滤）；`Administration/GmPlayerRuntimeQuery.cs:33`；`Administration/GmPlayerDirectoryDomainService.cs:39` | owner 内部实现；GM 按目录统计与查找 |

另外，`MarriageDomainService.Venue.cs` 171、221 用区域键整体相等比对会场，属于登记地点比较；`ChannelEntryDomainService` 中小写 `channelId`／`listenerPort` 的比较属于频道配置识别。这两类都保留。

### 测试改动

所有改动都在 `git diff 6cd731eb5 cd81c0c92 -- Server/tests` 中，没有改动任何断言。

| 文件 | 类别 | 改动与理由 |
|---|---|---|
| `Chat/ChatScopeDomainServiceTests.cs` | 补传构造参数 | 聊天范围服务新增判定依赖，传入夹具已有的位置 owner。夹具中端口 10011 对应频道 1，10100 对应频道 3，一一对应 |
| `Sessions/Lifecycle/OccupancyDepartureTests.cs` | 补传构造参数 | 交易服务新增判定依赖，传入 harness 已有的位置 owner |
| `Characters/OtherCharacterDetailQueryDomainServiceTests.cs` | 夹具补建位置记录；类型改名 | 判定改读位置记录后，`Admit` 在会话进入世界时按「频道号 = 端口 − 10000」建立位置记录（10011→11、10010→10，一一对应），等同生产中进入世界必然建立位置记录；断言中的枚举 `DifferentListener` 改为 `DifferentChannel` |
| `Protocol.Tests/.../OtherCharacterDetailFlowTests.cs` | 补传构造参数 | 投递处理器新增判定依赖，在测试与 DI 中补传恒为真的替身 `OneChannel`。文件中所有会话都在同一端口 10011，与原比较等价 |
| `Achievements/TitleProtocolCommandFlowTests.cs` | 夹具补建位置记录 | 目标会话原来只登记为「在世界中」，没有生产进入世界必然建立的位置记录；现在与请求者一样进入频道 1 的区域 |
| `Chat/SendChatCommandTests.cs` `Channel_megaphone_uses_one_item_37_and_reaches_the_speakers_channel_only` | 布置改动（SC-5，旧口径依赖） | 原夹具让决斗端口 10100 的会话站在频道 1 的区域（与发言者同频道号、不同端口），正是「不同端口、同频道号」的情形；而 10100 在该夹具中解析为频道号 0，生产中连不上。现改为站在频道 2 的同坐标区域，断言「不同频道收不到」不变 |
| `Execution/GameplayWriteEntryTableTests.cs` | 守护数据 | 登记新读成员 `AreOnSameChannel` 为 R |
| 新增 `World/SameChannelJudgementTests.cs`、`World/SameChannelSourceTests.cs` | 新测试 | 判定与结构守护 |

### 行为变更

唯一的有意行为变更属于根 SC-9「同频道口径统一」：频道配置中有两个监听端口配了相同频道号时，原来按端口判不同频道的地方改判同频道。频道号互不重复时（启动器部署的正常配置）结果不变。逐个改调点：

| # | 受影响行为（两个端口配了相同频道号时） | 依据 |
|---|---|---|
| M1 | 频道喊话也送达另一端口上的会话 | `SameChannelJudgementTests.Sessions_on_two_listeners_configured_with_one_channel…`；判定直接决定受众 |
| M2 | 婚姻「同城」判定：原来不同端口一律为假；现在若区域键也相等即为真。区域键含频道号，在这种配置下两端口会话本来就会站进同一区域 | 同上 |
| M3 | 伴侣传送：原来不同端口拒绝；现在按频道号判定。原区域频道号比较在这种配置下本来就判同频道，所以只是去掉了端口这一道拒绝 | 同上 |
| M4、M7 | 查看他人详情：原来不同端口拒绝（`DifferentListener`），现在允许 | 同上；`OtherCharacterDetailQueryDomainServiceTests` 跨频道拒绝用例 |
| M5 | 公会队伍传送：成员与队长不同端口但同频道号、同区域时，现在算作聚齐 | 同上 |
| M6 | 交易：原来就按区域频道号比较，结果不变 | 评审核对 |
| M8 | 查询他人称号簿：原来不同端口拒绝，现在允许 | 同上 |

另有一处不改变结果的差异：称号簿查询的请求者若已选中但不在世界中，现在在入口判定处即返回，不再开只读单元后在末尾返回。两种情况都不回包。

## Verification

- `verification/completion-evidence.md`（decision: pass）；基线判定口径见 `verification/baseline.md`。
- 完整结果评审：`reviews/change-review.md`（approved，第 1 轮）。

## Repository Result

- Changed paths：`Server/src/Dfo.Server.Abstractions/World/ISameChannelDomainService.cs`（新增）、`Server/src/Dfo.Server.Application/World/{OnlineCharacterLocationDomainService,TownsRegistration}.cs`、M1～M8 所在 8 个生产文件、`Server/src/Dfo.Server.Data/Characters/OtherCharacterDetailModels.cs`，以及上表测试文件。
- Spec baseline：`1980f975003f74f130143bf75c1450be0d06d68d`
- 检查点提交：`6cd731eb5`（规划）、`cd81c0c92`（实现）。
- Rollback：not applicable
- Parent rollback required：no

## 交给根控制器的事项

- **改述根 SC-9 与 D-07**：执行时核对代码发现，旧式部署下未登记端口解析出的频道号 0 进不了世界。原因有二：游戏连接建立时，`OnlineUserConnectionObserver` 拒绝不在 1～255 的频道号（b73a838c7 起）；`TownAreaKey` 拒绝频道号 ≤ 0（e7f37c79a 起）。所以偏离报告 D-07 所说的「频道号 0 合并、交易与聊天分歧」在当前代码中不会发生。两套口径唯一可能分歧的情形是两个监听端口配了相同频道号，两种部署下都可能出现（频道配置与启动校验都不查频道号唯一）。multi-spec-map 的 SC-9 进度、根 SC-12 注意事项与阶段 7 偏离复查，应按这一事实改述。子合同 revision 3～4 已据此修订并经独立评审。
- **需实机确认**：只有频道配置出现重复频道号时才有可观察差异（见「行为变更」）。正常部署无需实机确认。
- **阶段 7 文档**：
  - 写明「同频道」由 `ISameChannelDomainService` 回答；
  - 写明 `PartyService.ValidateTownPair` 是已记录的保留项；
  - 写明结构守护只覆盖 Application，Protocol 中 M7、M8 两个改调点没有源码守护；
  - `PvpLobbyDomainService` 的目录归属留给阶段 7。
- **剩余风险**：
  - 回城（`Arrive`）与跨区（`Transfer`）沿用记录原有的频道号，不核对目标区域的频道号。这一不变量（会话期间频道不变）由调用方维持，目前没有断言。
  - `DifferentChannel` 改名只影响内部枚举，线上不编码它。
