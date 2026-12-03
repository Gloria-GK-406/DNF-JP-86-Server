# #513 准点在线奖励

[#513](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/513) 是
[#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 16 项。远端 Issue 开放，无评论或登记的前置依赖。
取证基线为 `origin/main@6352d39b21a419f3f3a3a1788d1590beac0ec2b0`，任务分支 `task/a21-activity-513`。
主线缺少这个活动的在线资格判定和奖励结算。任务分支提供可运行的准点系统邮件奖励。

## 首版玩法

- 部署配置 `OnTimeReward`，默认关闭。每日固定时间及 UTC 偏移可分别配置，默认 `16:00:00`、`+09:00`。
  运营可指定金币及一类当前 PVF 中的堆叠道具。启用后默认每期 10,000 金币，邮件保留 30 天。
- 玩家在排期时刻及之前已进入游戏世界，并在到点作业采样时仍持有有效的同一会话，即可自动收到邮件。
  城镇与副本均可参加。选角停留、离线、已撤销或隔离的会话、到点后上线均不计。
  同一账号只取会话登记中的当前角色。作业最多接受 30 秒的调度延迟，停服错过的期次不补发。
- 调度复用 `DailyTaskSchedule` 和玩法执行器。以计划的 UTC 时刻作持久化主键，快照收件人与邮件同事务结算。
  任何一封失败将整批回滚，既有调度器在窗口内重试。成功后的同一时刻重跑无资产写入，即使邮件已领或删除。
  重试会重新检查当前会话，仍使用原排期时刻作为入世界截止。修改时刻或 UTC 偏移可产生新的 UTC 期次。
- 玩家通过原生邮箱提示、列表和附件领取完成流程。候选不发送中国区 HUD `0x0329`。

2015 年 9 月日服周年公告记录了限时在线期间出现图标、主动点领奖和账号一次的活动；2015 年 6 月国服
七周年运营稿记录了到点在线、按账号获得资格并稍后指定角色领奖。候选采用固定时刻和账号资格，改走本服
原生邮箱自动投递。该组合是本服首版规则。[日服公告](https://arad.nexon.co.jp/news/update_view.aspx?no=6590)
· [国服运营稿](https://ol.gamersky.com/z/dnf/201506/607831.shtml)

## 三方证据

| 来源 | 已确认 | 适用边界 |
| --- | --- | --- |
| A21 `ClientStatic / Confirmed` | [NOTI `0x0329`](../../../protocol/game/server-to-client/NOTI-0x0329.md#a21-中国区准点活动-hud) 写入中国区准点活动对象。活动树 ID 79 是 HUD 更新的门槛。原生点击使用本地文本窗口。 | 日服 A21 保留了这条接收路径。是否能凭正常的日服活动配置显示、是否有另一路领取和如何发奖，仍待实帧。内部 HUD 类型 `0x03F0` 属于界面 ID。 |
| A21 PVF 内容 | dev 归档 SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`、上游客户端归档 SHA-256 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`。两者均有 `event/chn_eventontime.etc`，引用中国区 HUD 信息按钮资源，并携带下午 4 点的历史提示和开始提示。 | 该配置给出中国区展示内容。它没有服务端时区、当期排期、受益账号或结算道具映射。dev 的通用 `event/eventlist.etc`、`event/ingameeventlist.etc` 也未登记该活动。其他同名 XUI、动画和旧礼包无法建立与这条通知的触发关系。 |
| `70Reference` | `Research/1995chen-dnf` 提交 `504b4a3` 中 `other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。`Dispatcher_RequestOnTimeEventReward`（`0x0822458C`）检查频道、角色状态、活动和上次领取索引，再调用 `COnTimeEvent::insert_reward_user`（`0x081BB9DC`）。后者登记账号、角色和领取索引。`Timer_Send_Ontime_Reward::dispatch_sig`（`0x0863AA90`）调用 `process_send_reward_to_user`（`0x081BBD46`），处理队列、重新查在线角色并写奖励日志。该二进制另有奖励邮件函数 `0x084E1578`。 | 70 的参照流程包含请求、排队与发奖。符号和已复核的调用链无法将该流程对应到 A21 中国区通知。70 的账号索引和批处理行为只作版本对照。 |
| `UpstreamStatic` | 本机 `ServerS4A21@5ea893b`。检索 `Server/DfoServer`、`Docs` 中的准点名称、奖励通知和领取命令。`PacketTypesA21.cs` 与 `PacketTypes.cs` 只有 `EVENT_ONTIME` 等枚举，未找到对应的投影、资格或结算调用方。 | 上游有独立的网吧时间点数 `PcRoomTimePointService`，通知 `0x0232`，领取命令 `0x0279`。网吧分段累计不能解释 `0x0329`。旧单体 `E:/Project/86JP/Server/DfoServer` 搜到旧号 `0x02BF` 枚举。 |

对照上游列出的 `ONTIME_EVENT_REWARD_START`、`ONTIME_EVENT_REWARD_END` 和
`ONTIME_EVENT_REQUEST_REWARD` 后，在 A21 接收普查中未找到这些名称的已注册处理器。
上游枚举号只能提供搜索线索。类型号必须连方向和帧族一起核对。
检索范围包括 A21 协议知识库样本、`ClientEvidence/index.md`，以及 `ClientEvidence/traces` 下可检索的
日志和 JSONL。在现有记录中未找到可归属本活动的 `WireCaptured` 或 `ClientVerified` 证据。

## 玩家流程及剩余证据

| 环节 | 已定位 | 待验证 |
| --- | --- | --- |
| 入口 | 进入游戏世界后，公开活动身份和 `0x0329` 在客户端汇合到中国区 HUD。按钮回调显示本地说明。 | 日服默认资源下按钮是否实际可见，活动开始前是否存在，以及选角、城镇和地下城的显示差异。 |
| 资格 | ID 79 和通知字段决定本次客户端显示。 | 服务端以何时、何种在线状态和何种主体认定资格。须覆盖临界上线、选角未入世界、正常离开、断线、换频道和换角。 |
| 推进 | 通知中有 `Reward ?`、`When`、`Current`，客户端有分支比较。 | 开始、到时及结束的真实取值和帧序。需要实帧确认时钟单位、是否有提交资格或领取的操作。 |
| 完成与发奖 | HUD 按钮回调的复核路径只打开说明。 | 观察到期前后完整双向帧、奖励容器变化和持久记录，核定自动发放、主动领取或其他流程，以及同一期、重登与重启的去重行为。 |

## 服务端边界

首版使用部署排期、已选会话权威快照和原生邮件。启停在 Host 启动时读取，排期归此活动，收件人读自现有
会话 owner，邮件及附件归 Mailbox。SQLite 结构从 v63 迁移到 v64，新增一张空的期次账本。

[#321](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/321) 的前序本地交付
`task/a21-activity-321@1db1456980cc166bd82dc62735c22dfab601a12b` 在本基线尚未合入，
旧提交 `8ef4d3cb4` 位于 `task/online-time-reward-321`。这两份交付是入世界后每满固定时长增加钱包余额，
本候选的部署和执行独立于 #321。

## 本轮验证

- 对两个 b1 镜像及两套 A21 PVF 完成静态交叉复核。当前 dev PVF 将 `3037` 解析为可堆叠的无色小晶块。
- 隔离 Host 测试使用真实调度器、临时 SQLite、邮件投影和原生邮箱解码器。覆盖到点投递、
  邮箱提示、金币与晶块领取、重复领取拒绝、选角未入世界、退出、隔离及迟到的会话。
  另以 SQLite 触发器注入发信失败，核对整批邮件与期次账本回滚、重试成功、重启去重及超时跳过。
- Release 服务端 Unit 和活动 Host 测试、DbMigrate 全量回归通过。迁移测试核对旧库升级和原数据保留。
  A21 实机验收待安排。

## A21 隔离演练

1. 使用新建的 v64 临时库或已获授权的独立测试库副本。v63 副本先用
   [DbMigrate](../../DatabaseSchemaMigration.md#迁移工具tooldbmigrate) 升级。沿用已验证的隔离 A21 连接配置，
   给候选 Host 分配空闲端口、独立配置和日志，由 ClientStore 生成对应的 trace 客户端。
2. 在将要启动候选 Host 的 PowerShell 会话设置以下参数。示例以北京时间四分钟后触发，在启动前设置。

   ```powershell
   $onTimeRewardTest = [DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(8)).AddMinutes(4)
   $env:OnTimeReward__Enabled = 'true'
   $env:OnTimeReward__Time = $onTimeRewardTest.ToString('HH:mm:ss')
   $env:OnTimeReward__UtcOffsetMinutes = '480'
   $env:OnTimeReward__Gold = '10000'
   $env:OnTimeReward__ItemId = '3037'
   $env:OnTimeReward__ItemCount = '5'
   $onTimeRewardTest
   ```

3. A 账号到点前进城并留在线，B 只停在选角或在到点前退出。有第三账号时可在副本内在线做正对照。
   到点后才让 B 进城。预期 A 收到 `准点在线奖励`，B 无邮件。服务端日志 `On-time reward committed`
   的收件人数应等于有效在线账号数。
4. A 打开邮箱，领取 10,000 金币和 5 个无色小晶块，核对资产各增加一次。切到 A 的另一角色，
   检查未新增本期邮件。重登原角色并重启隔离 Host，确认邮件、附件状态和资产读回。
5. 验证停服错过期次时，设定另一未来时刻，保存配置后停服，过点再启动并登录。该期应无新增奖励。
   如界面与预期有差异，保留登录、到点及领取的双向帧，重点核对 `NOTI 0x0063`、`CMD 0x0060` 和 `CMD 0x005F`。

若随后安排原生中国区 HUD 对照，可在独立探针中先切换无详情活动身份 79，再发送
`01 01 00 01 00`，对照 `00 01 00 01 00`、`01 01 00 02 00`、`00 01 00 02 00`。
每组以相同会话前态采集画面和双向帧。该取证针对原生显示字段，候选的奖励交付通过邮箱验收。
