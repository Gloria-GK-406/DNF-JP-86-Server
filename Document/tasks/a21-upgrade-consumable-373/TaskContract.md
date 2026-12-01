# #373 A21 装备升级消耗品复核

## 范围与验收

以 `origin/main d51f0f5b3` 为基线，先确认幸运强化／增幅、固定／随机锻造券的原生入口，再评估便携器。只有请求、回执和关键结算规则闭合的变体才进入实现。自动验证覆盖成功提交、拒绝不扣、同序列重发和新连接选角。实机由用户另行安排。本轮在独立工作树本地提交，范围涵盖装备升级及其证据，装扮、扩容、开盒和升级券窗口继续由 #373 跟踪。

[Issue #373](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/373) 截至 2026-11-30 为 Open，正文仍包含 11 月 17 日盘点，评论为空，时间线最新变更为加标签。合并追踪的 [#347](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/347) 记录券不可用反馈，缺当时原始帧，[#319](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/319) 记录升级券消耗成功但确认窗仍在。

## 现行 PVF

分别读取 ClientStore 的 `dev/content:0.3.3-dev.1`（`A97132DDA097…`）和 `release/content:0.3.2`（`E1F3A25C9350…`）。两份 `etc/chn_lucky_enchant_deed.etc` 解码输出一致。该表有三个 `[lucky enchant deed]` 区段，每段先声明 `[enchant type]` 名称，随后是若干 `(当前等级, 权重A, 权重B, 权重C)`。37 行的每行三项权重之和均为 100。

| 参数 / 区段 | 等级行 | 代表行 |
|---|---|---|
| 0 / `strengthening` | 0–14 | `0 0 0 100`、`4 10 0 90`、`14 85 0 15` |
| 1 / `amplify` | 0–14 | `0 0 0 100`、`4 20 0 80`、`14 82 0 18` |
| 2 / `separate` | 0–6 | `0 0 0 100`、`1 0 40 60`、`6 0 83 17` |

**ContentStatic / High。** 与券说明的升降级、锻造失败保级对照，三列很可能依次为降级、保级、升一级。表未标注列名，A21 原生表加载和实际权重消费点尚未定位，特别是幸运锻造从 +7 如何处理。上游 `5ea893b` 的 `ItemUpgradeConsumableResolver` 和 `SeparateUpgradeTicketDefinition` 使用固定 50%，与该表多行数值不同，仅作入口和结算对照。既有 70 ELF 记录只支撑普通路径。详见 [0x0050](../../../protocol/game/client-to-server/0x0050.md#幸运券原生入口与现行内容373) 与 [0x01B7](../../../protocol/game/client-to-server/0x01B7.md#幸运锻造与尾标志差分373)。

dev 存有三张 `cash/chn_20141127_LuckyTicket` 券、79 项 `[equipment separate reinforcement ticket]` 和四项 `[random upgrade separate]`。便携强化／增幅／锻造动作各 67／34／45 项，新强化／增幅各 2／1 项，无限器与配方各 4 项。数量来自 `stackable/stackable.lst`。以 `10007838/10007839` 为例，物品来自 `chn_20150507_New_Strengthen`，声明 `0 14 30000`，说明成功率为普通强化器的 130%。旧活动随机锻造券 `490000699` 带 2016 年开放日期及指定幻影武器名单。档案收录可以确认内容结构，当前 JP86 的发放渠道和可用性需逐物品核对。

复查时在服务端仓根以所测档案设置 `PVF_ARCHIVE_PATH`，用 `dotnet run --project Tool/PvfProbe -- dump etc/chn_lucky_enchant_deed.etc` 读表，`lst stackable/stackable.lst <ID>` 读道具，`where stackable/stackable.lst '[action type]' '<动作>' 200` 查动作。

## A21 静态样本

静态 VA 来自 `ClientEvidence/binaries/DNF.unpacked-b1-debug-d7618a10.exe`，SHA-256 `D7618A102251F1DB724F2514C74A4CC855DF26E6A4BC308F8EE9F2397DB0A99A`，映像基址 `0x00400000`。用 `llvm-objdump -d --start-address=<VA> --stop-address=<VA>` 复查协议页所列区间。现有 ClientEvidence 登记与相关协议页未找到本轮代表券的已归档实帧。

## 裁定

| 项目 | 主线已有能力与剩余证据 |
|---|---|
| 固定强化、增幅与祝福随机强化 | `33e26f34f` 固定券、`a0ea67507` 穿戴目标、`e9101f66a` 随机强化已在主线。A21 已确认 `7275` 的背包和穿戴 +3→+12、`10008100` 的 +3→+11，三例均消耗一张，回执偏移 10 为 0。#347 原始故障及偏移 10 的完整校验条件仍待复现。[固定券回执](../../../protocol/game/server-to-client/CMD-0x0050.md#固定券回执校验373) |
| 活动券的 `[need material]` | `d3b266c03` 已改由商店读取。右键结算使用该动作自己的材料规则，`10007406`、`10008378`、`490000699` 上的同名标签均不单独证明使用扣料。 |
| 超级强化／增幅保护券 | `e1d4c216d` 与 `d84f0f7a5` 已接两种 action。真实 PVF 测试覆盖 `10007840` 保留 +10、`10007841` 保留 +7、禁止跨强化类型使用，领域测试覆盖保护优先级、扣除和回滚。 |
| 幸运强化／增幅与幸运锻造 | A21 实帧确认 `10007406/7` 发 `method=5`、`10007408` 发尾标志 2。新增原生结果窗口静态证据后，接入现行 PVF 权重。实机复测表保留实现前的拒绝结果。候选成功回执、原服差分和旧活动可用性待进一步实机核对。 |
| 固定／随机锻造券与便携炉 | 实帧确认固定券 `10008378` 与便携炉 `10003912` 使用尾标志 0，祝福券 `2683049` 用尾标志 1。本轮接入可识别的固定 `fixed -1`、无指定名单的随机锻造声明和带装备等级范围的便携炉。每次使用结算一件，与装备同事务提交。指定清单与活动窗口等剩余规则待证。普通锻造由 `439b6788c` 接入。 |
| 便携强化／增幅与无限器 | A21 确认成功之兆 `10007838/9` 分别为 `method=0/1`，材料槽为器具、辅助槽 `FFFF`。UI 报价为普通成功率的 130%，并提示超级保护。用户确认器具只扣自身后，接入零金币、零普通材料及既有自动保护结算。旧便携器、无限器和其他活动模板仍待取样。 |
| #373 其余行 | 装扮合成的高阶／回忆变体、扩容未列模板及开盒旧类型仍待证。既有扩容 `86b8ed865` 与开盒 `4091db609` 各覆盖已识别路径。#319 的 `99ec85d42` 已切回静默回执，后续曾反馈确认窗仍在，需另追原生 UI 收尾。 |

## 独立自动验证

- 使用真实 dev PVF。解决方案按 `EquipmentReinforcement`、`EquipmentForging`、`EquippedUpgradeTicket`、`EquipmentUpgradeRule`、`ForgingFrameIntegration`、`ReinforceItemWire`、`LevelUpTicket` 的测试名筛选，Infrastructure 36、Application 217、Protocol 23、Networking 1，总计 277 通过。另跑 `EquipmentAmplificationTests`，19 通过。两次均零失败、零跳过。领域及 handler 测试涵盖故障注入后的回滚，包含券、金币、装备和锻造材料。
- 基线 [EquipmentUpgradeWireTests](../../../Server/tests/Dfo.Server.Networking.Tests/Characterization/EquipmentUpgradeWireTests.cs) 在 dev 和 release PVF 分别通过。固定券 `7275` +3→+12，普通锻造 `3326×39` 使锻造 0→1。重复序列无二次扣费，`method=5` 和锻造尾 1/2 在基线上拒绝。新连接回读两种等级、各资产及同一装备 UID。
- 实现后的线路扩展了固定锻造券、祝福锻造券、便携炉、错分流拒绝、同序列重放和新连接回读。使用真实 dev PVF 跑 `EquipmentUpgradeWireTests`、`EquipmentForging`、`EquipmentUpgradeRuleServiceTests`、`EquipmentReinforcement`、`EquippedUpgradeTicket`，Infrastructure 36、Protocol 3、Application 209、Networking 1，共 249 项通过。使用 release PVF 另跑该 TCP 用例，1 项通过。两次零失败、零跳过。验证使用独立 SQLite 与空闲端口，日志在 `artifacts/issue-373/live/forging-regression-final.log` 和 `forging-release-wire.log`。
- 服务端仓的 `Document`、`protocol`、`Server` 写入均限定在独立工作树。外层共享 `Document`、`ClientEvidence` 和 `ClientStore` 资料以只读方式核对。实机由用户授权后在隔离客户端、Host 和测试 SQLite 上进行。

## A21 隔离服实机结果

记录于 2026-12-01，原版 A21、dev `content:0.3.3-dev.1`。完整请求体与本服回执见[日志摘录](../../../protocol/patterns/data/traces/a21-upgrade-consumables-373-20261201.log)。

| 道具 | 用户观察与日志／测试库对应 |
|---|---|
| `10008378` 固定锻造券 | 穿戴 UID 6 锻造 0→7，券 4→3，强化 +12 保留。 |
| `2683049` 祝福锻造券 | UID 12 锻造 0→3、UID 13 锻造 6→3，两张券各扣一张，4→2。两次命中 `3:80000`，该样本其余权重为 `4:19000, 5:100, 6:100`，合计 99200。 |
| `10003912` 便携锻造炉 | UID 13 冲 4 阶抽到 3980，超过 3000 成功权重，保留 3 阶。UID 11 锻造 0→1，既有强化 +15 保留。用户返回选角后再进入角色，仍显示锻造 +1。炉子两次共扣 2 个，4→2。 |

锻造样本中的金币 `998280`、强烈的气息 `300` 均保持。其余待实机工作包括幸运券的原服成功／失败回执、锻造 +6/+7 的原服结算边界、便携强化／增幅器的完整资产与保护差分、旧活动和指定装备限制。装扮、扩容、开盒及 #319 独立确认窗继续按各自证据推进。

### 幸运券和新便携器边界复测

| 用户操作 | A21 请求及本服响应 | 结论 |
|---|---|---|
| 幸运强化券分别选择强化 +14、+15 | `0x0050 method=5`，目标槽 51、52，均回 `00 17`，界面显示“该道具无法强化和赋予异次元气息” | PVF 声明 +14 及以下。两档都能提交，客户端未先拦下 +15。本服在等级校验前统一拒绝 `method=5`。 |
| 幸运增幅券分别选择红字增幅 +14、+15 | `0x0050 method=5`，目标槽 53、54，均回 `00 17`，文案同上 | 红字目标同样通过客户端提交。PVF 声明同为 +14 及以下，本服等级门槛尚未接入。 |
| 幸运锻造券选择锻造 +7 | `0x01B7` 尾标志 2，目标槽 57，回 `00 0D`，界面显示“该物品无法继续强化” | +7 能发包。回执来自本服未接尾标志 2，与原服锻造上限仍需分别取证。 |
| 成功之兆强化器、增幅器分别选择普通 +14、红字 +14 | 超级保护确认后，分别发 `0x0050 method=0/1`，材料槽 110/111、辅助槽 `FFFF`，均回 `00 16`，界面显示材料不足 | 接入前的普通升级材料匹配以道具 ID 不符拒绝。收费和保护的后续核对见下节。 |

复测后只读核对测试库，三张幸运券和两种便携器各 4，超级强化／增幅保护券各 4，金币 `998280`，强烈的气息 `300`，目标等级均保持。完整帧见[隔离服帧摘录](../../../protocol/patterns/data/traces/a21-upgrade-consumables-373-20261201.log)。

### 幸运券候选实现

- **ClientStatic。** `0x0050` 成功回执的 `body[1]` 在 `0x0113DA15–0x0113DA21` 读入，在 `0x0113DF26–0x0113DF2D` 保存到 `0x0399381C`。结果窗口在 `0x02478F85` 明确检查值 5，并有独立处理。`0x0113DF1C–0x0113E024` 显示偏移 10 为 0 时，升一级、降一级和保级的候选回执都能通过相应等级比较。锻造结果沿用已有 13B 回执，0/1 对应成功／概率失败。来源为本契约所列 b1 映像。
- **ContentStatic / High。** 强化、增幅说明仅升／降一级，表中的第二列全为 0。锻造说明仅升一级／保留，第一列全为 0。锻造第三列按 0–6 阶为 `100/60/60/40/35/20/17`，第一阶与普通锻造同为 100%，其余各阶高于普通锻造的 `50/50/30/30/15/15`，与券说明吻合。因此按权重列依次解释为降级、保级、升一级。原服的抽取次序仍无实帧。
- **CurrentImplementation。** 依据材料槽中的 `[lucky enchant deed]` 参数选择规则，仅使用 PVF 行允许的当前等级。强化和增幅允许 +0 至 +14，+15 拒绝。锻造允许 +0 至 +6，+7 按缺少等级行拒绝。成功或概率失败消耗一张幸运券，金币、普通材料和装备保护券保持。规则与装备实例、券的变更共用既有事务。`[need material]` 仍为商店兑换声明。
- **独立验证。** 新增真实 TCP 用例在旧实现上观察到 `00 17`，接入后验证幸运强化／增幅成功、+14 结算、+15 拒绝、锻造 0→1、+7 拒绝、同序列重放及重登资产。另有固定抽取值覆盖三种强化结果和锻造概率分界。dev PVF 筛选 `EquipmentUpgradeWireTests`、`EquipmentForging`、`EquipmentUpgradeRuleServiceTests`、`EquipmentReinforcement`、`EquippedUpgradeTicket`、`EquipmentAmplificationTests`，共 275 项通过。release PVF 的 `EquipmentUpgradeWireTests` 两项通过。日志在隔离工作树 `artifacts/issue-373/lucky-green-final.log` 和 `lucky-release-wire.log`。
- **待 A21 实测。** 在运行候选的隔离服上，分别对低等级普通和红字装备及 0 阶武器用一张对应幸运券，检查必成样本、窗口收尾、扣一张和重登。然后复测 +14/+15 和锻造 +7，核对 +14 的降级或成功分支，以及越界拒绝后的资产。原测试服务进程仍使用之前的候选。

### 成功之兆便携器和超级保护

- **WireCaptured + ClientVerified。** `10007838/10007839` 在 +14 目标弹出超级保护确认后，以 `method=0/1` 发实际器具槽，辅助槽仍为 `FFFF`。用户确认器具的使用费用为一件器具，金币和普通强化／增幅材料无需消耗。原拒绝 `00 16` 已在上面的复测表归档。
- **ContentStatic。** 现行 PVF 两个器具分别声明 `[new portable upgrade]`／`[new portable amplify]`，参数均为 `0 14 30000`，装备等级 1–85，使用地点为城镇和赛丽亚房间。`10007840` 强化超级保护券声明 `[new protect equipment] 10`，描述强化 +11 及以上的适用失败自动扣一张并退到 +10。`10007841` 增幅超级保护券声明 `[new amplify protect equipment] 7`，描述增幅 +8 及以上的适用失败自动扣一张并退到 +7。两种说明均给相应超级券高于普通券的优先级。
- **CurrentImplementation。** 只接入上述两个已取证器具。基准成功率乘 130% 并封顶 100%。成功或结算失败扣器具一件。成功保留保护券，触发保护的失败才扣所选券一张。复用现有强化／增幅失败表、超级优先、两类型互斥和同事务提交。保护槽通过提交后库存更新刷新。旧材料不足的提示随器具专用结算路径消除。`490002393` 属另一个活动模板，当前仍需单独实机确认。
- **独立验证。** dev PVF 相关筛选 281 项通过。release PVF 通过 6 项器具结算及 2 项真实 TCP 用例。固定抽取值验证 130% 边界的相邻两值、成功不扣保护、失败优先消耗同类超级券、仅有同类普通券时的兜底、两类保护隔离、资产和实例重登持久化。TCP 覆盖旧请求入口、跨类型拒绝、相同序列重放及重连回读。测试日志为 `artifacts/issue-373/portable-green-final.log`、`portable-release.log`。
- **待 A21 实测。** 持有同类普通、超级保护券各一张，在更新后的隔离服分别用两个器具对 +14 目标确认。核对成功时等级 +15 且两张券保持。抽中适用失败时，强化保留 +10、增幅保留 +7，超级券扣一张且普通券保持。核对器具仅扣一件、金币和普通材料原值及重登回读。
