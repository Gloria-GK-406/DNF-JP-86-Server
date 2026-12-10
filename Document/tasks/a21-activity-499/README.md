# A21 累计周签到通关、领奖和跨周验收

[#499](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/499) 仍开放，属于
[#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 04 项。GitHub 无前置阻塞。
工作树 `task/a21-activity-499` 从远端 `main@ef6fb00eb` 开出。原功能随
[#139](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/139) 合入，活动自登记改造随
[#553](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/553) 合入，两者已在同一主线。
复查的远端主线 `6352d39b2` 与本工作树基线在活动和副本结算代码上相同。

## 玩家流程与主线覆盖

管理员配置并启用活动 2208。玩家选角入场，在活动日历打开原生累计周签到窗口。有效期内成功结算符合
推荐等级的副本会推进当周计数。达标后在窗口签到，当前角色收到当周邮件奖励，达到累计阶段时同次发放相应奖励。
当周状态按账号共享，同一副本结算和当周签到各自去重。跨业务周后重新计算当周进度，保留本期累计次数和已签记录。
新期次单独启用，进度重新开始。规则及配置详见[累计周签到](../../WeeklyAttendanceEvents.md)。

`CurrentImplementation`。`DungeonClearSettlementDomainService` 使用结算前等级和副本实例 ID，
结算提交后 `GameSetPlayResultCommandHandler` 投影活动刷新。签到命令从选角会话取账号和收件角色。
`WeeklyAttendanceDomainService` 在同一写事务标记签到并使用既有邮件投递。
`SqliteWeeklyAttendancePersistence` 保存进度、已签序号和副本实例去重记录。跨周由现有业务日切配置决定，
默认周一北京时间 06:00。入场、符合条件的结算、领奖和活动变更会组帧。代码路径中没有每周周界专用的在线推送，
验收时分别观察挂机跨周的画面，以及重新选角或结算后的快照。

[#100 交付评论](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100#issuecomment-6022150192)
确认过日历和专用窗口展示。#553 的[协议代测第 8 项](../self-registering-activities/user-test.md#测试结果)
使用真实 Gate／Channel／Game TCP，记录了 4 次推荐图结算、签到成功、邮件、复领拒绝及新期次保留旧邮件。
它的输入来自测试代理。A21 客户端按钮的自然发包、邮件包裹领取、客户端重登同一账号和跨周显示仍待验。

## 三方证据

| 来源 | 能确认的行为和适用范围 |
| --- | --- |
| A21 `ClientStatic` | dev 与 upstream 的原始 `DNF.exe` 均为协议台账的 `1F8244D3…`。原始反汇编来自[客户端数据契约](../event-weekly-attendance/evidence/client-data-contract.md)登记的 b1，记录原生窗口 `0x1E1`、日历键 `total attendance check event/0/0`、`0x042D` 的窗口消费和按钮回调 `CMD 0x0441`。请求为 14 字节，响应为 4 字节，0 进入成功分支。 |
| A21 PVF | 本轮用 `PvfProbe` 读 dev `A97132DD…`、release `E1F3A25C…` 和 upstream `8FA275A3…`。客户端实际导入 `event/chn_event/chn_totalattendance.evt`。三份均为 12 次、普通目标 4、累计阶段 4/8/11，dev 与 release 首次周奖为 `490003922×1`，累计奖为 `490002022×1`、`10007577×1`、`10008748×1`。upstream 首次周奖为 `490003187×1`，累计奖为 `490003219×1`、`490003220×1`、`490003221×1`。同路径存在不同奖表，客户端与服务端须使用对应版本。 |
| A21 `WireCaptured`／`ClientVerified` | 检索了 `ClientEvidence` 台账和留存 trace、协议页及样本目录。历史窗口展示有验收记载，[SAO 排查](../../../protocol/game/server-to-client/NOTI-0x006C.md#2026-10-14-sao入口活动补证)也从运行中的 A21 活动树读到 2208。本轮未找到 A21 原生客户端完成达标、点击签到、实际领包裹或跨周的对应帧及界面证据。协议代测有服务端落线结果。 |
| `70Reference` | 台服 70 的 2013-07-04 PVF 有 `event/attendance.evt`，声明疲劳 30、独立活动表和邮件奖励。检索 `Research/1995chen-dnf` 的说明、SQL、插件源码及可读的 `other/等级补丁/99/df_game_r` 符号，见 `CAttendance::get_fatigue_condition`、`send_attend_reward_item`、`get_db_table_name`。PVF 文件表及二进制签到名称检索未发现 A21 的累计周签到对应项。现有 70 证据属于疲劳签到。 |
| 上游 ServerS4A21 | `5ea893b605` 的 `DungeonSettlementHandler.ApplySuitableDungeonAttendanceEvents` 用通用推荐通关统计推进快照，`TotalAttendanceService.CheckThisWeek` 按账号和业务周标记并发邮件，`EventTotalAttendanceHandler` 回 ACK 和状态。上游快照把展示计数封顶于目标值，使用固定周一 06:00 和跨活动共享的周统计，推荐资格包含次元副本例外。JP86 使用可配置日切和各活动期次自己的去重账本，按普通等级范围判定推荐资格。 |
| `Unknown` | `0x0441` 14 字节内部含义、非零失败码映射、bonus／第二目标 44 的操作和资格仍未知。当前范围是普通周签到和累计奖励。 |

## 可玩候选

2016 年同期国服“勇者之梦”报道有活动界面和周奖，并说明同一账号每周签到一次、同一天通关四次后手动领取。
同年的日服官方公告说明了推荐图、签到按钮和邮件发奖，活动采用日结。以“勇者之梦／勇士之梦”结合日期检索旧
腾讯公告及视频实录，取得了同期图文，尚无可核对的同版连续操作录像。
[新浪同期报道](https://games.sina.com.cn/yxbk/2016-10-21/doc-ifxwztru6791544.shtml?from=wap) ·
[17173 同期玩法](https://news.17173.com/z/dnf/content/10282016/171848942_all.shtml?_platform=PC) ·
[NEXON 日服同期出席公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7426)

JP86 候选沿用 ServerS4A21 的周累计口径。可跨日完成四次、每账号当周一次，从原生窗口手动签到，
使用该期有效的 PVF 奖表。12 次周奖及累计第 4／8／11 次奖励发到签到时的角色邮箱。跨周保留已签次数，
玩家重新选角或结算时取得新周状态。国服报道中的同日达标和礼盒期限只用于期次比较。补签仍待建立可靠的玩家入口和奖励条件。

本工作树让持久化计数在当期 PVF 目标处封顶，第五次成功结算仍完成普通副本奖励，周签到进度保持 `4/4`。
计数已满的副本实例仍记入去重表，避免同一实例跨周重报计数。历史大于目标的记录按目标投影，不改库里的旧值。
沿用既有活动登记、协议身份、奖励事务和邮件领取。实机按[接手步骤](user-test.md)执行。

## 本地验证

Windows .NET SDK 10.0.302，Release，使用宿主测试自己的 SQLite 和临时端口。测试时钟只替换测试进程内的服务。
基线 TCP 测试通过真实炽晶森林结算复现第五次推送为 5，候选通过同一演练。覆盖登录、日历项、进图、加载、
逐房击杀、过早结算拒绝、正常和重复结算、回城、第三次拒领、第四次达标、第五次保持 4、发送签到请求、
打开邮件并使用服务端返回的附件键领取到背包、重复领取拒绝、跨周重登入场及新周第一次计数。

| 验证 | 结果 |
| --- | --- |
| `Dfo.Server.Networking.Tests`，周签到、每日挑战和荣誉进度，dev PVF | 6 通过。周签到 TCP 专项使用 release PVF 复跑 1 项通过。 |
| `Dfo.Server.Host.Tests`，GM 活动 HTTP、托管活动基线、扩展及架构守护，dev PVF | 31 通过。覆盖真实归档奖励、周界、重复计数／领奖、重启、活动关闭和帧回归。 |
| `Dfo.Server.Host.Tests`，`Actual_A21_archive_delivers_declared_weekly_and_cumulative_rewards_across_week_resets`，release 和 upstream PVF | 各 1 通过。每份归档按自己的周奖和累计奖表核对邮件。 |
| `Dfo.Server.Protocol.Tests`，周签到和邮箱 | 21 通过。 |

在服务端仓库根目录复跑 TCP 演练。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/tests/Dfo.Server.Networking.Tests -c Release --filter 'FullyQualifiedName~WeeklyAttendanceCharacterizationTests'
```

原始结果保存在本机 `%TEMP%/jp86-a21-activity-499-30560f5f/`。测试中的客户端命令由夹具或协议代测发起。
待实机确认窗口按键、原生请求、领取包裹、客户端重登与跨周显示后，再更新协议验收记录及 Issue。
