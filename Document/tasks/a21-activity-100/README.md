# #100 签到、在线与热时整体复核

复核基线为远端 `main@6352d39b21a419f3f3a3a1788d1590beac0ec2b0`，与本工作树的起点一致。#100 在 GitHub 仍为 `OPEN`。它要求累计在线、签到日历、阶段奖励、补签与热时均有玩家闭环，并有实机验收。主线已有累计周签到及托管活动框架。周签到仍缺完整客户端验收，其他专用活动也有实现和证据缺口，当前处置为取证受阻。[父 Issue #100](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100) · [#547 第 22 项](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547)

GitHub 的 `blocked_by`、`sub_issues` 未登记前置项或正式子 Issue。按 #547 和各 Issue 正文的范围关联复核 #499、#544、#503、#509、#513，并核对父项明确关联的 #321。各项仍为 `OPEN`。#100 唯一评论确认周签到日历和专用窗口展示，明确留待验证真实通关计数、领奖和跨周。主线的周签到来自 PR #139（合并提交 `81f4373f8`），PR #553（`ef6fb00eb`）将通用启停、期次及投影改为活动自注册，其用户确认覆盖 GM 与真实 TCP 协议代测。[父项交付评论](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100#issuecomment-6022150192) · [PR #139](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/139) · [PR #553](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/553) · [#553 协议代测](../self-registering-activities/user-test.md#测试结果)

## 主线覆盖与前序交付

