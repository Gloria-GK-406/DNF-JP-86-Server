---
kind: rks-task-contract
revision: 4
state: ready
parent: ../../TaskContract.md
contributes_to: [SC-7, SC-9]
depends_on: []
---

# TaskContract: 同频道具名判定（子 Spec spec-004）

## Context

### Source Request

根契约（`../../TaskContract.md`，revision 2，独立评审 approved）引用的用户原话（2026-12-02）：「ok，没问题可以进行方案设计了。让astra审核一下……完成后直接起任务契约完成任务吧。记得在任务契约里加最后同步更新架构文档和设计。全部完成后自己走pr合并。后续行为除非发生重大偏差，我都全权授权你执行。事后告诉我需要注意的事项就行。」

Multi Spec 根控制器（`../../multi-spec-map.md`）给本子 Spec 的有界结果：`refactoring-plan.md` 阶段 4（4.1～4.3）。贡献根 SC-7、SC-9。

### Current Situation

偏离报告 D-07：「两个会话是否同频道」有两套口径。

- 一组直接比较两个会话的监听端口 `ListenerPort`；另一组比较城镇区域键 `TownAreaKey.ChannelId`（进入世界时由 `IChannelEntryDomainService.ResolveAsync` 解析出的频道号，记在 `OnlineCharacterLocationDomainService` 的位置记录里）。婚姻传送两者并用。
- 位置记录只在站在城镇区域时带频道号：离城（选择或进行副本）时区域被清空，记录只保留城镇、区域与坐标。现行按端口比较的频道聊天受众、他人详情、称号簿查询都把副本中的会话算作同频道。
- 启动器部署下，启动校验监听端口与频道一一对应（`PublicEndpointSource`），两套口径结果相同。
- 旧式部署（`AllowAdvertisedPortFallback`）下，频道目录未登记的监听端口解析为频道号 0（`ChannelEntryDomainService.ChannelIdUnknown`）。偏离报告据此推断城镇区域键会合并。但执行时核对当前代码（Spec baseline `1980f9750`）发现：这种连接在建立时就被拒绝（`OnlineUserConnectionObserver` 要求频道号在 1～255，b73a838c7 起），`TownAreaKey` 也拒绝频道号 ≤ 0（e7f37c79a 起），所以频道号 0 的会话进不了世界。两套口径实际会分歧的情形只剩一种：频道配置中有两个监听端口配了相同的频道号。频道配置不校验频道号唯一，两种部署下都可能出现。
- 决斗大厅按监听端口划分是 `Document/PvpDuel.md` 的明文规则，不属本问题。

建模时在 Application 与 Protocol 中初步找到的直接比较（以执行时全仓盘点为准）：

- 两个会话之间的端口比较：`ChatScopeDomainService`、`MarriageEligibility.SameTown`、`MarriageTravelDomainService`、`OtherCharacterDetailQueryDomainService`、`GuildPartyTeleportDomainService`，以及 Protocol 的 `OtherCharacterDetailSlice`、`GameQueryTitleBookCommand`。
- 两个会话之间的频道号比较：`PlayerTradeDomainService.CanMeet`、`MarriageTravelDomainService`、`PartyService.ValidateTownPair`（经队伍目录快照）。
- 其余频道号比较多为「角色当前位置与某个登记地点（教堂房间、婚礼会场、摊位）是否相符」「解析出的频道与区域是否一致」、GM 查询与频道配置判断；会话与自身连接的端口一致性校验（佣兵、账号前锋）；`Application/Sessions/PvpLobbyDomainService` 与 `Pvp/` 目录内决斗场按端口的划分。

## Goal

「两个会话是否同频道」只有一个回答者：World 位置 owner（`OnlineCharacterLocationDomainService` 所在位置领域）提供具名判定，口径为解析后的频道号。非决斗场景中两个会话之间的同频道比较都改调这项判定，各处自比较删除；结构守护防止 Application 非 Pvp 目录重新直接比较监听端口。频道号互不重复的部署下行为不变；行为变更只在两个监听端口配了相同频道号时出现，并逐项列出。

## Scope

### In

