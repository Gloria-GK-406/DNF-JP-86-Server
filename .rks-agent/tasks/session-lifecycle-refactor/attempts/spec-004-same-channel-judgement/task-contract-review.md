---
kind: rks-task-contract-review
contract_path: /Users/puxianguo/project/DNF-JP-86-Server/.claude/worktrees/session-lifecycle/.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-004-same-channel-judgement/TaskContract.md
contract_revision: 4
reviewer: Claude Opus 5.5（claude-opus-5-5），由根控制器新起的独立子代理；未参与本子合同或父契约的建模、意图对齐与路由选择
selection_basis: 用户、项目（AGENTS.md）与宿主策略都没有要求最强评审者。本子 Spec 体量小，但带有旧式部署下的有意行为变更，且在自主合并授权下合并前没有人工审核，因此选用一名新起的、具备规划能力的独立评审者
verdict: approved
---

# TaskContract 评审：同频道具名判定（子 Spec spec-004，revision 4）

本结论只适用于 revision 4，结论为 approved，取代对 revision 3 的 changes_required 结论；此前各修订的结论不转移。本修订之后再有实质修订，须重新评审。

## revision 4 复审结论

由同一名独立评审者复审。revision 4 只改了 Goal 末句、Constraints「行为保持」与 SC-4 的证据栏；判定口径、Scope、Root Intent Coverage、SC-1～SC-3、SC-5、SC-6、Authorization 与 Assumptions 未变，revision 3 的事实核对与下文各项核对对 revision 4 依然成立。

- **M2，已解决。** Goal 与 Constraints「行为保持」都改为以「频道号互不重复」为条件，与 Context、Assumptions、SC-5 一致：唯一的行为变更情形是两个监听端口配了相同频道号，两种部署下都可能出现。
- **SC-4 的放宽可以接受。** 新增具名判定后，部分被测服务需要多一个构造依赖，测试直接构造它们，只能补传。这与 `using`／类型名调整同属机械性改动，仍须逐条列出，不削弱「行为不变」的检查。执行时须守住边界：只补传构造参数，不改断言，也不改决定频道的布置（端口与频道的对应、会话位置）；超出这一边界的改动按 SC-5 处理并列出。
- 根控制器的改述提醒（SC-9 措辞、根 SC-12 注意事项、阶段 7 偏离复查中 D-07「频道号 0 合并」不会发生）由本子 Spec 写入 spec-result 交根控制器汇总，处置合理。

以下为 revision 3 的评审记录，保留作对照。

## revision 3 复审

### 事实核对

修订依据的代码事实已逐项核对，均成立（任务分支当前提交）：

- `Dfo.Server.Protocol/Game/OnlineUserConnectionObserver.cs:38-44`：游戏连接建立时，监听端口解析出的频道号不在 1～255 即抛错；b73a838c7 是当前 HEAD 的祖先。
- `Dfo.Server.Abstractions/World/ITownAreaDomainService.cs:10-13`：`TownAreaKey` 拒绝 `channelId <= 0`；e7f37c79a 是当前 HEAD 的祖先。
- `ChannelEntryDomainService.ChannelIdUnknown = 0` 仍是未登记端口的解析结果，但这种连接进不了世界，偏离报告 D-07 所说的「频道号 0 合并」在当前代码中不会发生。
- `InfrastructureModule.ParseChannel` 不校验频道号唯一；启动器部署的启动校验 `PublicEndpointConfiguration.FromConfiguration` 只校验端口数量一一对应、端口与公开端点不重复，也不校验频道号唯一。所以「两个监听端口配了相同频道号」在两种部署下都可能出现，是两套口径唯一可能分歧的情形。

### 已核对、成立的部分

- 判定口径：去掉了对频道号 0 的结果定义，改为以测试证明「频道号 0 的连接在进入世界前即被拒绝」。这仍覆盖根 SC-7 证据中「旧式部署频道号为 0 的情形」，而且如实反映代码，不需要新增行为。
- SC-1：用「不同监听端口、频道号相同 → 真」替换频道号 0 用例，测试的正是唯一的分歧情形；离城用例与「不在世界中 → 假」保留。
- SC-5：受影响情形改为「两个监听端口配了相同频道号」，并要求逐个改调点列出，可检查。
- Assumptions：「启动器部署下行为不变」以频道号互不重复为前提，重复频道号归入 SC-5。这一前提有依据（客户端以频道号区分频道），处置合理，不算借假设缩小 SC-4。
- 新增的频道号 0 拒绝测试与小阶段相称；若已有测试覆盖，引用即可。

### 必改项

#### M2 Goal 与修订后的事实矛盾

