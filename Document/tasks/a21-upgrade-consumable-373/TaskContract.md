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
| 固定强化、增幅与祝福随机强化 | `33e26f34f` 固定券、`a0ea67507` 穿戴目标、`e9101f66a` 随机强化已在主线。#347 仍需确认实际请求和回执偏移 10 的校验条件。[固定券回执](../../../protocol/game/server-to-client/CMD-0x0050.md#固定券回执校验373) |
| 活动券的 `[need material]` | `d3b266c03` 已改由商店读取。右键结算使用该动作自己的材料规则，`10007406`、`10008378`、`490000699` 上的同名标签均不单独证明使用扣料。 |
| 超级强化／增幅保护券 | `e1d4c216d` 与 `d84f0f7a5` 已接两种 action。真实 PVF 测试覆盖 `10007840` 保留 +10、`10007841` 保留 +7、禁止跨强化类型使用，领域测试覆盖保护优先级、扣除和回滚。 |
| 幸运强化／增幅与幸运锻造 | A21 已找到动作 117 的两种请求出口。关键权重列义、成功回执判别值和旧活动可用性尚缺足够证据，当前继续拒绝。 |
| 固定／随机锻造券与便携炉 | A21 原生存在尾标志 1 的道具槽路径、尾标志 2 的幸运路径。需分别取得固定券、随机券、便携炉的请求与结果，确认每类走哪个标志、是否适用目标清单和如何刷新物品。普通锻造已在 `439b6788c` 接入，既有 A21 反馈覆盖普通武器和重登。 |
| 便携强化／增幅与无限器 | 现行 PVF 可证各自有独立动作、适用等级及部分概率参数。A21 尚缺每类模式／材料槽及成功、失败保护或销毁的收费差分。 |
| #373 其余行 | 装扮合成的高阶／回忆变体、扩容未列模板及开盒旧类型仍待证。既有扩容 `86b8ed865` 与开盒 `4091db609` 各覆盖已识别路径。#319 的 `99ec85d42` 已切回静默回执，后续曾反馈确认窗仍在，需另追原生 UI 收尾。 |

## 独立自动验证

- 使用真实 dev PVF。解决方案按 `EquipmentReinforcement`、`EquipmentForging`、`EquippedUpgradeTicket`、`EquipmentUpgradeRule`、`ForgingFrameIntegration`、`ReinforceItemWire`、`LevelUpTicket` 的测试名筛选，Infrastructure 36、Application 217、Protocol 23、Networking 1，总计 277 通过。另跑 `EquipmentAmplificationTests`，19 通过。两次均零失败、零跳过。领域及 handler 测试涵盖故障注入后的回滚，包含券、金币、装备和锻造材料。
- 新增 [EquipmentUpgradeWireTests](../../../Server/tests/Dfo.Server.Networking.Tests/Characterization/EquipmentUpgradeWireTests.cs) 以真实 TCP 及主线组合运行。固定券 `7275` 使武器 +3→+12，消耗一张。普通锻造消耗 `3326×39`、锻造 0→1。重复相同请求序列未再次扣费，`method=5` 和锻造尾 1/2 只收到拒绝回执。新连接选角回读两种等级、券数、锻造材料和金币，SQLite 核对同一装备 UID。dev 和 release PVF 分别通过该用例，零失败、零跳过。
- 独立服务端目录为实目录。外层 `Document`、`ClientEvidence`、`ClientStore` 等链接通往共享工作区，仅读取所需资料。自动验证使用任务专属临时目录中的 SQLite 和自动分配的空闲端口。日志及 TRX 保留于 `artifacts/issue-373/`。模拟 TCP 的输出为服务端验证，A21 实帧和界面待用户安排。

## 实机取证顺序

1. 以同哈希 A21 与一份同版本 PVF 准备隔离角色。先记录目标 UID、模板、容器及槽、强化／增幅／锻造等级、封装、红字、耐久、券、保护券、金币和材料。固定券先测 `7275`，使起始等级与 +12 相差超过一级，分别在背包及穿戴状态使用。另用 `10008100` 或 `10008107` 对已辨识红字装备操作。记录 0x0050 的完整请求、ACK 偏移 10、邻接 0x00FD、槽刷新和 UI 文案，错误样本保留失败前后资产。
2. 分别对 `10007406/10007407/10007408` 右键并确认，抓完整请求、窗口退出及辅槽。对幸运强化／增幅选择 +14 与 +15，锻造选择 +0、+6、+7。自建服当前只用于核对请求与拒绝不扣，权重、封装等规则需要可用的原生数据或可信原服结果佐证，少量成功或失败样本只能验证结果形状。
3. 各试一张固定锻造券 `10008378`、随机锻造券 `2683049`、旧便携炉 `10003912`。记录右键、选装备、取消及确认的差分，抓 0x01B7 实际材料槽和尾标志。便携强化／增幅有取证窗口时，再分别测旧器和 `10007838/10007839`，记录金币、通常材料、保护券是否变化。
4. 成功、概率失败和条件拒绝后正常退出重登，核对装备实例、等级、券和各资产。先完成原生请求及回执取证，再据此确定每个变体的手续费和结算策略。
