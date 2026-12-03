# A21 原生网吧在线点数取证与验收

适用 [#503](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/503)，即 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 14 项。核对基线为远端 `main` 与任务分支起点 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。

## 当前覆盖

`CurrentImplementation`。主线有 [托管活动日历与投影](../../ManagedEvents.md)、[账号进度与奖励交付的周签到实例](../../../Server/src/Dfo.Server.Application/Events/Features/WeeklyAttendance/WeeklyAttendanceDomainService.cs)、游戏日规则和选角兼容状态。活动 228 无声明、进度表、日内或周期领奖处理器，也没有 `NOTI 0x0232` 编码器。`NOTI 0x0279` 是镜像地下城配额。同号的 `CMD 0x0279` 属于本活动。

[#100](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100) 是父范围。GitHub 时间线只有 #547 的交叉引用，未找到本项候选分支、PR 或阻塞依赖。[#321](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/321) 的远端候选 `task/online-time-reward-321@8ef4d3cb4` 及本地整合 `task/a21-activity-321@1db145698` 都未合入基线。两者按会话周期自动发钱包货币，换角或重登重新计时。本项需要活动内进度恢复和主动领奖，可独立推进。

## 三方证据

### A21 客户端与现行内容

- `ClientStatic / Confirmed`。活动状态查询和领奖的构包点引用活动 `228`。专用窗口操作的静态线索为窗口 ID `0x2F9`。查询 `00 FF`、日内领奖 `01/02/04/08 FF`、周期领奖 `10 00` 至 `10 04` 的构包证据见 [CMD 0x0279](../../../protocol/game/client-to-server/0x0279.md#a21-静态复核)。`10 04` 是独立的第五个周期构包点，当前内容只有四档。现行 JP 环境中该按钮是否可达、用于哪个变体仍为 `Unknown`。
- `ClientStatic / Confirmed`。客户端从 `NOTI 0x0232` 读取秒数、周期计数和两个档位掩码相关字段。秒数乘 1000 后与逐档累加的阈值比较。周期计数与累加后的周期阈值比较。第五个字段的低位控制周期档状态。偏移及未识别字段见 [NOTI 0x0232](../../../protocol/game/server-to-client/NOTI-0x0232.md#a21-静态复核)。
- `ContentStatic / Confirmed`。`content:0.3.3-dev.1`（`A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`）、`content:0.3.2`（`E1F3A25C93502708D499283CF7A6B8840EDB39C354CEB09CCB9E1133F3C123F2`）和 `content:upstream-ref`（`8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`）内的 `etc/pcroomtimepoint.etc` 内容一致。`[daily reward autoget]` 为 `false`，日内档的增量为 `30+30+60+60` 分钟，累计阈值为 `30/60/120/180` 分钟。周期四行各增加 5，累计阈值为 `5/10/15/20` 个计数单位。dev 的八个奖励 ID 均可从 `stackable/stackable.lst` 解析至 `chn_*.stk`，窗口同样指向 `PCRoomTimePointRewardItemInfoWindow_Chn.xui`。这直接确认资源族和客户端阈值，JP A21 的开放期及计数单位来源仍需实机确认。
- `WireCaptured`、`ClientVerified` 未取得本项样本。核对了协议页的样本引用、仓内 `protocol/patterns/data/traces`、`ClientEvidence/traces` 及 ServerS4A21 的 `_reference-backup-20260826` 文本日志，未找到可绑定位于活动 228 的成功或拒绝样本。需要含方向、消息族、body 长度及时间的帧记录，才能裁决普通回城与活动开窗的差异。`CMD 0x01ED` 和 `NOTI 0x01A8` 属于旧式时长奖励线索。

### 70 服务端

`70Reference`。使用 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。`Dispatcher_PcRoomPlayTimeReward::read`（ELF VA `0x081E4F52`）不读 body，`send`（`0x081E5020`）用 `CMD 0x01ED`。`verifyUserPcRoomPlayEvent`（`0x08110A38`）检查活动、premium 枚举 12 和领取次数上限。`processEventPcRoomPlayTime`（`0x0811089C`）检查累计、增加领取次数、重置时长并经 `DB_SavePcRoomPlayTimeEvent` 按账号保存。`CUser::sendNotiPcRoomPlayTime`（`0x0868F83C`）以 `NOTI 0x01A8` 发送一个 u32 时长。台服 70 `Script.20130704.pvf` 的旧档案读取器能枚举到 `ui/event/pcbangbenefitplaytime/pcbangplaytime.ui`，未找到 `pcroomtimepoint` 同名路径。旧版资格及奖励机制不能直接用于 A21 活动 228。

### ServerS4A21

`UpstreamReference`。参考检出 `5ea893b6056426d3e0167963d229a2a7efb7376c`，活动加入于 [8b349e1](https://gitgud.io/rewio/ServerS4A21/-/commit/8b349e1cca75cfa6e75599263bd972db6667cf60)。`PcRoomTimePointRepository` 初始化默认关闭的 EVENT 228，日历详情的 `link_key` 为空。`PcRoomTimePointService` 从选中角色会话起累计，按账号合并在线区间，结束时入账并排除离线间隔。日切用 UTC+8 06:00，日内以账号、期次和游戏日保存时长与已领位，单日满 180 分钟只记一次周期完成。周期 5/10/15/20 次分别解锁一档。主动领奖在同一事务内发角色系统邮件并更新领奖状态。此路径以活动启用和活动角色为门槛，源码未要求网吧权益。

活动 `GameProtocolHandler` 将 `CMD 0x0279` 路由到 `EventPcRoomTimePointHandler`，读取前两字节并接受尾部填充。所发 17 字节 `NOTI 0x0232` 见协议页。其 6 字节零 ACK 与旧 `TownHandler` 注释保留的回城兼容形状相同，现行 A21 扫描未见同号 CMD handler。上游只接受 `10 00` 至 `10 03`。前述两点直接影响接线，需要真实会话证据。

## 恢复边界与接线方案

现有资料可确定活动编号、状态读取、查询与领奖请求形状及当前静态阈值。正式开放还取决于 JP A21 原生入口和资格、周期完成事件、回包路径与实际奖励交付。任务分支补入这些已确认的协议证据。现有主线缺本项运行时代码，且本轮尚无证据决定哪些玩家应得到这批奖励。

取得取证结果后，接线可由 `Events/Features` 下的专属托管活动声明承接启停、排期及期次。配置读取用现有 PVF 内容边界，在启用时校验档数、奖励条目及当前选择的规则。活动服务按已确认口径记录参与资格、有效会话区间与日内／周期领取状态，日切沿用 `IDailyResetRuleService`。如实机支持按账号累计，以账号、活动期次和游戏日为日内键，以账号、期次和档位防重复周期领奖。

协议层复用 `IManagedEventClientParticipant` 的选角／刷新锚点。领奖由独立 CMD 经玩法执行器核查会话、期次、资格和档位，在一次可写工作单元中提交领奖水位与已验证的奖励交付，提交后才登记客户端刷新。预期使用现有物品交付领域服务，是否指定邮件以实机证据裁定。旧库只增加该活动所属数据，已有 `pc_room_state` 保留其登录兼容语义。

## 用户接手取证

1. 获准开启隔离实机窗口后，使用 ClientStore 的 A21 `trace` 客户端和独立参照测试服、临时数据库及空闲端口。记录客户端、PVF、ServerS4A21 提交与配置。先采同一普通账号在活动关闭时的选角、城镇回归、窗口入口扫描和退出。全程只保留与协议有关的帧与结果。
2. 隔离参照服只打开 EVENT 228，保留同一客户端和 PVF。先用普通账号走选角、站城、活动日历和原生活动图标，再用有可信网吧资格的测试账号重复。记录按钮显示、可点状态、开窗位置，以及 `NOTI 0x006C` 内 228、`CMD 0x0279`、`NOTI 0x0232` 与回城的序列。若活动日历没有可点入口，记录入口缺失和两组资格，不用强行开窗当作正常路径。若只有参照服能启动入口，记录为受控兼容证据，JP 正常入口仍待查。
3. 在确认可达的入口下，对照首档前与首档刚达标。抓开窗查询、点击前后状态及首档领取，检查实际发往邮件还是背包、领取状态与重复点击。区分正常回城是否也发 `0x0279`。对第 5 个周期构包点只记录界面能否自然触发和对应资源。补齐偏移 `+9` 的变化，并用同一动作比对 `0x0279` 是否收到可被客户端消费的 CMD 回包。
4. 用同账号换角、断线、离线和重登对照累计及日内已领状态，再跨游戏日记录日内进度重置、周期进度保留和期次换档。比较满最后一档而不领与满档后领取两种情况，查明何时增加一次周期计数。首个周期档就绪后领取并重复点击，核对状态及资产只变化一次。
5. 生产实现后，用受控时钟和隔离 SQLite 覆盖提前领取、重复/并发领取、交付失败回滚、跨日与换期、多人会话重叠及断线恢复。随后按前述自然入口再做 A21 端到端验收，分别保存 `WireCaptured` 与 `ClientVerified`。

## 本轮检查

- `Tool/PvfProbe` 构建通过，逐份核对三个 PVF 的哈希与活动脚本，并解析 dev 的八个奖励条目。旧版台服 PVF 用其专用旧档案读取器验证。
- 以同一 A21 内存镜像的 Capstone 反汇编断言复核 11 处 `0x0279` 构包、两处活动 228 检查和 `0x0232` 的五次读取，以 `llvm-objdump` 复核 70 的资格、保存和应答。
- ServerS4A21 由所列提交源码在临时输出目录构建成功。`--selftest-a21-pcroom-timepoint-event` 29 项通过，使用参照 PVF 和临时 SQLite，覆盖配表、线形、迁移、阶段、跨登录恢复和重复领奖。该结果验证参照服务端。主线未运行本项玩家路径，未启动实机。
- 本次修改的 17 个本地链接及锚点校验通过。协议对账脚本自测通过，全仓对账在基线与本次内容上输出完全相同的 833 条失败。其中入站解析不能从扫描范围内取得 `Dfo.Server.Data` 的 `ClientMessageType` 枚举值。