| 项目 | 主线 `CurrentImplementation` | 可复用交付与剩余项 |
| --- | --- | --- |
| [#499 累计周签到](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/499) | 2208 启用后入场投影活动日历及签到状态。有效的推荐副本结算以实例去重，按账号／期次／业务周累计。达标后打开原生窗口签到，签到记录与当前角色邮件同事务提交，包含当周奖及适用累计奖。停用和到期拒绝推进及领取，新期重置且保留旧邮件。 | `task/a21-activity-499@15928c28d` 已修正真实 PVF 回归并扩到全部累计档和跨周。本地提交待集成。实机仍需覆盖原生按钮、邮件实际取件、同账号角色切换／重登、跨周和重复领取。 |
| [#544 每日签到、累计与补签](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/544) | 有周签到与公用活动日历。缺每日活动声明、跨日进度、专属状态和领奖。周签到额外字段的操作语义仍未知。 | `task/a21-activity-544@7cfc47958` 提供版本区分、协议取证与实机清单。需要确认现行日服入口与规则，以及漏过业务日后补签的实际入口、资格、代价、目标日期和奖励。 |
| [#503 原生网吧在线点数](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/503) | 有托管活动框架和登录兼容网吧状态。活动 228 缺专属进度、`CMD 0x0279` 路由及 `NOTI 0x0232` 投影。 | `task/a21-activity-503@dfc62b74f` 定位请求、状态和配表，并验证参照服务端。仍缺现行入口、玩家资格、周期计数时点、回包和实际发奖样本。 |
| [#509 分段热时](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/509) | 有独立的无限疲劳、掉率和幸运角色活动，以及可供后续接入的经验和疲劳处理入口。缺热时期次、阶段、属性投影、疲劳恢复及到期撤销。 | `task/a21-activity-509@81470211e` 补入当期日服行为、脚本和协议普查。仍需同版启用样本和开始／跨段／截止的帧与实际属性、经验及疲劳差分。 |
| [#513 准点在线](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/513) | 有活动启停、在线会话和通用奖励能力。缺 `NOTI 0x0329` 投影及到点资格和结算。 | `task/a21-activity-513@191df053c` 定位 HUD 和无奖励探针。仍缺日服正常开启、时刻边界上的在线资格、自动发放或主动领取，以及同一期重试的样本。 |
| [#321 周期泡点](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/321) | 有账号钱包和精确世界会话。周期发货币尚未进入主线。 | [草稿 PR #323](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/323) 的远端分支 `task/online-time-reward-321@8ef4d3cb4` 与本地整合 `task/a21-activity-321@1db145698` 是同一功能的两份交付。优先复用本地整合，待 A21 钱包、提示、换角和重启验收后集成。 |

`git cherry origin/main <任务分支>` 确认上述本地提交均未进入基线。远端活动分支检索只命中泡点旧候选，相关 PR 搜索未发现 #544、#503、#509、#513 的专用实现。四个取证分支已各自维护协议页和目录，本次复核引用这些记录。可用 `git show task/a21-activity-<编号>:Document/tasks/a21-activity-<编号>/README.md` 读取各自证据与定位。#499 和 #544 同目录另有 `user-test.md`。

## 三方证据与玩家流程

A21 列的内容与静态结论来自前序对现行客户端、PVF 和档案的检查。本轮复核了 dev `A97132DDA…`、release `E1F3A25C…`、upstream `8FA275A3…` 的 PVF 哈希，以及活动代码、历史验收和现有线证。当前 A21 原版 EXE 身份为 `1F8244D3…`，详见[证据台账](../../../protocol/evidence.md)。70 参照取自 `Research/1995chen-dnf@504b4a3` 及 `Research/tw70-pvf-archive/Script.20130704.pvf`。上游参照为 `ServerS4A21@5ea893b6056426d3e0167963d229a2a7efb7376c`。

| 项目 | A21 玩家流程与证据 | `70Reference` | ServerS4A21 上游参照 |
| --- | --- | --- | --- |
| 周签到 | `ClientStatic` 确认 2208 日历键、窗口 `0x01E1`、状态 `NOTI 0x042D` 和按钮 `CMD 0x0441`。三份 PVF 均为普通目标 4 次、12 周奖与 4／8／11 累计档，奖表随归档变化。入口显示有历史实机记录，#553 的 TCP 代测覆盖 4 次结算、签到、邮件、复领拒绝与新期。原生客户端达标、签到实发、附件领取和跨周的 `WireCaptured`／`ClientVerified` 仍缺。 | `CAttendance` 与 70 PVF 对应基于疲劳的签到。检索 70 脚本、SQL、PVF 文件表及 `df_game_r` 活动符号，未见 A21 累计周签到路径。 | `TotalAttendanceService.CheckThisWeek` 加上 `DungeonSettlementHandler.ApplySuitableDungeonAttendanceEvents` 实现账号周统计、主动签到和邮件。它使用通用推荐图周统计、固定 06:00 与次元副本资格例外。JP86 使用期次专属账本与可配置日切。 |
| 每日签到与补签 | 2016 日服官告记录适正图达标后点击图标和签到、按日重置、周六再签一次、按序发角色邮件。当前档案的 2370「随时出席」另有 `ClientStatic` 窗口 `0x01FD`、`NOTI 0x049D`、`CMD 0x04E9`，PVF 提供 28 个日奖位与 5／15／20 累计档。旧 `0x03A4`、`0x03C2` 共用窗口 `0x01B1`，历史日服活动与该组号的对应仍待确认，补签规则及入口同为 `Unknown`。 | `Dispatcher_FatigueAttendance`、账号活动历史和 SQL 日期键支持疲劳版日签。70 PVF 为疲劳 30，dev 同名脚本为 10。旧表含 base/bonus 列，未定位到与 2370 或历史日服手签绑定的入口。 | `DailyAttendanceAnytimeService` 的 2370 默认关闭，推荐图达标自动日签并发邮件，累计档主动领取。日历键留空。旧签到号在路由目录仅见枚举，未定位日服手签与补签。 |
| 原生网吧点数 | `ClientStatic` 定位活动 228、窗口候选 `0x02F9`、查询和领奖 `CMD 0x0279`、状态 `NOTI 0x0232`。三份 PVF 一致，配置主动领日奖，累计阈值 30／60／120／180 分钟与周期 5／10／15／20 个计数单位。静态还有第 5 个周期构包点。当前日服入口、资格、累计单位、ACK 与发奖位置待线证。 | 旧时长版 `Dispatcher_PcRoomPlayTimeReward` 检查 premium 12 和领取次数上限，账号保存，领奖后重置时长，使用 `0x01ED` 和 `0x01A8`。70 PVF 未找到 `pcroomtimepoint` 对应文件。 | `PcRoomTimePointService` 按有效在线区间累计。单日在线满 180 分钟记一个周期单位，四档主动领取至角色邮箱，源码未要求网吧权益。上游 ACK 与回城兼容形状相同，第 5 档请求未启用，均需用目标客户端取证。 |
| 分段热时 | 日服 Act21 公告记录运营窗口与累计消耗疲劳 9／25／65／121／211 的阶段，后段含疲劳恢复。三份 PVF 保留相同的 `chn_burningtimebuff.evt` 五组整数，尚无它与当期日服活动的映射。客户端普查未找到上游所列扩展协议身份；专用开启、资格、阶段对外投影和过期／重登表现为 `Unknown`。 | `CBurningFatigueEvent` 有启停、已用疲劳经验加成与跨阈值恢复。其编号、阈值及独立邮件分支只适用于该参照。旧 PVF 四组热时路径关键词未命中。 | 在 `Server/DfoServer` 与参考资料中仅定位 `BURNING_TIME_BUFF` 等枚举以及通用经验槽的其他用途。对照第三方 v3.3 也未定位专用配置、生效或发奖链路。 |
| 准点在线 | `ClientStatic` 定位 `NOTI 0x0329`、活动树 ID 79 和中国区 HUD；已定位按钮回调只打开说明。PVF 保留历史时间文案。目标渠道资格、实际奖项、触发时钟及结算方式仍为 `Unknown`。 | `Dispatcher_RequestOnTimeEventReward` 验证后登记账号、角色和领取索引；`Timer_Send_Ontime_Reward` 批处理队列及发奖。现有调用链无法将其与 A21 HUD 绑定。 | `Server/DfoServer` 和 `Docs` 未定位投影或结算，枚举有 `EVENT_ONTIME`。第三方 v3.3 `DfoServer.WebAdmin/OnlineRewardScheduler` 在排期采集仍在线的角色，`OnlineRewardRepository` 提交系统邮件；已错过的任务会跳过采集。这是运营定时邮件参照，未找到与 `0x0329` 的接线。 |

除周签到窗口外，前序在本仓协议样本、`ClientEvidence/index.md` 和归档 trace 中未找到四个专用活动可闭合玩家流程的 `WireCaptured` 或 `ClientVerified`。参照服的状态、邮件和持久化可以帮助设计探针。当前只可据这些证据确定对照条件；原生入口、资格和发奖以 A21 同版样本为准。[日服签到公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7426) · [Act21 更新公告](https://arad.nexon.co.jp/news/update_view.aspx?no=7822) · [日服分段热时公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7798)

#321 的周期泡点来自本服规则。70 的 dp 插件按在线时长发货币的逻辑可供参照；ServerS4A21 的 228 则按累计档主动领奖。#321 只使用钱包刷新和通用提示的现有协议。其会话计时、断线后重计和余额上限均按候选规则独立验收。[泡点候选](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/323)

## 本地验证

Windows SDK `10.0.302`，在独立工作树以 Release 复跑，宿主测试使用夹具的临时数据库和端口。TRX 位于 `%TEMP%/jp86-a21-activity-100-373c5147/`。

| 范围 | 结果 |
| --- | --- |
| 主线 `WeeklyAttendanceProtocolTests`，dev PVF | 9 通过，0 失败，0 跳过。 |
| 主线 `GmEventsHttpTests`、`ManagedEventBaselineTests`、`ManagedEventExtensionTests`，dev PVF | 19 通过，1 失败，0 跳过。失败断言固定使用旧归档的首周奖 `490003187`，dev 实际返回 `490003922`。失败在测试比较奖表时发生。 |
| 主线上述失败用例，upstream PVF | 1 通过，0 失败，0 跳过。同一测试使用旧奖表后继续通过首次发奖检查。 |
| #499 候选原验证 | 其任务记录显示 dev 同组宿主 20 通过，协议 9 通过，release 与 upstream 的真实奖表用例各 1 通过。本轮复跑范围为主线。 |

协议文档同步检查器的 `--self-test` 通过。本轮复核只提交本文，使用前序分支承接各自的协议与回归差额。A21 实机启动及正式服务和玩家数据操作留待另行安排。

## 接线与用户验收

周签到使用现有 `WeeklyAttendanceDomainService`、SQLite 进度、邮件投递和 `WeeklyAttendanceClientParticipant`。结算与主动领奖走已登记的玩法执行器。新活动取得规则后，复用托管活动声明负责排期与启停，由各自领域维护期次、资格、进度和领奖事实。用已证的账号、角色或精确会话口径设计去重键，同一写事务提交奖励与已领标记，随后用现有入场／刷新／回城锚点组帧。保留活动现有的登录兼容字段。各项按各自的开启条件与线序接入。[托管活动指南](../../ManagedEvents.md) · [周签到现行规则](../../WeeklyAttendanceEvents.md)

1. 获准测试后，按本轮验证基线或后续确认的主线构建，使用独立 Host、测试 SQLite、日志及空闲端口。用 ClientStore 创建 `trace` 客户端，服务端与客户端使用同版 PVF。记录构建 SHA、客户端与 PVF 哈希、渠道、时区、期次和日切点。
2. 先验 2208。后台配置覆盖多个业务周的有效期并启用。同账号准备两个角色，正常点活动日历进窗口。失败和非推荐图保持 0，四次有效推荐图逐次推进。用原生按钮签到，保留 `0x006C`、`0x042D`、`0x0441` 应答及邮件帧，在原角色实际领取附件并对账。复点、换角、重登和隔离 Host 重启后核对进度及资产。跨周先观察原窗口，再重新选角取快照。主线没有独立的周界在线推送。跨周计数、4／8／11 档、停用拒绝和新期复位分别保留证据。[主线验收清单](../event-weekly-attendance/Human-Test-List.md)
3. 按候选步骤单验 #321。设置较短周期，分别检查选角停留、世界内到点、连发两周期、换角／重登重新计时、显示和实际钱包增量，以及关闭开关后的结果。确认完整期次后再整合该分支。
4. #544 的 2370、旧日签和补签各取一组自然入口与领取数据。2370 可先用隔离上游对照，记录活动开启、达标自动发日奖及累计领取。旧日签采手动签到、工作日／周六和跨日，刻意漏一日再查补签条件及资产变化。#503 可先在隔离上游启用 228，分别对照普通与有可信网吧资格的账号。采开窗、首档门槛、满末档未领与已领、重登／跨日及首个周期领奖，区分打开窗口与普通回城的帧。
5. #509 优先找能正常开启当期规则的同版日服环境或归档。保留开放前、跨阶段、疲劳恢复、换图回城、重登和结束时的状态与帧。#513 可先在隔离会话做活动 79 与 `0x0329` 的仅显示对照，发奖资格仍需可信结算样本。分别保留到点前在线、边界后上线、选角停留、边界前退出和换线，记录资产交付及重试结果。
6. 按会话和时间戳关联方向、帧族、消息号、长度及操作，保留正常、拒绝、退出／断线、恢复和重复操作的资产前后值。取得 A21 真实结果后回写对应协议页、业务文档及验收清单。只有各项生产实现已在主线、原生流程已验收且记录已收口时，才按 completed 关闭 #100。
