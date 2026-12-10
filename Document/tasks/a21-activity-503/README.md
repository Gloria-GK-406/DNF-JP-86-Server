# A21 原生网吧在线点数候选与验收

适用 [#503](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/503)，即 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 14 项。核对基线为远端 `main` 与任务分支起点 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。

## 候选规则

| 项 | 本分支行为 |
|---|---|
| 入口 | GM 托管活动 228，玩家日历显示「累积在线得好礼」。活动开放且账号具备资格时，选角及活动刷新通过 `NOTI 0x006C` 提供活动条目，并通过 `NOTI 0x0232` 更新进度。日历链接留空，领奖走左上角活动窗口 |
| 资格 | 部署设置 `PcRoomTimePoint:EligibleAccountIds`，逗号分隔的数字账号 ID，进程启动时读取。默认为空。普通账号即使发送查询或领取也不会产生状态或邮件 |
| 累计与日切 | 选角进入游戏世界才累计，城镇及副本共用计时。每分钟、查询、领奖和正常离场入库。按账号、期次和游戏日保存，重登接续并跳过离线区间。默认每日 UTC+8 06:00 切日 |
| 日内与周期 | 当前 PVF 日内 `30/60/120/180` 分钟。任一游戏日达到最后一档即记一次完成，主动领取日内奖励不影响该计数。周期按 `5/10/15/20` 个完成日解锁。每期独立，启用时冻结规则 |
| 领取 | `CMD 0x0279` 的两字节查询／领奖，使用 17 字节 `NOTI 0x0232` 回送状态。只有配置存在且达标的档位可领。重复、未达标和 `10 04` 更新权威状态，附件数量不变。奖励投递到发起角色邮箱，领取标记与邮件在同一事务提交 |

默认不启用活动。规则来源是 [PVF 读取器](../../../Server/src/Dfo.Server.Infrastructure/Content/PvfPcRoomTimePointDefinitionSource.cs)，账号进度与领奖由 [活动领域](../../../Server/src/Dfo.Server.Application/Events/Features/PcRoomTimePoint/PcRoomTimePointDomainService.cs) 所有。SQLite 记录已累计区间的截止时刻，调度、查询、领取和离场重复结算时只计新区间。停止活动或改动运行中配置后，以当前配置修订的提交时刻作为新累计边界。进程异常退出时，最近尚未入库的时间可能丢失。

## 主线与历史资料

`CurrentImplementation`。上述基线具有 [托管活动日历与投影](../../ManagedEvents.md)、周签到、游戏日规则和选角兼容状态，尚未接活动 228。本分支接入独立的活动进度和奖励。`NOTI 0x0279` 是镜像地下城配额。同号的 `CMD 0x0279` 属于本活动。

[#100](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/100) 是父范围。GitHub 时间线只有 #547 的交叉引用，未找到本项候选分支、PR 或阻塞依赖。[#321](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/321) 的远端候选 `task/online-time-reward-321@8ef4d3cb4` 及本地整合 `task/a21-activity-321@1db145698` 都未合入基线。两者按会话周期自动发钱包货币，换角或重登重新计时。本项需要活动内进度恢复和主动领奖，可独立推进。

- Nexon 的 2016 年末和 2017 年初 Honey Time 公告确认同账号换角可累计、每日多档及 06:00 重置。两个期次各有不同日内上限，周期按活动期总时长。另有真正以公认网吧为资格的日服活动，规则和入口各自配置。未找到能绑定当前 PVF 四个日档及四个周期档的 JP 活动 228 同期原生实录。[2016 年末 Honey Time](https://arad.nexon.co.jp/news/notice_view.aspx?no=7800) · [2017 年初 Honey Time](https://arad.nexon.co.jp/news/notice_view.aspx?no=7911) · [日服公认网吧活动示例](https://arad.nexon.co.jp/news/update_view.aspx?no=5321)
- 腾讯 2016 年的同时期活动采用每日在线达标、手动领奖及达标天数奖励，但资格为 TGP 登录，且按末档领取次数解锁。首版选择 A21 上游的「在线达标即记一次」规则。[腾讯官方活动说明](https://act.wegame.com.cn/dnf/dnf20160920/)
- 国服 2016 年 12 月「累积在线得好礼」报道记录 30／60／120／180 分钟日档及 5／10／15／20 次累计档，原期报道按领取满阶段奖励计次。玩家提供的界面也显示四个日档、满阶段次数与邮件发放。活动 228 的日历文案采用这一活动名，但仍说明本候选的「达标计次」，不借用该期的资格、日期或具体奖品。[2016 年 12 月玩法报道](https://www.9game.cn/news/1515368.html)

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

## 隔离演练及 A21 验收

本地可直接演练生产注册、选角、请求分发、调度、退回选人、发奖和状态帧。测试用 1／2 分钟日档和 1 天周期档，让时钟快速推进，所有写入使用临时 SQLite。

```powershell
dotnet test Server/tests/Dfo.Server.Host.Tests --filter FullyQualifiedName~PcRoomTimePointFlowTests
```

1. 获准启动实机后，用独立测试 Host 与数据库，空库按 v64 初始化。若用获准的旧库副本，先停用于该副本的 Host，再用 `Tool/DbMigrate` 升级。保持部署配置和真实环境分离。在隔离 Host 进程设置 `PcRoomTimePoint__EligibleAccountIds` 为专用测试账号 ID。选用 ClientStore 的 A21 trace 客户端，并让客户端、服务端使用同版 PVF。
2. 在 GM 活动列表为「累积在线得好礼」（网吧在线点数类型）设置覆盖当前时间的有效期，启用活动 228。普通账号选角时，核对没有 228 条目、`0x0232` 或相关邮件。用名单内账号选角，核对收到 228 和 17 字节状态，依次找城镇原生活动图标和活动日历。记录 JP 客户端显示、能否点击和查询帧。只有受控触发时，记录其证据边界。
3. 名单账号进世界后待满 30 分钟。在首档之前和达到首档后分别操作。前者资产保持不变，后者按 dev PVF 发一封附件数量 1 的邮件，重复点击仍为一封并保持已领。退出重登，时长与已领位保留，离线间隔不计。普通回城和领奖分别记录帧方向、家族及长度。
4. 跨游戏日时核对日内时长和掩码重置，周期计数仍在。当天达到 180 分钟只加一次。累计 5 个达标日后，周期首档可领，重复点击邮件仍只有一份。短时间演练可用上面的受控时钟用例。若 JP 实机自然出现第五项，记录按钮来源和 `10 04` 后的状态与资产结果。
5. 用授权的具备真实网吧资格的参照账号另外验证地域与资格差异。确认 JP A21 使用的入口、窗口文字、周期计数、掩码显示和邮件领取，再将观察记为有限范围 `WireCaptured`／`ClientVerified`。

## 本轮检查

- `Tool/PvfProbe` 构建通过，逐份核对三个 PVF 的哈希与活动脚本，并解析 dev 的八个奖励条目。旧版台服 PVF 用其专用旧档案读取器验证。
- 以同一 A21 内存镜像的 Capstone 反汇编断言复核 11 处 `0x0279` 构包、两处活动 228 检查和 `0x0232` 的五次读取，以 `llvm-objdump` 复核 70 的资格、保存和应答。
- ServerS4A21 由所列提交源码在临时输出目录构建成功。`--selftest-a21-pcroom-timepoint-event` 29 项通过，使用参照 PVF 和临时 SQLite，覆盖配表、线形、迁移、阶段、跨登录恢复和重复领奖。该结果验证参照服务端。
- 本仓解决方案构建无警告、无错误。隔离宿主 17 项、应用架构与离场回归 103 项、SQLite 结构 4 项、迁移工具 87 项、dev PVF 解析 1 项、GM 前端 202 项通过。宿主验证了邮件写入失败会回滚领取位，故障解除后可领取一次。
- 全仓协议对账仍无法解析 `Dfo.Server.Data` 的入站消息枚举，原基线已有 833 项。本分支新增的两条诊断指向同一个 `CMD 0x0279` 注册。隔离宿主从公开注册表解码并派发了该命令，并核对了 `NOTI 0x0232` 原始帧。
- 额外运行的选角静态报文基线有一项失败。用原分支起点的源码复跑，稳定复现同一 `USERINFO 0x0002` 哈希差异。
- JP A21 原生客户端与生产资格来源仍待实机验收。
