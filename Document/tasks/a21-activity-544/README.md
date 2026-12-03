# #544 每日签到、累计天数与补签

[任务 #544](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/544) ·
[顺序 #547 第 13 项](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) ·
[父范围 #100](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100)

基线为 `origin/main@6352d39b21a419f3f3a3a1788d1590beac0ec2b0`，工作树 `task/a21-activity-544`。
#544 保持开放。现行档案和客户端有「随时出席」活动 2370 的奖励和窗口。将它用于本服仍需确认原生入口可达、
有效期开关与客户端刷新顺序。日服历史日签的活动键、奖表和补签依据仍缺。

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
  活动栏图标在当前 JP86 通道何时出现、初始化窗口和状态帧的先后仍为 **Unknown**。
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

## 主线与接续条件

- 主线已包含周签到初始提交 `601de8088` 及 [PR #139](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/139)。
  [#499](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/499) 的 `task/a21-activity-499@15928c28d`
  是独立的周签到现行 PVF 回归与人工清单，检查时尚未进入主线。#544 没有依赖该提交。
- 当前主线缺日签到专属活动声明、账号跨日进度、状态投影和领奖路径。核对本地分支、远端候选、PR 与 Git 历史
  后，未定位 #544 的可复用服务端候选。主线 [托管活动](../../ManagedEvents.md) 和推荐图、事务邮件边界可复用。
- 若要接入 2370，先取得活动启停、正常开关窗、当日达标和累计领奖样本，再确认本服启用的是这套玩法。
  届时按账号和期次隔离累计进度，以业务日去重当日奖励，用稳定的副本结算来源去重计数，以阶段去重累计奖。
  将领奖记录与事务邮件一并提交，依据采样结果用托管活动参与者投影专属状态。日服旧日签需要自己的入口、
  奖表和日切证据。补签需单独取得漏签后的可用入口、资格、成本或次数、目标日期及奖品规则。
- 本工作树交付协议证据与 [实机步骤](user-test.md)。PvfProbe Release 构建、双档案及 70 只读校验，
  周签到协议 9 项和隔离宿主 4 项测试通过。宿主测试覆盖事务回滚、同周去重与恢复、跨周累计、实际 PVF 下的
  解码至邮件/状态刷新。这些通过项属于 2208 现有能力。