- 全仓盘点 Application 与 Protocol 中监听端口与频道号的直接比较，逐处归类为「改调具名判定」或「保留」并写明保留理由。
- 在 World 位置 owner 新增具名判定，供 Application 与 Protocol 使用，并配单元测试（方案 4.1）。
- 把盘点中属于「两个会话是否同频道」的比较改调具名判定，删除各处自比较（方案 4.2、4.3）。
- 新增结构守护：Application 非 Pvp 目录不得直接比较 `ListenerPort`（方案 4.3）。决斗大厅按端口划分的代码可迁入 Pvp 目录，或作为带具名理由的许可项。
- 因改名或删除而失效的现行文档语句，可按需最小修正。

### Out

- 决斗场按监听端口的划分（大厅、房间、匹配、每日任务等），保持现状。
- 位置与登记地点的比较（教堂房间、婚礼会场、摊位地点）、解析频道与区域一致性校验、频道配置与 GM 查询，除非盘点证明其实质是两个会话之间的同频道判定。
- 频道解析规则本身（`ChannelEntryDomainService`）、部署配置与启动校验。
- 架构文档与基线的完整同步（阶段 7）；活动状态与准入（阶段 5）；幽灵发现（阶段 6）。
- 推送、PR、Codex 审核闭环与合并；版本号。

## Root Intent Coverage

| Intent ID | Source anchor and material intent | Disposition | Contract location or distinct active owner / authority | Rationale and evidence |
|---|---|---|---|---|
| RI-1 | 根 RI-4（D7）与根 SC-7：非决斗场景的「同频道」只经具名判定回答；启动器部署下行为不变；Application 非 Pvp 目录无直接端口比较 | in_scope | Goal；Scope In 1～4；SC-1～SC-4 | 根控制器把方案阶段 4 指派给本子 Spec |
| RI-2 | 根 SC-9：有意行为变更含「旧式部署同频道口径统一」，须逐项列出 | in_scope | SC-5 | 本子 Spec 贡献根 SC-9 |
| RI-3 | `Document/PvpDuel.md`：决斗大厅按监听端口划分 | in_scope | Scope Out 1；SC-3 许可用例 | 文档规则，方案阶段 4 明确保留 |
| RI-4 | 根 Constraints：结构迁移与行为变更分开；迁移完成后删除旧路径 | in_scope | Constraints；SC-2、SC-5 | 根契约约束 |
| RI-5 | 根 SC-10：架构文档与基线同步 | preserved_upstream | 父契约 SC-10，由根控制器在阶段 7 子 Spec 承接 | 根控制器指示文档在阶段 7 统一更新 |
| RI-6 | 根 SC-11、SC-12：一个 PR 合入；向用户报告注意事项 | preserved_upstream | 父契约 SC-11、SC-12，由根控制器在全部子 Spec 封存后执行与汇总 | 子 Spec 不推送、不提 PR；本子 Spec 在 spec-result 中列出供汇总的事项（SC-5） |
| RI-7 | 根 RI-3、RI-5（活动状态、幽灵发现） | preserved_upstream | 父契约 SC-6、SC-8，由后续子 Spec 承接 | 方案阶段 5、6 |

## Constraints

- **判定口径**：两个会话同频道，当且仅当二者都是当前在世界中的会话，且各自进入世界时解析出的频道号相等；会话离城（选择或进行副本）期间也能回答。判定可同步回答，供同步过滤的调用方使用。频道号 0 的连接在进入世界前即被拒绝，判定不为其定义结果，这一前提须有测试证明。
- **行为保持**：频道配置中频道号互不重复时（启动器部署的正常配置），所有改调点的可观察结果不变。
- **分层**：遵守现有分层与项目引用规则（Application 不依赖 Protocol；`Tool/ProjectReferences/check.py`）。
- **仓库操作**：只在任务分支上提交，不切换分支、推送、建 PR、rebase／amend／reset；不改版本号；不修改根地图。

## Success Conditions

