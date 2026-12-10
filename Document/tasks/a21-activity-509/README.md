# #509 分段热时与活动 Buff

候选在 GM 托管活动启用后，经普通地下城入场、首次换房、疲劳结算和通关结算运行。默认期内五段数值沿用 Act21 上线当天的日服公告。原生热时专用界面待实机取证。 [#509](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/509) · [Act21 更新](https://arad.nexon.co.jp/news/update_view.aspx?no=7822) · [日服当期活动](https://arad.nexon.co.jp/news/notice_view.aspx?no=7798)

## GM 配置与已接线的候选

| 阶段 | 本期当日实扣疲劳 | 通关基础经验加成 | 四维 | 技能等级 | 技能冷却 | 一次性疲劳恢复 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 9 | 20% | +25 | 0 | 0 | 0 |
| 2 | 25 | 50% | +50 | 0 | 0 | 0 |
| 3 | 65 | 75% | +75 | +1 | −15% | 0 |
| 4 | 121 | 100% | +100 | +1 | −30% | 44 |
| 5 | 211 | 100% | +100 | +2 | −30% | 112 |

- GM「活动」中的「疲劳燃烧」出厂停用。配置起止时间、五段递增阈值、通关经验百分比、每段恢复量和累计上限（默认 390），再启用。窗口包含开始时间，截止时立即失去服务端待遇，在线客户端由活动对账刷新。第一次启用冻结期次配置，停用后可按原配置恢复。下一次运营窗口或参数变化使用「新建期次」。本服的每一期是单个窗口，周末和节假日排期由 GM 配置。
- 按角色、期次和服务器疲劳日界累计窗口内成功实扣。练习、专属副本、免扣和重复进同一房间不计。恢复不降低累计值，也不会囤到超过角色疲劳上限。跨多个阶段时分别结算本次跨到的恢复，阶段进度与疲劳写入同一 SQLite 事务。390 仍处于有效区间，超过后保留已入账的恢复并结束待遇。本期停用期间停计，重开恢复相同疲劳日的进度。换角独立，重登、换线和重启读取同一角色的持久记录。默认业务日界为北京时间 06:00。
- 通关时按当前有效阶段计算，加成独立于经验药等来源。击杀及任务没有本活动经验。结算复用 `NOTI 0x0023` 疲劳燃烧栏，恢复余额复用 `NOTI 0x0024`，活动日历复用 `NOTI 0x006C`。疲劳恢复直接入账，无领取按钮。
- 四维、技能等级和冷却由 A21 的通用角色 Buff 消费。使用热时 PVF 的客户端可以在 GM 勾选「启用属性 Buff」，普通副本内依据当前阶段替换 29051–29055 的其中一项，回城、跨日、停用或结束撤掉。原 PVF 客户端使用默认的服务端经验和恢复路径。通用帧和候选内容的客户端表现待 A21 实机确认。 [协议记录](../../../protocol/patterns/a21-hot-time.md)

## 原生阶段提示

在 GM 中勾选「显示原生热时阶段」后，服务端要求 PVF 的三份 `[burning fatigue event param]` 表和期次的五段疲劳阈值、经验百分比及结束点匹配。客户端用同一份 PVF。同步沿用日历身份 `15` 和疲劳通知尾字段。1123 实机已确认提示出现在屏幕底部疲劳条附近。活动日历说明自动展示本期的累计方式、重置、各阶段门槛、经验以及适用的属性和疲劳恢复。 [协议与实机证据](../../../protocol/patterns/a21-hot-time.md#原生阶段提示与角色着色)

将该期次的 `parameters` JSON 保存为单独的文件，作为 PVF 工具的第三个参数。两参数用法仍可用于只验证属性 Buff。变更阈值、经验百分比或上限时需重生成配套 PVF。

```powershell
dotnet run --project Tool/PvfHotTimePatch -- <源PVF> <新PVF> <期次参数JSON>
```

快速期次的疲劳阈值为 `1,2,3,4,8`，上限 `12`。进普通图扣疲劳后核对疲劳条附近的阶段。提示的分子是距离下一段还缺多少点，分母是本段区间共需多少点。累计正好 `8` 点时，第五段提示预期为 `5/5`，结束点为 `13`。重复进同一房间不推进，第四、第五段恢复 `2、4` 点。回城和重登核对进度，超过 `12` 点或 GM 停用后核对提示退出。

## 隔离实机演练

1. 用独立 Host 配置、空闲端口和测试数据库启动本分支。数据库结构为 v64，若使用已有的隔离 v63 快照，先离线运行 `dotnet run --project Tool/DbMigrate -- <隔离数据库>`，再启动。准备两个角色，其中一个选择会正常消耗疲劳的普通地下城。
2. 完整验证属性时，从 dev 源档案生成专用 PVF。输出路径用全新临时目录，之后由 ClientStore 将结果登记为测试内容，生成独立 trace 客户端。复用相同补丁版 PVF 作为隔离 Host 的内容。先确认方案客户端已使用该版本，再勾选属性 Buff。

   ```powershell
   dotnet run --project Tool/PvfHotTimePatch -- <源Script.pvf> <新目录中的Script.pvf>
   ```

   在 ClientStore 目录从生成补丁时所用的 dev 内容派生，补丁和登录器版本取当期 dev 通道的值。以下示例使用独立通道 `lab-509` 和独立客户端，地址填该隔离 Host 的启动器接口。PowerShell 中将尖括号占位符替换为实际值后再执行。

   ```powershell
   python -m clientstore derive content 0.3.3-dev.1 <新内容版本> --override "Script.pvf=<新PVF绝对路径>" --note "热时五段实机"
   python -m clientstore channel set lab-509 --content <新内容版本> --patch <dev补丁版本> --launcher-local <dev登录器版本>
   python -m clientstore client new Client-509 --channel lab-509 --profile trace --server <启动器接口URL>
   python -m clientstore client verify Client-509
   ```

3. GM 配一个短窗口并启用。先用阈值 `1,2,3,4,8`、恢复 `0,0,0,2,4`、上限 `12` 快速演练，经验保持默认。窗口外对照疲劳、四维和结算。窗口内进入普通图，再首次进入几个房间。确认属性阶段随扣点更新，第四、第五段各回一次疲劳，重走已访问房间无额外恢复。按相同难度和评级通关，对照燃烧 EXP 和到账。普通原 PVF 的演练可直接查看疲劳和 EXP。
4. 回城观察属性撤掉，重进、断线重登或换线后进入普通图，检查恢复到同一阶段。用第二角色确认累计独立。用练习或免扣作对照。到达上限仍有效，超 1 点后回到基线。
5. 让角色留在副本，分别跨日界和窗口截止，等待一次活动刷新（最长约一分钟），核对 Buff 撤掉和之后的结算不再计热时加成。可另测手动停用、恢复同一期及新建期次。最终新建窗口使用默认阈值复验 44／112，预先保证有足够的疲劳（基础上限 156 加第四段 44 后仍需额外 11 点才能到达第五段）。
6. 留存 `0x0024`、`0x0023`、`0x01E8`、`0x01E9` 的原始帧，配对属性面板、冷却和余额观察。客户端是否把五段作为原生热时显示、属性及冷却的实际适用范围、进出房时点和节假日原生排程仍需验证。

## 日服 A21 当期的玩家流程

| 环节 | 当期公告支持的行为 | 当前待证 |
| --- | --- | --- |
| 开放、入口及资格 | 2016-12-07 至 2017-01-11 维护前，通常从周六 06:00 到周一 06:00，另有节假日加开 | 开关 ID、客户端按钮或状态提示、角色等级、频道、地下城资格和计量归属 |
| 阶段推进 | 消耗疲劳累计到 9、25、65、121、211 进入一至五段 | 首个扣点、跨阈值的生效时刻、返城重进或换线是否继续，同账号换角是否共用 |
| 生效及收益 | 各段有四维与通关经验加成。后段含技能等级、冷却缩减，第四／五段分别给 44／112 疲劳恢复。公告说明可与成长秘药及经验 Buff 叠加 | 结算实际字段、恢复是否直接入账及如何避免重复发放、在副本内开始或结束时如何更新，是否另有直接领取入口 |
| 结束及恢复 | 公告说明累计消耗超过 390 时效果结束，另有运营有效期 | 390 临界线序、窗口截止时的属性撤销、次日重置、重登恢复及错过阶段的行为 |

以上是 [日服当期活动规则](https://arad.nexon.co.jp/news/notice_view.aspx?no=7798) 的玩家行为记录。定点在线发奖由 [#513](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/513) 跟踪，消耗疲劳累计领奖由 [#523](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/523) 跟踪。

## 三方证据与版本差异

### A21 客户端与 PVF

**ContentStatic · Confirmed。** dev `content:0.3.3-dev.1`（`A97132DD…`）、release `content:0.3.2`（`E1F3A25C…`）和上游客户端档案（`8FA275A3…`）均有 `event/chn_event/chn_burningtimebuff.evt`。三份的解码 token 序列一致，单个 `[burning time event param]` 段内有 60 个 Int32，可按首列 0–4 分成五组，每组 12 个整数。第二列依次为 1800、900、1500、1800、0。单位、末行 0、后续列及触发器均待消费代码证明。同批 PVF 有 `ui/event/burningfatiqueevent.xui`、`ui/event/burningfatiqueevent_chn.xui` 和 `ui/event/burningevent.xui`，界面文件和 CHN EVT 的互相调用仍待证。另有 `chn_burninguptospecificlevel.evt`，其同名协议为另一个升到指定等级的活动。

**ClientStatic / WireCaptured / ClientVerified。** 复跑身份普查未发现上游枚举所列扩展热时号的收发路径。原生 A21 有经过改值验证的通用经验分项，尚未采到该活动从开启到结算的双向帧或真实生效记录。在 `ClientEvidence/traces`、仓内 `protocol/patterns/data/traces` 的文本和日志中按候选号及枚举名检索，无可用活动样本。两种资料支持的边界见 [A21 协议记录](../../../protocol/patterns/a21-hot-time.md)。

### 70 服务端参照

**70Reference。** `Research/1995chen-dnf@504b4a3721dea6eb151d3fd536549ba3edbcdeeb` 的 `other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。`CBurningFatigueEvent::StartEvent(Word_Param)`（`0x0810A048`）与 `EndEvent`（`0x0810A09A`）置开关。EXP 路径先检查重复活动 15 的开关，再把当前角色已用疲劳传入 `getBonusExpRate`（`0x0810A0EC`）。`getRefillFatigue`（`0x0810A166`）按扣点前后的阈值交叉返回恢复值。[EXP 调用指令](../../outputs/illusion-tower-20261003/tw70-functions.md)

同一 ELF 还有独立的 `CPCRoomBurningEvent` 和带邮件发放的 `CUser::_processFatigueBuffEvent`，两条分支不能作为当期日服入账依据。台服 70 的 `Script.20130704.pvf` 通过旧档案只读解析器检查 321,277 个文件名，`burningtime`、`hottime`、`burningfatique`、`burningfatigue` 均无命中。70 支持「按已用疲劳分段」的设计参照，其编号、阈值、经验类别及邮件行为只适用于该样本。

### ServerS4A21 上游参照

**UpstreamReference。** 本地 `ServerS4A21@5ea893b6056426d3e0167963d229a2a7efb7376c` 及第三方 v3.3 反编译源码按 `BURNING_TIME_BUFF`、`RENEWAL_HOT_TIME_EVENT`、`HOT_TIME_DATE_UI_EVENT_UNIV`、`chn_burningtimebuff` 检索。相关 C# 命中仅为协议枚举，未定位对应配置、启用、消费者、阶段或发放逻辑。上游 `DungeonProgressNotificationProjector` 会把经验药增量传入 `ExpNotificationBuilder` 的 `fatigueBuffBonusExp` 参数，属于上游对显示槽的用法。上游没有可用于验证 #509 的已知通路。[经验来源对账](../../outputs/experience-client-mapping-20260928/source-audit.md)

## 主线与参照分支

**CurrentImplementation。** 本轮核对远端 `main@6352d39b21a419f3f3a3a1788d1590beac0ec2b0`，与任务基线一致。活动框架现有 GM 启停、期次、有效期和入场／在线刷新投影。无限疲劳、掉率、幸运角色及后者使用的疲劳加速各有独立规则。经验模型有 `FatigueBuff` 明细槽，但无按本活动期次和阶段计算该收益的来源。当前找不到 #509 的活动登记、阶段状态、属性投影、疲劳恢复或验收。 [托管活动](../../ManagedEvents.md) · [经验模型](../../../Server/src/Dfo.Server.Abstractions/World/ExperienceBreakdown.cs) · [疲劳扣点和加速](../../../Server/src/Dfo.Server.Application/World/DungeonFatigueCosts.cs)

#509 的 GitHub 阻塞依赖列表为空，时间线关联总单 #547，父范围 #100 已合入的 PR #139 是周签到子项。检查 #509 关联、Git refs 及热时命名，未找到专用候选或已合入 PR。前序 #503 在核网吧资格与点数，现有 `task/online-time-reward-321@8ef4d3cb4` 发在线点券／代币，均无本活动可合入的专用交付。 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) · [#100 交付记录](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100#issuecomment-6022150192) · [#503](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/503) · [#321](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/321)

## 验证记录

- Release 解决方案构建成功，0 警告、0 错误。全量 `Category=Unit` 通过 3,005 项，普通副本准入、换房及疲劳／经验专项通过 42 项。
- 隔离宿主覆盖 GM 参数校验、预定开始、五级推进、同一阈值并发、回滚后重试、重登、通关 `0x0023`、通用 Buff 启停、窗口结束、跨日和新建期次。真实的首次普通换房推进计数，重访和旧房间状态重复提交保留原账本。
- DbMigrate 通过 88 项，v63 临时库迁移后疲劳账本保持一致。GM Web 通过 202 项测试，生产构建成功。
- 从 dev PVF 生成隔离测试档，原档 SHA-256 保持一致。读回五条属性 Buff 的 ID、四维、技能等级和冷却均与表一致，补丁档 SHA-256 为 `C30520DC464C7DE1DBB4860159E391A618C87BE15A986F777CE0A317EDAE06DF`。

## 静态取证复现

- 构建 `Tool/PvfProbe/PvfProbe.csproj` 成功，0 警告、0 错误。用 `PVF_ARCHIVE_PATH` 指向三份档案，分别运行 `dotnet Tool/PvfProbe/bin/Debug/net10.0/PvfProbe.dll tokens event/chn_event/chn_burningtimebuff.evt 65`。三份的 62 个 token 完全一致。
- 从只读归档转储运行 `protocol/patterns/data/census-identity.py`，将 `DNF_A21_DUMP_PATH` 指向[协议记录](../../../protocol/patterns/a21-hot-time.md)所列镜像，输出写入临时目录。按方向、族和编号的 5 个阴性身份、5 个正对照全部通过。
- 调查提交 `81470211e` 的 Markdown 链接和同步检查器自测通过。调查时的全量同步检查在原 catalog 与调查版 catalog 上报同样的 833 条诊断。首条涉及 `ClientMessageType.GameAccountStrikerSelect`，该枚举定义位于检查器源码扫描范围 `Dfo.Server.Protocol` 之外的 `Dfo.Server.Data`。
