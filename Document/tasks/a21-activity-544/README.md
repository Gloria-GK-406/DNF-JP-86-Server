# #544 每日签到、累计天数与补签

[任务 #544](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/544) ·
[顺序 #547 第 13 项](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) ·
[父范围 #100](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100)

基线为 `origin/main@6352d39b21a419f3f3a3a1788d1590beac0ec2b0`，工作树 `task/a21-activity-544`。
#544 保持开放。本期交付活动 2370「每日签到得好礼」的可玩候选（协议资料中也称「随时出席」）。默认关闭，由 GM 配置独立期次和有效期。
推荐图达标后自动发日奖，累计档从原生按钮逐档领取。原生图标、实际窗口刷新、日服旧日签和补签
留待实机或后续范围。

## 首版规则

- 以账号和期次保存进度。Lv17 起，普通非练习副本按现有推荐等级判定，成功结算两次后向达标角色
  发日奖。以服务端业务日及稳定的副本结算 ID 去重，默认北京时间 06:00 日切。累计日数跨日保留，
  最多 28 天，漏日后继续领取下一个顺序日奖。
- 以 dev PVF 的日奖以及 5、15、20 天累计奖为准。点击累计领奖时由服务端选择最早可领档，
  给当前选中角色发邮件。同账号换角共用进度和领档记录。日奖或累计邮件创建失败时，整笔奖励事务可重试。
- 启用时校验奖励并冻结期次奖表。停用和到期均拒绝推进及领取，新期次独立记账。
  国服同期报道可旁证两次推荐图、Lv17 和日切。报道有最终档为 25 次的版本，本期使用 dev PVF 的 20 天。
  [2016 年 8 月玩法报道](https://www.962.net/wz/156436.html) · [同期更新说明转载](https://read01.com/AnzMM3.html)
- 2016-11-17 至 2016-12-15 的国服「每日签到得好礼」界面与同期报道均给出每日两次推荐图和 5、15、20 档，原期还有周日额外签到一次。本分支仍按业务日最多签到一次；玩家说明只写当前生效规则，不引用旧期日期或奖品。[2016 年 11 月玩法报道](https://www.9game.cn/news/1366574.html)

## 玩家流程和版本

| 版本 | 入口、资格与推进 | 完成与发奖 | 补签 |
|---|---|---|---|
| 2016 日服两期出席活动，历史官方公告 | 活动图标进窗口，通关适正地下城后才可手动签到。按账号，每日 06:00 日本时间重置当天资格，周六可签到两次。活动有排除的适正图 | 点出席，按签到次数领取顺序奖励，发到角色邮箱，保管 15 天。两期奖表有差异 | 公告所述周六双次有明确的周六条件。公告未描述补录漏签日期的入口、费用或限制 |
| 国服「随时出席」活动 2370，A21 ClientStatic、ContentStatic 与 UpstreamReference | A21 活动栏候选回调打开 `0x01FD`。上游登录投影，开启后按账号统计推荐图，默认目标 2，按北京时间 06:00 划分业务日 | 上游达标自动记日签并发日奖。跨日继续累计，最多 28 次，到 5、15、20 天后可点累计领奖，从最早未领取的可领奖档发邮件 | PVF 及上游这套实现均未给出补签规则 |
| 累计周签到 2208，CurrentImplementation | 活动日历打开专属窗口，以业务周和账号统计推荐图，达标点击签到 | 发当周奖及适用累计档邮件，账号跨角色共用当周状态，同周重复领取受保护 | A21 有第二目标和额外状态显示，开启条件与请求语义仍为 Unknown |

日服公告的两期分别始于 2016-07-20 和 2016-08-17，终点分别为 2016-08-17 和 2016-09-14 的
06:00 JST。公告可确认历史操作顺序。未取得可把这两期绑定到当前 A21 客户端窗口的公告、配置和帧组合。
[日服官方出席活动](https://arad.nexon.co.jp/news/notice_view.aspx?no=7426)

## 三方证据

### 现行 A21

- **ClientStatic**。归档 `ClientEvidence/dumps/dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`
  的 SHA-256 为 `9377c89c378751dd49d8b34de71281b0885e3bea6b2b00ba7859e30d9c2c0584`。
  RVA `0x000E6626–0x000E662E` 注册窗口 `0x01FD`，构造函数使用 `0x03069E10`（VA）
  解密出的 `UI/Event/chn_event_2016/160825_daily_attendance/EventDailyAttendanceWindow.xui`。
  RVA `0x00F9AED2` 给活动栏按钮 `0x0467` 登记切换窗口回调 VA `0x0138DAD0`。
  RVA `0x00F9E398–0x00F9E459` 检查活动栏控件、场景和窗口提示位，之后才走提示更新。
  `0x006C` 扩展表在 RVA `0x010177A3–0x010177B0` 读活动 ID 与首参数，`0x010180C8–0x010180FE`
  将 2370 的首参数传入 `0x01FD` 窗口。活动栏图标在当前 JP86 通道何时出现、初始化窗口和状态帧
  的先后仍待实机。
- **ClientStatic**。活动 2370 有独立的 [状态接收](../../../protocol/game/server-to-client/NOTI-0x049D.md#a21-随时出席活动-2370)
  和 [累计领奖](../../../protocol/game/client-to-server/0x04E9.md#a21-随时出席累计领奖)。
  [旧 NOTI 0x03A4](../../../protocol/game/server-to-client/NOTI-0x03A4.md#a21-签到窗口) 与
  [旧 CMD 0x03C2](../../../protocol/game/client-to-server/0x03C2.md#a21-签到窗口) 共用窗口 `0x01B1`。
  [CMD 0x03D1](../../../protocol/game/client-to-server/0x03D1.md) 另有 18B 构包，其活动归属也待样本。
- **ContentStatic**。dev `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2` 和
  upstream 客户端 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`
  均有上述 XUI 和 `event/chn_event/chn_dailyattendanceanytimeevent.evt`。两份 EVT 都有日奖索引 0–27，
  每七个奖位循环一次。累计 5、15、20 天分别对应物品 490003353、490003354、490003355，各 1 个。
  dev 的十个独立奖励 ID 均能在 `stackable/stackable.lst` 定位。该 EVT 只列奖项，没有推荐图目标、
  日切、周六或补签参数。dev 同时保留 `event/attendance.evt`（疲劳签到）、
  `event/chn_event/chn_attendanceevent.evt`（时长与累计奖）及多份周签到脚本，各自规则独立。
- **WireCaptured / ClientVerified**。查了协议样本索引、分批台账、`ClientEvidence/index.md` 和归档
  traces 的文本日志，未定位到能绑定上述日签到窗口的正常入口、领奖和跨日对照样本。既有 2208
  日历与窗口展示记录只支持周签到。 [#100 交付评论](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100#issuecomment-6022150192)

### 台服 70

**70Reference**。使用 `Research/tw70-pvf-archive/Script.20130704.pvf` 和 `Research/1995chen-dnf`。
2013-07-04 PVF 的 `event/attendance.evt` 声明 `event_1202_fatigue_attendance`、疲劳 30 及邮件奖表，
而 dev 同名脚本声明疲劳 10 和第 7 天阶段奖。70 服务端
`build/dnf_data/home/template/init/df_game_r`（SHA-256
`dd0ae672b1dce3ff9c6c403beaec71b3ef666b14deb567d4cab0da99d8711f9e`）
的 `Dispatcher_FatigueAttendance::process`（`0x081DAFFA`）调用账号活动历史与本地／数据库疲劳计数，
并写入活动历史。初始化包的 `taiwan_game_event.sql` 中疲劳签到以 `occ_day,m_id` 为主键。
另有 `AttendanceEvent` 符号和 `event_attendance_check_info` 的 base/bonus 日期及计数列。
在该二进制活动符号、初始化 SQL、仓库脚本及 70 PVF 文件表内未定位能与 2370 或日服公告相绑定的
入口和奖表。旧 base/bonus 列的玩家触发条件仍为 **Unknown**。

### ServerS4A21

**UpstreamReference**。本地参照为 `5ea893b6056426d3e0167963d229a2a7efb7376c`。
`Game/Events/DailyAttendanceAnytime` 可读到活动 2370 的 PVF 配置、账号与日期进度、
达标自动邮件以及累计奖的一次性授权。`DungeonSettlementHandler.ApplySuitableDungeonAttendanceEvents`
先核对当前副本与角色等级适正，再传入账号每日统计；`CharacterSessionLifecycleCoordinator` 负责选角推送。
上游活动默认关闭，日历 `link_key` 留空，无法从该项推出日服日历的点击语法。
其状态编码、累计请求及邮箱顺序可作为验证假设。检索上游 `Network` 的路由、构包器及活动目录，
`0x03A4` 和 `0x03C2` 的签到身份只定位到枚举，`0x04E9` 有实路由。未找到上游的日服手动签到和补签实现。
[上游活动实现](https://gitgud.io/rewio/ServerS4A21/-/tree/5ea893b6056426d3e0167963d229a2a7efb7376c/Server/DfoServer/Game/Events/DailyAttendanceAnytime) ·
[上游累计领奖处理](https://gitgud.io/rewio/ServerS4A21/-/blob/5ea893b6056426d3e0167963d229a2a7efb7376c/Server/DfoServer/Network/Handlers/EventDailyAttendanceAnytimeHandler.cs)

## 实现与基线

- 主线已包含周签到初始提交 `601de8088` 及 [PR #139](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/139)。
  [#499](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/499) 的 `task/a21-activity-499@15928c28d`
  是独立的周签到现行 PVF 回归与人工清单，检查时尚未进入主线。#544 没有依赖该提交。
- 此分支在 [托管活动](../../ManagedEvents.md) 里注册 2370，沿用 GM 活动开关、配置有效期和新期次。
  新活动在 `0x006C` 附带推荐图目标，在选角、通关后、回城和相关活动刷新时投影 `0x049D`。
  `0x04E9` 接受 A21 的 14B 请求并回复兼容空 ACK。领奖由服务端的账号期次状态决定。
- 副本结算使用已确认通关的参与者、结算前等级和固定副本 ID。现有 `DungeonRecommendation`
  读取 PVF 推荐等级区间，缺区间时用最低与基准等级各放宽五级。日奖和累计奖经已有系统邮件发给
  达标或点击时的角色，沿用游戏现有邮件领取流程。
- [数据库 v64](../../DatabaseSchemaMigration.md) 增加业务日进度表和累计领奖凭据。日奖与日记录、
  累计奖与领取凭据分别同事务提交。已有进度的期次可停用和恢复，改期需新建期次。
- [隔离演练与实机步骤](user-test.md) 覆盖普通副本结算、账号日切、累计档、重复提交、邮件回滚和领取。
  正式期次及奖表启用由运营决定，原生图标仍待实机观察。日服手签与补签需要独立范围。
