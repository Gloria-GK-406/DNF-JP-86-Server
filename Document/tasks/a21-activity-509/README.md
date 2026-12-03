# #509 分段热时与活动 Buff

日服在 Act21 上线当天公布了按消耗疲劳分段生效的周末活动。现行 A21 PVF 同时保留 CHN 分段脚本，两者尚无可核对的启用或协议映射。主线没有该活动的玩家流程，#509 保持开放，下一步需要已启用活动的同版 JP A21 样本。 [#509](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/509) · [Act21 更新](https://arad.nexon.co.jp/news/update_view.aspx?no=7822) · [日服当期活动](https://arad.nexon.co.jp/news/notice_view.aspx?no=7798)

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

## 主线与后续接线

**CurrentImplementation。** 本轮核对远端 `main@6352d39b21a419f3f3a3a1788d1590beac0ec2b0`，与任务基线一致。活动框架现有 GM 启停、期次、有效期和入场／在线刷新投影。无限疲劳、掉率、幸运角色及后者使用的疲劳加速各有独立规则。经验模型有 `FatigueBuff` 明细槽，但无按本活动期次和阶段计算该收益的来源。当前找不到 #509 的活动登记、阶段状态、属性投影、疲劳恢复或验收。 [托管活动](../../ManagedEvents.md) · [经验模型](../../../Server/src/Dfo.Server.Abstractions/World/ExperienceBreakdown.cs) · [疲劳扣点和加速](../../../Server/src/Dfo.Server.Application/World/DungeonFatigueCosts.cs)

#509 的 GitHub 阻塞依赖列表为空，时间线关联总单 #547，父范围 #100 已合入的 PR #139 是周签到子项。检查 #509 关联、Git refs 及热时命名，未找到专用候选或已合入 PR。前序 #503 在核网吧资格与点数，现有 `task/online-time-reward-321@8ef4d3cb4` 发在线点券／代币，均无本活动可合入的专用交付。 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) · [#100 交付记录](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100#issuecomment-6022150192) · [#503](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/503) · [#321](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/321)

待确认入口、资格、阶段权威和收益后，排期沿用托管活动声明。世界服务的疲劳扣点成功后才推进实际消耗计数，阶段与一次性恢复随同一领域事务结算，经验由现有经验计算入口按已证来源入账。阶段计算、去重键和重登恢复策略取决于样本确认的角色或账号归属以及重置周期。按实际启动、阶段和结束线序选择入场、在线刷新或回城投影。在证据补齐前仅归档调查，本轮没有生产行为改动。

## 下次取证与验收

1. 优先找 2016-12-07 日服这期活动的归档双向帧，或能实际开启同一期规则的 JP A21 参照环境。先记录客户端／PVF 哈希、活动 ID 或开启配置、时区和频道。当前 ServerS4A21 与主线均未找到该开启路径，单纯连接两者不能用于验收原生开启。
2. 选择正常消耗疲劳的角色和地下城，记录窗口外的疲劳、属性、技能及结算经验。窗口内分别观察已在线和新选角的角色。从选角开始保留下行族、类型、长度、时间戳和所有上行。记录入口来自自动提示、活动菜单或其他位置。出现可点控件时，单独采点击前后的帧。
3. 从低于第一阈值推进到相等及超过，逐次记录扣点事件、Buff 图标／属性及通关经验。通过相同地下城、难度和结算评级做对照。跨第四、五段时另记恢复前后疲劳，重发或重登后检查是否二次恢复。若出现物品、邮件或领取控件，另采领取、重领及实际入账结果。
4. 在阶段生效时分别测试换房、回城、重进、重登，以及条件允许时的换角、换线。跨 390、跨日界和跨运营截止分别采样，核对状态是否撤销和下期如何重建。补一组无资格条件和一组经验药叠加，用以区分入口资格、经验源与属性应用。
5. 以有无 Buff 的字段差分定位真实下行；若专用号仍未出现，也比较通用 `EVENT_INFO`、`0x0024`、通关 `0x0023`、`0x0025` 和角色属性帧。保留未裁剪原始日志及配套观察，回填 [协议记录](../../../protocol/patterns/a21-hot-time.md) 后再实现。

## 本轮可复核检查

- 构建 `Tool/PvfProbe/PvfProbe.csproj` 成功，0 警告、0 错误。用 `PVF_ARCHIVE_PATH` 指向三份档案，分别运行 `dotnet Tool/PvfProbe/bin/Debug/net10.0/PvfProbe.dll tokens event/chn_event/chn_burningtimebuff.evt 65`。三份的 62 个 token 完全一致。
- 从只读归档转储运行 `protocol/patterns/data/census-identity.py`，将 `DNF_A21_DUMP_PATH` 指向[协议记录](../../../protocol/patterns/a21-hot-time.md)所列镜像，输出写入临时目录。按方向、族和编号的 5 个阴性身份、5 个正对照全部通过。
- 新增的本地 Markdown 链接和同步检查器的 `--self-test` 通过。全量 `check-server-documentation-sync.py --repo-root .` 用主线原 catalog 及本次 catalog 复跑，两者退出码均为 1，输出逐字一致，共 833 条诊断。首条涉及 `ClientMessageType.GameAccountStrikerSelect`，该枚举定义位于检查器源码扫描范围 `Dfo.Server.Protocol` 之外的 `Dfo.Server.Data`。
- 工作树 `task/a21-activity-509` 只写报告及协议证据。验证使用独立构建目录和临时普查输出，无运行时测试或玩家数据操作。
