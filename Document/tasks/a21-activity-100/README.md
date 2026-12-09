# #100 签到、在线与热时组合候选

[#547 第 22 项](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547)在 `task/a21-activity-100` 组合六个前序候选。基线为远端 `main@6352d39b2`。主线经 [PR #139](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/139) 和 [PR #553](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/553) 已有周签到及托管活动框架。组合分支可用一个普通账号演练周签到、在线泡点及五段热时，另带每日签到、网吧点数与准点邮件。各项按原有开关独立启用。[父 Issue #100](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100)

## 候选规则

| 前序来源 | 入口、资格和完成方式 |
| --- | --- |
| [#499 周签到](../a21-activity-499/README.md) `8be98cf36` | GM 开启 2208。按账号、期次、业务周记推荐图成功结算，本期 dev PVF 的普通目标为 4 次并封顶。日历窗口手动签到，当前角色收当周邮件及适用的 4／8／11 次累计奖，一周一次。重登、换角共享进度。 |
| [#321 周期泡点](../a21-activity-321/README.md) `3878d9002` | 部署开关 `OnlineTimeReward` 默认关。精确会话进入世界后按周期自动发点券和代币，选角、离线不计时，换角、重登及重启重新计时。已入账余额持久化，同一周期重复调度不重复发。普通账号可参与。 |
| [#509 五段热时](../a21-activity-509/README.md) `00f4dd82c` | GM 开启 509。普通地下城入场及首访房间的实际疲劳扣点按角色、期次和疲劳日累计，默认 9／25／65／121／211。通关基础 EXP 加 20%／50%／75%／100%／100%，后两段各恢复 44／112，默认累计超过 390 结束收益。恢复随扣点事务入账，重登保留当日阶段。经验和疲劳效果使用原 PVF，属性 Buff 由隔离候选 PVF 支持，默认关。 |
| [#544 每日签到](../a21-activity-544/README.md) `3ddd315ed` | GM 开启 2370。Lv17 起，同账号每日两次推荐图后自动发日奖。最多累计 28 天，5／15／20 档由累计按钮按序领取。漏日后从下一个顺序日奖继续。 |
| [#503 网吧点数](../a21-activity-503/README.md) `3086d92e3` | GM 开启 228，账号须在 `PcRoomTimePoint:EligibleAccountIds`。世界内累计，离线不计且重登接续。现行 PVF 的日档为 30／60／120／180 分钟，满日末档计一个完成日。5／10／15／20 个完成日各解锁一档。日档及周期档主动领取到角色邮箱。 |
| [#513 准点邮件](../a21-activity-513/README.md) `1f5125bd6` | 部署开关 `OnTimeReward` 默认关，设置时刻、UTC 偏移和金币／堆叠道具。到点前已进世界、结算时仍在原有效会话的当前角色自动收邮件。最多等 30 秒作业延迟，错过期次不补发。每个计划 UTC 时刻只结算一次。 |

三种在线活动分别使用单调会话时长、按账号及游戏日累计的有效在线区间、以及按 UTC 期次和世界入场时刻筛选的资格。它们共用现有会话登记中的同一入世界时间和单独的单调计时采样。组合还为日签到和网吧点数分配不同的活动帧顺序，保持日历后依次投影周签到、日签到和网吧状态。PVF 配表验证沿用内容规则服务，业务进度和奖励入账仍各归所属活动。

补签留在 #544 的后续项。可复用 2370 的账号日账、阶段凭据、邮件和单一状态投影。后续在同一活动增加领取路径，由玩法规则确定目标日期、成本或次数，并按账号、期次和日期去重。历史周六双次单独跟踪。

## 资料及版本边界

- **A21 与日服资料。** 2016 年日签公告记录适正图达标后主动签到并发邮件。Act21 当期热时公告和公告转载给出五段疲劳、经验和恢复值。同日 Honey Time 有独立在线计时和奖表。当前 A21 归档保留 2370 日签、228 点数及热时资源。本服采用可读 PVF 奖表、现有钱包与邮箱，以及热时的通用疲劳／EXP／Buff 投影。候选的在线资格、排期与历史活动版本分别记录。现有历史实机覆盖周签到日历和窗口，其他组合客户端行为待实机。 [日签公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7426) · [周末热时](https://arad.nexon.co.jp/news/notice_view.aspx?no=7798) · [同期 Nexon 运营稿](https://www.4gamer.net/games/030/G003013/20161207072/) · [Honey Time](https://arad.nexon.co.jp/news/notice_view.aspx?no=7800)
- **70Reference。** `Research/1995chen-dnf@504b4a3` 的 fatigue attendance、网吧时长、`CBurningFatigueEvent` 和准点奖励队列，以及 70 dp 在线货币插件，提供旧版资格、分段处理和计时参照。奖励、窗口与期次以各自版本为准。
- **上游参照。** `ServerS4A21@5ea893b6` 的累计周签、2370 与 228 提供推荐图、主动／自动领奖及跨日语义对照。其热时和准点通知主要为枚举线索。第三方 v3.3 的在线收件人定时采样与系统邮件，提供准点发放方案的参照。前序任务文档保存各资料与协议的定位。

## 数据库与普通账号演练

1. 构建 GM 前端，再 Release 构建解决方案。新隔离库由 Host 直接创建为 **v88**。若使用已安排的旧库副本，离线运行 `dotnet run --project Tool/DbMigrate -- <隔离库绝对路径>`。沿用主线历史迁移至 v87，v87 到 v88 在一个事务中补齐四个候选的五张账本表，保留已有配置、签到、领档、热时、疲劳和邮件记录。[迁移规则](../../DatabaseSchemaMigration.md)
2. 使用独立配置、日志和端口启动本构建。设置 `Database__Path`、`PVF_ARCHIVE_PATH`、`LauncherAuth__ListenUrl`、`GmWeb__ListenUrl`、`Networking__ChannelPort` 和 `Networking__GamePorts__0`、`__1`、`__2`，确认对外宣告端口与隔离监听一致。开启 `LauncherAuth__Enabled`、`GmWeb__Enabled`、`Networking__Enabled`，注入测试 GateToken 和 GM 凭据。使用 dev PVF 并保持热时属性 Buff 关闭。在 ClientStore 目录运行 `python -m clientstore client new --channel dev --profile trace --server <隔离启动器地址>`。隔离服设置 `OnlineTimeReward__Enabled=true`、`OnlineTimeReward__IntervalMinutes=2`、`OnlineTimeReward__Cera=10`、`OnlineTimeReward__TokenCera=30`、`OnlineTimeReward__Notice=true`。[构建与运行](../../BuildAndTest.md) · [登录配置](../../GateApi.md) · [GM 管理员](../../gm-web-admin.md)
3. 在 GM 活动管理分别配置并启用 2208 和 509。周签到窗口跨多个业务周。热时先用阈值 `1,2,3,4,8`、恢复 `0,0,0,2,4`、消费上限 `12` 快速演练，经验保持默认。保留一组窗口外的疲劳和通关经验作为基线。新增活动各自默认关闭，第一轮只需这两个 GM 活动和泡点。
4. 用普通账号选角进城，进入客户端标记为推荐、服务端也认定适正的普通地下城。入场及首访房间推进实际疲劳，重走同一房间应保持计数。观察第四和第五段仅各回一次疲劳，同评级通关对照燃烧 EXP。等待进入世界后的一个完整泡点周期和下一轮调度，钱包应自动增加 10 点券和 30 代币，出现提示。记录 `0x0023`、`0x0024`、`0x0035`、`0x01F7`。
5. 完成四次有效推荐图。活动日历打开 2208，未达标时尝试领取，达标后用原生按钮签到。在邮箱领取并核对实物，复点只保留一份奖。确认热时跨截止后失效，周签到仍有效。用同账号换角和重登对照，周签共享、热时按角色保留同日进度、已到账钱包保留且泡点周期重计。自然跨业务周时观察窗口，再重新选角核对当周清零及累计保留。补足 4／8／11 档、停用和新期测试。[周签到实机清单](../a21-activity-499/user-test.md)
6. 组合验证通过后，再单独启用 2370、228 和准点投递，按各自清单核对日切、领档、资格、退出、重复与新期。全开对照时允许一次推荐图同时推进符合资格的日签和周签，邮件、计数及开关独立。补签、各期原生入口与实机结果收口后再处理 #100 的关闭。

## 初版组合自动验证（变基前）

组合宿主测试使用临时 SQLite 和可控时钟，驱动真实 GM HTTP、疲劳写事务、通关与签到 CMD、邮件领取和在线调度。另检查选角批次中日历、周签到、日签到和网吧状态的相对顺序。日志和 TRX 位于 `%TEMP%/jp86-a21-combo-100-tests/`。

- Release 解决方案构建通过，0 警告、0 错误。完整 `Category=Unit` 3028 项通过。GM Web 202 项通过，生产构建完成。
- 活动 Host 专项 32 项通过，含同一 Host 的三项组合、三组签到及网吧状态的选角线序、两轮真实 TCP 泡点、准点邮件和重复领取检查。
- 迁移工具 94 项通过，包含从主线 v63 和四种单项 v64 到 v65 的结构、进度和保留数据检查。周签到 TCP 通关、领奖、复领拒绝专项及真实 dev PVF 网吧配表专项各 1 项通过。

```powershell
dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --filter 'FullyQualifiedName~ActivityCombinationTests|FullyQualifiedName~PcRoomTimePointFlowTests'
dotnet test Tool/DbMigrate.Tests -c Release
```

## 2026-12-09 变基和 1123 隔离验收

- 基线 `b6e6574a4`，新结构 v88。周／日签到、网吧点数奖励走主线 `GrantByMailAsync`，保留各活动的领取事务与去重。活动入口为日历、活动栏、钱包和邮箱，无新增城镇 NPC 点位。活动投影顺序已协调主线新增活动。
- Release 构建成功，活动宿主专项 26 项、迁移专项 61 项、SQLite 结构检查 4 项通过。GM 前端生产构建完成。
- 隔离库取自此前 1123 验收库的 SQLite backup API 副本，v83 → v88，`quick_check=ok`。账号及角色均为 1123，角色 Lv86。独立客户端 `E:/Project/DNF/isolated-labs/a21-100/Client-100`，dev trace，ClientStore 校验通过。
- 启动入口 `artifacts/a21-activity-100/live/Open-1123.bat`，GM `http://127.0.0.1:56081`，四个端口 56001、56011、56080、56081 均绑定回环。2208、2370、228、509 已启用。泡点每两分钟 10 点券及 30 代币；228 测试账号 ID 4 已加入资格列表。热时阈值 1/2/3/4/8，恢复 0/0/0/2/4，上限 12，属性 Buff 关闭。准点邮件另行安排时间窗口验收。
- 首轮用 1123 进入世界，打开活动日历并做四次推荐图，核对每日／周签到、疲劳恢复、通关经验及钱包到账。实机由用户操作。
