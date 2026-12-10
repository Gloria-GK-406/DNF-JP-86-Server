# #321 在线泡点奖励

**状态：后续讨论后再实施。** 从 [#100 组合候选](../a21-activity-100/README.md) 移除周期自动发点券／代币的运行代码、部署配置及通知接线。旧配置不会重新启用活动；本次不回收此前已经到账的货币，也不需要数据库迁移。网吧点数 [#503](../a21-activity-503/README.md) 和准点邮件 [#513](../a21-activity-513/README.md) 不受影响。

[Issue #321](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/321) 的需求和旧候选保留供后续讨论；下文仅作前序证据，不是启用说明。

## 三方证据

日服 2015 年 GW Honey Time 提供每日与整期累计，达标后在界面领取邮件道具。2016 年 12 月一期明确从接入游戏开始计时，以账号累计并支持换角延续。两期公告均附界面图。检索日服公告、同期报道和游玩记录，未找到 #321 这种逐会话固定周期自动加点券的日服记录。旧草案以 70 插件的周期发币和 Issue 所述额度为参考。[2015 年官方公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=6106) · [2016 年官方公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7800)

| 来源 | 观察与边界 |
| --- | --- |
| A21 ClientStatic | 原生的 PC 房在线点数有 [CMD 0x0279](../../../protocol/game/client-to-server/0x0279.md) 与 [NOTI 0x0232](../../../protocol/game/server-to-client/NOTI-0x0232.md)。[CMD 0x01ED](../../../protocol/game/client-to-server/0x01ED.md) 是另一个网吧时长奖励空请求。#321 的旧草案曾复用 [NOTI 0x0035](../../../protocol/game/server-to-client/NOTI-0x0035.md) 钱包更新与 [NOTI 0x01F7](../../../protocol/game/server-to-client/NOTI-0x01F7.md) mode 0 弹窗。 |
| A21 PVF、抓包及实机 | 对 dev PVF `A97132DD…` 和参照客户端 PVF `8FA275A3…` 用 PvfProbe 核对，两份都带 `etc/pcroomtimepoint.etc` 和同名 UI 目录。`staytime`、`online_reward`、`onlinereward` 路径检索均为 0，未建立固定周期发货币的 PVF 入口。协议页已有 A21 公会红包的 0x0035 实机钱包显示及 0x01F7 mode 0 静态和真实 TCP 测试。以 `online.reward`、`泡点`、`pcroom` 检查 ClientEvidence 索引及本仓跟踪说明，未找到 #321 的真实客户端发奖抓包（WireCaptured，Unknown）和弹窗与钱包联动记录（ClientVerified，Unknown）。 |
| 70Reference | `Research/1995chen-dnf` `504b4a3721dea6eb151d3fd536549ba3edbcdeeb` 的 `plugin/70s2_dp_enhance/data.tgz` 中 `data/dp/df_game_r.js`。`enable_online_reward` 挂 `CUser::WorkPerFiveMin`，从角色登录时间计算已在线分钟数，调用钱包充值，额度为在线分钟数 × 3，再发送类型 6 系统消息。#321 的货币额度为固定配置，提示用 A21 mode 0。 |
| 上游 ServerS4A21 | `5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `Game/Events/PcRoomTimePoint/` 配合 `EventPcRoomTimePointHandler`。EVENT 228 从 PVF 加载每日四段与周期奖励，开局、分钟巡检和会话结束更新在线积累，走状态通知、查询与主动领奖，奖励经邮件发道具。检索 Game/Events、协议 handlers/builders 和运行装配，只找到这条原生点数路径与 ClockService 的在线/热时定时器线索，未找到固定周期直接打账号钱包的对应服务。 |

第三方 S4A21 v3.3 的 `DfoServer.WebAdmin/OnlineRewardScheduler.cs` 在任务预定时刻采集在线角色并发奖邮件，由 #513 取证。

## 重新实施前讨论

先确认是否需要定期赠送钱包货币，以及发放周期、额度、计时范围、上限和提示方式。旧草案由本地提交 `42d3b63af`、`1170f43cc` 保存；它不是现行功能，也未完成 A21 客户端验收。