Goal 仍写着「启动器部署下行为不变；行为变更只出现在旧式部署下」。按 revision 3 自己的 Context 与 Assumptions，唯一的行为变更情形是「两个监听端口配了相同频道号」，两种部署下都可能出现；旧式部署下频道号 0 的情形已不存在。Goal 是验收的总述，与 SC-5、Assumptions 冲突，执行者可能据 Goal 认为启动器部署下的重复频道号配置也须保持旧行为。

最小修正：Goal 末句改为与 SC-5、Assumptions 一致的表述。例如：「频道号互不重复的部署下行为不变；行为变更只在两个监听端口配了相同频道号时出现，并逐项列出」。

### 提醒（不阻塞）

- 根契约 SC-9 把这项变更写作「旧式部署同频道口径统一」，SC-7 写作「启动器部署下行为不变」。本子合同据代码事实把变更改述为「重复频道号配置下口径统一」，实际影响面比根契约设想的更窄，仍在根意图之内，不构成重大偏差。但根控制器在 multi-spec-map 的 SC-9 进度和最终注意事项（根 SC-12）中应按新事实表述，并说明 D-07 的「频道号 0 合并」在当前代码中不会发生；阶段 7 的偏离复查也应据此修正 D-07 的结论。
- Assumptions 第 2 条（尚未进入世界、但现行结果为真的情形只要求说明处理）沿用 revision 2 的提醒：启动器部署下若出现这种情形，仍须按 SC-4 保持行为不变。

以下为 revision 1 的评审记录，保留作对照。

## 权威来源

- 父契约 `../../TaskContract.md` revision 2（已 approved）：RI-4（D7）、SC-7、SC-9、SC-10～SC-12、Constraints。
- 根控制器的有界结果：`../../multi-spec-map.md`，以及 `../../refactoring-plan.md` 阶段 4（4.1～4.3）与总原则。
- `../../deviation-report.md` D-07 的证据与反证。
- 只读核对的代码（任务分支 57b033e63）：`Server/src` 中 Application 与 Protocol 的 `ListenerPort`、`ChannelId` 比较；`Application/World/OnlineCharacterLocationDomainService.cs`；`Application/Characters/OnlineCharacterRuntimeDomainService.cs`；`Application/Chat/ChatScopeDomainService.cs`；`Application/Characters/OtherCharacterDetailQueryDomainService.cs`；`Application/Parties/PartyService.cs`。
- 同类格式参照：`attempts/spec-003-session-entry-lifecycle/TaskContract.md`。

## 意图处置核对

| 意图 | 合同处置 | 核对结论 |
|---|---|---|
| 根 RI-4／SC-7：非决斗场景的同频道只经具名判定回答；启动器部署下行为不变；Application 非 Pvp 目录无直接端口比较 | RI-1 in_scope | 处置正确。但判定口径本身会改变启动器部署下的行为，见 M1 |
| 根 SC-9：旧式部署同频道口径统一须逐项列出 | RI-2 in_scope（SC-5） | 成立 |
| `PvpDuel.md`：决斗大厅按端口划分 | RI-3 in_scope（Scope Out 1、SC-3 许可用例） | 成立 |
| 根 Constraints：迁移与行为变更分开、删除旧路径 | RI-4 in_scope | 成立 |
| 根 SC-10 文档同步 | RI-5 preserved_upstream → 父契约 SC-10，阶段 7 子 Spec | 有效：父契约仍在执行，阶段 7 明确承接；Scope In 只保留最小修正 |
| 根 SC-11、SC-12：PR 与注意事项 | RI-6 preserved_upstream → 根控制器 | 有效；本子 Spec 通过 SC-5 提供待汇总事项 |
| 根 RI-3、RI-5：活动状态、幽灵发现 | RI-7 preserved_upstream → 后续子 Spec | 有效 |

没有遗漏或重复的实质意图。有界结果中的 4.1、4.2、4.3 分别由 SC-1、SC-2／SC-4／SC-5、SC-2／SC-3 承接；盘点清单、结构守护的反例与许可用例、测试体不改等可检查要求都已写入。

## Scope Out 越界核对

- 决斗场按端口划分：与 `PvpDuel.md` 和方案阶段 4 一致。`Application/Sessions/PvpLobbyDomainService.cs:40` 不在 Pvp 目录，合同给出「迁入或具名许可」两种处理，足够。
- 位置与登记地点比较、解析频道与区域一致性校验、GM 查询、频道解析规则本身：都不属于「两个会话是否同频道」，并保留了「除非盘点证明其实质是两个会话之间的判定」的出口。没有借排除缩小范围。
- 阶段 5～7、PR 与合并：由父契约与根控制器承接，见上表。

