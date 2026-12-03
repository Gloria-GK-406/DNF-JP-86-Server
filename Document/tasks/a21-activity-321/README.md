# #321 泡点交付与验收

## 范围与基线

[Issue #321](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/321) 要求部署配置、在世界内按会话计时、自动发点券／代币、余额封顶跳过、钱包刷新及可选提示。父级是 [#100](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100)，GitHub 未登记阻塞依赖。周签到、网吧在线点数 [#503](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/503)、准点在线奖励 [#513](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/513) 各自独立。

本地工作树基线 `ef6fb00eb` 已有精确会话、定时作业、账号钱包和通知投影。泡点候选来自 [草稿 PR #323](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/323) 的 `task/online-time-reward-321`，提交 `8ef4d3cb4`。草稿仍开放，正文明确记录待 A21 用户验收。复核远端 `main` 至 `6352d39b2`，仍无泡点实现。

## 三方证据

日服 2015 年 GW Honey Time 提供每日与整期累计，达标后在界面领取邮件道具。2016 年 12 月一期明确从接入游戏开始计时，以账号累计并支持换角延续。两期公告均附界面图。检索日服公告、同期报道和游玩记录，未找到 #321 这种逐会话固定周期自动加点券的日服记录。本候选采用 70 插件的周期发币思路和 Issue 规定的固定额度。[2015 年官方公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=6106) · [2016 年官方公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7800)

| 来源 | 观察与边界 |
| --- | --- |
| A21 ClientStatic | 原生的 PC 房在线点数有 [CMD 0x0279](../../../protocol/game/client-to-server/0x0279.md) 与 [NOTI 0x0232](../../../protocol/game/server-to-client/NOTI-0x0232.md)。[CMD 0x01ED](../../../protocol/game/client-to-server/0x01ED.md) 是另一个网吧时长奖励空请求。#321 的交互只复用 [NOTI 0x0035](../../../protocol/game/server-to-client/NOTI-0x0035.md) 钱包更新与 [NOTI 0x01F7](../../../protocol/game/server-to-client/NOTI-0x01F7.md) mode 0 弹窗。 |
| A21 PVF、抓包及实机 | 对 dev PVF `A97132DD…` 和参照客户端 PVF `8FA275A3…` 用 PvfProbe 核对，两份都带 `etc/pcroomtimepoint.etc` 和同名 UI 目录。`staytime`、`online_reward`、`onlinereward` 路径检索均为 0，未建立固定周期发货币的 PVF 入口。协议页已有 A21 公会红包的 0x0035 实机钱包显示及 0x01F7 mode 0 静态和真实 TCP 测试。以 `online.reward`、`泡点`、`pcroom` 检查 ClientEvidence 索引及本仓跟踪说明，未找到 #321 的真实客户端发奖抓包（WireCaptured，Unknown）和弹窗与钱包联动记录（ClientVerified，Unknown）。 |
| 70Reference | `Research/1995chen-dnf` `504b4a3721dea6eb151d3fd536549ba3edbcdeeb` 的 `plugin/70s2_dp_enhance/data.tgz` 中 `data/dp/df_game_r.js`。`enable_online_reward` 挂 `CUser::WorkPerFiveMin`，从角色登录时间计算已在线分钟数，调用钱包充值，额度为在线分钟数 × 3，再发送类型 6 系统消息。#321 的货币额度为固定配置，提示用 A21 mode 0。 |
| 上游 ServerS4A21 | `5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `Game/Events/PcRoomTimePoint/` 配合 `EventPcRoomTimePointHandler`。EVENT 228 从 PVF 加载每日四段与周期奖励，开局、分钟巡检和会话结束更新在线积累，走状态通知、查询与主动领奖，奖励经邮件发道具。检索 Game/Events、协议 handlers/builders 和运行装配，只找到这条原生点数路径与 ClockService 的在线/热时定时器线索，未找到固定周期直接打账号钱包的对应服务。 |

第三方 S4A21 v3.3 的 `DfoServer.WebAdmin/OnlineRewardScheduler.cs` 在任务预定时刻采集在线角色并发奖邮件，由 #513 取证。

## 实现方案

1. 开启部署开关后，选角并进入世界即开始计时，角色列表不计时。会话注册表记录单调时钟起点，活动服务按精确会话标识保留已结算周期。换角、重登、连接代数变化及停服都从零开始。城镇和副本共用世界会话。
2. 复用候选的分钟调度，在现有玩法执行器内为到期会话逐个开启工作单元。每轮最多结算一次，调度长期延迟时合并错过的周期。账号钱包负责余额上限，超过上限的币种跳过，另一币种仍可发放。周期水位在提交后推进，确认回滚时下一轮仍可重试。钱包和结果事实同一事务提交，无数据库结构变更。
3. 提交后向赚到奖励的精确会话投影 `AccountWalletChanged`，随后按配置发 mode 0。会话离开后跳过旧提示，已落库余额在下一次进入世界时可见。整个过程自动发生，无需活动按钮、领取包或通关。

配置位于 `OnlineTimeReward`。默认关闭，周期默认 5 分钟，可设 1–1,440 分钟。点券和代币每周期分别可设 0–1,000,000，开启时至少一项为正数。提示默认开启。上限沿用账号钱包的 `int.MaxValue`，发放会溢出的币种整笔跳过。

玩家进城或进入副本后保持在线即可。1 分钟巡检在到期后才尝试发奖，正常负载下可比配置周期晚至约 1 分钟。可在商城核对余额。出现暂时性事务失败时由调度重试，已经提交的周期保持一次入账。

## 自动验证

```yaml
kind: rks-verification
decision: manual_required
```

- `dotnet build Server/86JP.Server.slnx` 通过，0 警告、0 错误。 `dotnet test Server/86JP.Server.slnx --no-build --filter 'Category=Unit'` 通过，3,020 项。
- `OnlineTimeRewardTests` 的 12 项覆盖入场计时、选人不计时、重登、回滚、停顿、余额上限和配置。隔离 SQLite 用例经注册的定时 CMD 核对实际账号余额与发奖事件，重复调度未重复入账。
- `OnlineTimeRewardProtocolTests` 的 5 项覆盖真实出站队列中的钱包与可选提示顺序、旧会话不投给替换会话，以及提示所列币种。A21 实机界面和该活动原始线样本仍需按下方步骤核实。
- `OnlineTimeRewardTcpTests` 通过，耗时 2 分 23 秒。独立 Host 使用回环端口、临时 SQLite 和只读 dev PVF。账号经正常登录、建角、选角进入世界，真实调度连续两次发送 `0x0035 → 0x01F7 mode 0`。数据库余额为 20 点券、60 代币，停在选人界面的账号两类余额均为 0。这是 WireTest，客户端显示仍待下方的实机验收。

在仓库根目录复跑隔离 TCP 演练时，指定 dev PVF 并预留约 2–3 分钟。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/tests/Dfo.Server.Host.Tests/Dfo.Server.Host.Tests.csproj --filter 'FullyQualifiedName~OnlineTimeRewardTcpTests'
```

## A21 交接步骤

等待授权安排隔离测试服务。确认使用本任务工作树构建、与当前服务一致的 PVF、可验证的隔离数据库副本和独立端口，使用 ClientStore 的 trace 配置采集。测试余额上限时只使用隔离数据库中的专用测试账号。

1. 配置 `OnlineTimeReward__Enabled=true`、`OnlineTimeReward__IntervalMinutes=2`、`OnlineTimeReward__Cera=10`、`OnlineTimeReward__TokenCera=30`、`OnlineTimeReward__Notice=true`。记录商城基线余额，选人界面等满 3 分钟，应无发奖。
2. 进入城镇并记录时间。2 分钟前余额不变。首次到期后的下一轮分钟调度应增加点券 10、代币 30，先收到 `NOTI 0x0035`，再收到 `NOTI 0x01F7` mode 0 并看到提示。连续在线第二个完整周期应再增加同额。可在副本中跨到期点核对，副本完成不会额外发奖。
3. 在已过约 1 分钟时回到选人界面，换同账号另一角色或重新登录。原进度清空，进入世界重新等待完整周期。已发余额在重登后仍在，旧会话的提示不会出现在新会话。
4. 用一类货币近上限的隔离账号验溢出跳过，并重复两类都溢出的情形。仅记录实际发出币种。随后分别以 `Notice=false` 和 `Enabled=false` 启动隔离服，验证前者只刷新钱包，后者静默且不改余额。带未满周期关服再启动，新登录从零开始，已入账余额保留。
5. 记录测试构建 SHA、PVF、各次进世界和到期时刻、客户端钱包及弹窗观察、对应 trace 和数据库前后差额。用一轮出现的 `0x0035` 与 `0x01F7` 样本更新协议证据。