| ID | Observable condition | Required evidence |
|---|---|---|
| SC-1 | 位置 owner 提供具名的同频道判定，经 Abstractions 契约暴露。单元测试至少覆盖：同频道 → 真；不同频道号 → 假；两个会话位于不同监听端口、频道号相同 → 真；一方在副本中（离城）、双方同频道 → 真；任一方不是当前在世界中的会话 → 假。另有测试证明解析为频道号 0 的监听端口上的连接在建立时被拒绝（旧式部署频道号为 0 的情形） | 判定的代码位置与契约；单元测试通过 |
| SC-2 | 盘点清单覆盖 Application 与 Protocol 中全部监听端口与频道号的直接比较。每处要么改调具名判定、自比较已删除，要么写明保留理由（决斗场划分、地点匹配、会话与自身连接一致性校验、频道配置或 GM 查询等）。改调后不再有两个会话之间的端口或频道号直接比较。原有区分「不同频道」与「不同区域」的失败结果（如队伍邀请）改调后保持区分 | spec-result 中的盘点表（文件、行、归类、理由）；完成提交上重新 `grep` 的结果与盘点表一致 |
| SC-3 | 结构守护拒绝 Application 非 Pvp 目录中对 `ListenerPort` 的直接比较；许可决斗场划分（Pvp 目录，或带具名理由的许可项）以及把端口交给频道解析的调用 | 结构测试，含一个被拒绝的违规反例与通过的许可用例；扫描能找到被检文件（防空扫断言）；`Category=Unit` 中通过 |
| SC-4 | 启动器部署下行为不变：迁移区间内，以每个监听端口对应不同频道构造的既有测试，测试体不改即通过 | 测试运行结果；迁移区间内这些测试文件的测试体 `git diff` 为空，确需的 `using`／类型名调整以及被测服务构造时补传判定依赖的调整逐条列出 |
| SC-5 | 有意行为变更只限同频道口径统一（根 SC-9「旧式部署同频道口径统一」一项），在 spec-result 中逐个改调点列出：改前口径、改后口径、受影响情形（两个监听端口配了相同频道号时，原按端口判不同频道的各处改判同频道），以及测试或理由。依赖旧式口径的既有测试只因这些变更调整，每处逐条列出。交给根 SC-12 的需实机确认事项一并列出 | spec-result 的行为变更与注意事项小节；对应测试 |
| SC-6 | 完成提交上：（a）Release 构建 0 警告 0 错误；（b）`Category=Unit`（含结构守护）全部通过；（c）`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests` 的失败身份是 Spec baseline 上记录集合的子集；（d）带 PVF 的测试（`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）不出现 baseline 同组以外的失败；（e）`Tool/ProjectReferences/check.py` 通过 | Spec baseline 与完成提交上的构建、测试与检查输出及失败身份对照 |

## Authorization

| Capability | Evidence | Authorized scope |
|---|---|---|
| task | 根契约授权原文：「ok，没问题可以进行方案设计了。让astra审核一下……完成后直接起任务契约完成任务吧。记得在任务契约里加最后同步更新架构文档和设计。全部完成后自己走pr合并。后续行为除非发生重大偏差，我都全权授权你执行。事后告诉我需要注意的事项就行。」 | 根契约 Scope In 的全部实现、验证、文档更新、推送、创建 PR、Codex 审核闭环、合并与清理；本子合同的创建与执行在该范围内。重大偏差（目标或范围改变、持久化数据风险）需回到用户 |

## Assumptions

- 「启动器部署下行为不变」以频道配置中频道号互不重复为前提，这是正常配置（客户端以频道号区分频道）。重复频道号属于 SC-5 列出的行为变更情形，不算违反 SC-4。
- 需要判定的会话都已进入世界；若盘点发现某个改调点会遇到尚未进入世界的会话且现行结果为真，在 spec-result 中说明处理。
- macOS 上存在与环境或 PVF 版本相关的既有测试失败；以 Spec baseline 上同组失败身份作对照判定无回归。

## External References

- [refactoring-plan.md](../../refactoring-plan.md) — 总原则与阶段 4（4.1～4.3）
- [deviation-report.md](../../deviation-report.md) — D-07 的证据与反证
- [TaskContract.md](../../TaskContract.md) — 父契约（revision 2）
