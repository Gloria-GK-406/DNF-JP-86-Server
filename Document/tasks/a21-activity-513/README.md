# #513 整点豪礼大派送取证归档

[#513](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/513) 是
[#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 16 项。

**处置为停止推进。** 已确认的国服版本由游戏内整点在线判定资格，再由官网活动专题完成领取和选区选角。按外部活动联动归档，停止本服实现。

## 历史玩家流程

以 2015 年国服七周年为例：

1. 6 月 20 日 16:00 在游戏内在线即可获得资格。资格按 QQ 账号认定，城镇、地下城、决斗场和活动服均可参加。
2. 领取开放后登录官网活动专题，在同一账号下选择大区和角色领取礼盒。同期报道公布的窗口为 6 月 22 日 16:00 至 7 月 16 日 06:00。整点资格也可用于专题页抽奖。
3. 到指定角色使用礼盒。同期礼盒内容包括 6000 欢乐代币券、升级、强化或武器奖励。6 月 28 日另有一轮同名活动，排期与奖品以各期公告为准。

同一周年庆的「在线好礼不间断」在游戏内分阶段发奖，由在线角色点击右下角图标后收邮件。2015 年日服周年公告也记录了另一种限时在线、游戏内主动点击领取的活动。两条流程分别按对应活动和版本使用。
[国服运营团队说明](https://ol.gamersky.com/z/dnf/201506/607831.shtml) ·
[同期规则与专题图文](https://dnf.17173.com/content/2015-06-19/20150619105018731_all.shtml) ·
[6 月 28 日后续期](https://www.9game.cn/news/436958.html) ·
[日服周年公告](https://arad.nexon.co.jp/news/update_view.aspx?no=6590)

## A21 客户端与 PVF

- **ClientStatic。** [NOTI `0x0329`](../../../protocol/game/server-to-client/NOTI-0x0329.md#a21-中国区准点活动-hud)
  进入中国区 HUD，检查活动树 ID `79`，按钮类型为 `0x03F0`。点击回调打开本地说明窗口 `0x0209`，没有直接构包或发包。
  到点提示有独立分支，两个时间字段的实际单位和线上状态更新时序仍未知。
- **ContentStatic。** dev PVF（SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`）
  和上游 A21 PVF（`8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`）的
  `event/chn_eventontime.etc` 均写有「整点豪礼大派送」，引用 `Information_button_cn.img` 帧 16、17、18，包含下午 4 点预告和活动开始提示。
  dev PVF 的 `stackable/event/chn_event_20150618_ontime/` 中，`10005527`、`10005528`、`10005823` 均为同名礼盒，`10005378` 为 6000 欢乐代币券礼盒。
  这些资产给出了当期展示和奖品配置，资格账本与后台领奖规则来自运营资料。
- **其他原生窗口。** 同一镜像路由表登记 `ontime ui event` → `0x045F`（VA `0x01411285–0x014112B5`）以及
  `daily ontime event window` → `0x0199`（VA `0x0140F9EB–0x0140FA1B`）。PVF 另含每日、连续整点窗口和跨年数字动画。
  这些入口各有独立调用，未找到它们与本次 `0x0329` 按钮或官网领奖的调用关联。
- **WireCaptured / ClientVerified。** 在协议样本、`ClientEvidence/index.md`、`ClientEvidence/traces` 和同期公开报道中，
  未找到能对照本活动原生 HUD、点击行为或发奖的正式服双向帧和操作画面。
  隔离 A21 客户端实机只确认过本地实验的通用活动日历及详情。隔离账本在 2026-12-10 的 21:04:14 与 21:18:48（UTC+08:00）
  分别给一位在线测试玩家写入一封奖励邮件，包含 10,000 金币与 5 个无色小晶块。这是本地自动发奖实验的证据。

## 服务端参照与退役范围

- **70Reference。** `Research/1995chen-dnf@504b4a3` 的
  `other/等级补丁/70/df_game_r`（SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`）
  中，`Dispatcher_RequestOnTimeEventReward`（`0x0822458C`）检查频道、角色、活动和领取索引，随后由
  `COnTimeEvent::insert_reward_user`（`0x081BB9DC`）登记账号、角色与领取索引。
  `Timer_Send_Ontime_Reward::dispatch_sig`（`0x0863AA90`）调用 `process_send_reward_to_user`（`0x081BBD46`）清理队列并发奖，
  另有发奖邮件函数 `0x084E1578`。这条请求和队列链适用于 70 参照。
- **上游参照。** 在 `ServerS4A21@5ea893b` 的 `Server/DfoServer`、`Docs` 查到 `EVENT_ONTIME` 等枚举，
  未找到对应入口、资格、领奖或结算实现。网吧点数另用 NOTI `0x0232` 和 CMD `0x0279`。旧单体
  `E:/Project/86JP/Server/DfoServer` 中有旧号 `0x02BF` 枚举，未找到 A21 对应调用。
- 本服已撤掉定时发邮件、专用配置、在线截止快照和账本写入。隔离日历与 HUD 探针不进入主线。
  历史数据库迁移保留期次表声明，既有账本和已投递邮件作为历史数据保留。
