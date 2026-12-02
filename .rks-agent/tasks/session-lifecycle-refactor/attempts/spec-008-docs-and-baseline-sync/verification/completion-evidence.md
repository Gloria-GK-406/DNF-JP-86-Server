---
kind: rks-verification
decision: pass
---

# 文档、基线与会话生命周期收尾完成验证

- 子合同第 2 版。子项基线 `08a7368b32f0243690ee3d75a46d7d9d9fe75207`，复审通过候选 `29eafdf1138abfdaf967272814ab2e7283ebc3b1`。
- macOS、.NET SDK 10.0.302，基线与候选从各自精确提交导出临时目录，使用 `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`。档案 SHA-256 前缀 `d45cf58b`。 [子合同](../TaskContract.md) [独立评审](../reviews/change-review.md)

## 验收条件

| 条件 | 当前证据 |
|---|---|
| SC-1 专项文档 | Git 差异为合同点名的 11 份文档。入场登记以 `SessionEntrySlots`、`SessionEntryStructureTests` 核对。事务、关闭和幽灵路径以 `SessionEntryCoordinator`、`SessionDepartureCoordinator`、`GameplayOutbox.Complete`、`CommandGhostCleanup` 核对。离开通知段以 `SessionDepartureNoticeSegments.Ordered` 核对。活动、队伍通知、同频道和决斗大厅按 `CharacterActivityStore`、`PartyService`、`OnlineCharacterLocationDomainService`、`PvpLobbyDomainService` 核对。副本十条入口、补票次序及出生点分别以 `DungeonDepartureReason` 的调用、`OnlineTicketRefillEntryParticipant`、`SpawnPlacementEntryParticipant` 核对。 |
| SC-2 基线 | C12、C16～C19、主干、协作、信息权威与 D3、D5、D7、D9～D12 已对照。逐项旧表述、新落点、代码证据及归属见[十二处基线修正](../deviation-report.md#十二处基线修正)。 |
| SC-3 偏离复查 | 根差异以 `7a9925f86..29eafdf11` 核对 D-02、D-06、D-07。检查调用闭包、全部活动 owner、重复频道号及端口保留项。未发现新增阻断偏离。 [复查](../deviation-report.md#三项偏离) |
| SC-4 收尾兼容 | 进入、离开与结构守护，以及真实出勤参与者和全选角流程共 147 项通过。栅栏、越权、包装和显式降级四种探针在原入口均无法中止容忍槽，修复后回滚且不运行后继。公会面板栅栏及结果不明两项在首个实现上失败，修复后按原失败边界传播。普通出勤、面板与结算失败语义仍有通过的对照。 `TransientTownPublicationFailureRetriesBeforeSendingPartyState`、`EnteringAnOccupiedTown_PublishesTheNewcomerToTheExistingCharacters`、两条 PvP 局部入场测试验证受众、顺序及重试。原 Networking 与 Protocol 测试文件没有差异。 |
| SC-5 用户汇总 | [封存结果](../spec-result.md)逐条记录前七项的 A21 场景、11 项准入差异、根 SC-9 的有意行为及连带情况，并链接各封存证据。 |

## 构建、结构验证及链接

- `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`，0 警告、0 错误。
- `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'`，2,946 项通过。Application 1,677、Protocol 1,155、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1。Persistence 与 DbMigrate 无该标记用例。
- 单跑 `GameplayWriteEntryTableTests|GameplayStateCensusTests|ItemLifetimeSourceTests`，候选和子项基线均 18 通过、3 失败。三项失败信息逐一相同，分别为 8 个未分类写入口、14 个未登记状态持有者、`CeraShopRuleService.cs:123` 的原始期限比较。
- `python3 -B Tool/ProjectReferences/check.py` 通过，13 个生产项目、32 条直接引用。生产 C# 注释的 Spec、TASK、T、P、Q 编号扫描无命中。`git diff --check` 通过。本次文档、复查和封存材料共核对 151 个本地链接及 Markdown 标题锚点，全部有效。

## PVF 同组回归

- 对子项基线与最终候选分别运行 `dotnet test Server/86JP.Server.slnx -c Release --no-build --logger trx`。运行时间为北京时间 2026-12-03 02:40～02:50 与 03:01～03:07。两轮各有 9 个测试工程，退出码 1。按工程、测试全名和理论参数匹配失败身份，用运行器汇总计算通过和跳过数。

| 运行 | 通过 | 失败 | 跳过 |
|---|---:|---:|---:|
| 子项基线 | 13,662 | 77 | 13 |
| 最终候选 | 13,674 | 78 | 13 |

- 77 个失败身份共有，包括 Application 26、Protocol 27、Networking 16、Host 3、Persistence 4、Infrastructure 1。镜像每日次数的 `quota` 参数在零点至 06:00 的窗口内两边都失败。完整入场 golden 及重登对照两边均通过。
- 最终候选全量的唯一差集是 `PvpDuelWireTests.Ordinary_duel_can_cancel_its_queue_and_then_pair_two_waiting_players`。全量在结算帧窗口期望 48、47（0x0030、0x002F），实收空集合。相同 PVF 的 8 项线级小组中，基线在同方法较后的退房回城帧窗口失败，候选通过该方法。两边分别单独复跑该方法 3 次均通过，生产对局和结算源码在本子项内无差异。两次失败的断言位置不同，保留为同一用例的时序波动。
- 8 项线级小组各 7 通过、1 失败。候选唯一失败是控制器已列明的六人接力。另对未改测试体的 `Ordinary_duel_relay_pairs_six_distinct_players_and_rates_the_whole_match_once` 单独交替复跑，基线 2/3、候选 3/3。基线曾在加载连线阶段仅见 3 个队员帧，候选小组失败发生在较晚的退场通知窗口。小组的入场 golden、重登、整场结算、装备升级及领主之塔用例在两边通过。
- 早期候选曾出现公会代表 TCP 读帧超时与礼物查询多收 `NOTI 0x0015`。前者在两边的单项运行通过。后者在最终全量通过，基线另行跑该方法 6 次通过。礼物查询的异步通知窗口有前序记录。 [前序取证](../../spec-007-ghost-session-discovery/verification/completion-evidence.md)
- 原始 TRX、完整构建和运行日志为本机诊断材料，目录 `/tmp/dnf-spec008.04Haij/`，其中 `trx/` 为基线，`exact/` 为封存候选。A21 真实客户端验收仍由根控制器安排。