## 必改项

### M1 判定口径依赖的频道号，在会话离城期间不存在；按合同口径实现会改变启动器部署下的行为

合同给判定下的定义是：二者都有当前位置记录，且「记录中解析出的频道号相等」。SC-1 还要求「任一会话没有当前位置记录 → 假」。Assumptions 写的是「离城期间保留离开时的位置」。

代码中的实际情况：

- 位置记录的频道号只存在于 `TownAreaKey` 中。会话离城时，`OnlineCharacterLocationDomainService.Depart`（`:78-90`）把记录的 `Area` 置为 `null`。`Depart` 由 `OnlineCharacterRuntimeDomainService.LeaveTown`（`:97-104`）调用，进入副本时会走这条路径。
- 离城期间，记录只保留 `CharacterPositionState`（城镇、区域、坐标、朝向），其中没有频道号。也就是说，进副本的会话在位置 owner 处拿不到频道号。
- 现有的几处端口直比对所有在世界中的会话生效，副本中的会话也包括在内：
  - 频道聊天的受众范围：`ChatScopeDomainService.cs:69-72`；
  - 查看他人详情：`OtherCharacterDetailQueryDomainService.cs:28`；
  - 称号簿查询：`GameQueryTitleBookCommand.cs:27,31`。

按合同口径实现后，一方在副本中时判定只能返回「假」或无法回答。结果是启动器部署下，同频道的副本中玩家收不到频道聊天，也查不到详情。这直接违反根 SC-7 与本合同 SC-4 的「启动器部署下行为不变」。SC-4 只能在测试中事后暴露问题，矛盾的语义是合同自己规定的。

最小修正如下，不规定实现机制：

1. Constraints 中的判定口径改为：两个会话都是当前在世界中的会话，且各自进入世界时解析出的频道号相等。频道号在整个在世界期间（含离城、副本中）都必须可得。可以由位置 owner 在 `Begin` 时记下、离城时保留，具体由 Spec 决定。频道号 0 的规则保持不变。
2. 修正 Assumptions 中「离城期间保留离开时的位置」：明确离城期间仍须能回答频道号，不能依赖 `TownAreaKey`。
3. SC-1 的单元测试增加一例：一方离城（例如在副本中）且两方同频道 → 真。同时把「任一会话没有当前位置记录 → 假」改为「任一会话不是当前在世界中的会话 → 假」，或其他等价表述。

## 提醒（不阻塞）

- 判定需要能同步回答。`ChatScopeDomainService.ChannelOf` 是同步过滤，而 `IChannelEntryDomainService.ResolveAsync` 是异步的。这是实现约束，在 Spec 中处理即可，合同无需写入。
- `TownAreaKey` 整体相等（同区域判定）隐含了频道号比较，但它回答的是「是否同区域」，不是「是否同频道」。盘点表注明不纳入即可，可以避免执行时的范围歧义。
- `PartyService.ValidateTownPair` 区分 `NotInSameGameChannel` 与 `NotInSameTownArea` 两种失败码。改调具名判定时须保持这两种失败码的区分，这已由 SC-4 覆盖。
- Protocol 中的 `PvpTotalMatchCandidateProjection.cs:65` 属于决斗场划分。它不在结构守护的扫描范围内，但仍应列入 SC-2 盘点表，作为保留项。

## 五维评估

| 维度 | 证据 | 依据 | 后果 |
|---|---|---|---|
| quality | observed | 代码核对确认 revision 3 起的事实依据（连接层拒绝频道号 0、`TownAreaKey` 拒绝 ≤0、频道号唯一性无校验）；revision 4 的 Goal、Constraints 与 SC-1、SC-5、Assumptions 一致 | 验收与代码事实一致且可检查 |
| efficiency | proxy | 合同篇幅与阶段体量相称；盘点、守护、测试三类证据都直接对应方案 4.1～4.3，没有额外流程 | 各轮修订都很小，合同已就绪 |
| cost | proxy | SC-6 沿用前序子 Spec 的构建与测试门槛；新增成本主要是一组判定单元测试和一项结构测试 | 成本与小阶段相称，没有过度约束 |
| cognitive burden | proxy | 现状小节列出了初步盘点与保留类别，执行者容易据此归类；M1 的口径矛盾是主要的理解陷阱 | 口径已修正，执行者不必在「合同口径」和「行为不变」之间自行取舍 |
| actual human participation | missing | 用户已全权授权执行，只在重大偏差时回到用户；本评审是技术评审，不是人工审核 | 合并前没有人工把关，旧式部署的行为变更须完整列入 SC-5，供根 SC-12 汇报给用户 |
