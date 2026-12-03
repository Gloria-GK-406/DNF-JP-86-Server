# 赛丽亚特殊委托的证据与验收

适用 [#537](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/537)，即 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 20 项。调查基线为远端 `main` 的 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。当前可以确定 A21 原生客户端收包后如何开窗、计时和报告结果。日服实际发放资格、首次推送和两种邮件的触发条件仍待取证。

## A21 玩家路径

| 环节 | 已确认的客户端行为 | 待取得的服务端证据 |
| --- | --- | --- |
| 委托出现 | `ClientStatic`。收到 [NOTI 0x0139](../../../protocol/game/server-to-client/NOTI-0x0139.md) 即以模式 0 打开窗口 `0x188`，以报文的剩余秒数和已通关数开始显示。客户端计时基点为本次收包时刻。 | 日服启用期次、资格的账号或角色归属，以及首次进城、登录、回归或其他操作中的实际发帧时点。跨频道和重登是否重发及剩余时间的计算也待确认。 |
| 推进 | `ClientStatic / ContentStatic`。日文界面要求 24 小时内完成三次一般地下城通关。[结算 NOTI 0x0023](../../../protocol/game/server-to-client/NOTI-0x0023.md) 的指定处理路径使本地进度加一，达到三次并通过计时检查时置完成旗标。 | 哪些地图和模式能让日服增加委托进度，普通、练习、特殊副本和组队各需对照。 |
| 成功或到期 | `ClientStatic`。在城镇状态的更新路径，剩余时间为正且完成旗标置位时发 [CMD 0x016C](../../../protocol/game/client-to-server/0x016C.md) 的 `1`，到期优先发送 `0`。处理同号成功回执时，客户端根据本地旗标显示窗口 `0x188` 的模式 1（完成）或 2（失败）。 | 第三次通关后滞留副本到超时、离线到期、重发和重复检查的日服处理。成功或失败窗口、服务端结果和资产变动均需对账。 |
| 邮件 | `ClientStatic / ContentStatic`。独立的 [NOTI 0x0114](../../../protocol/game/server-to-client/NOTI-0x0114.md) 用值 `0` 或 `2` 显示委托及答谢礼提示。完成窗口另有完成奖励到账提示。 | 初始答谢礼与完成奖励是否各有邮件，实际寄送顺序、附件、主体、过期及防重规则。 |

客户端静态复核使用 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`，SHA-256 为 `aaae24216e0e260afa528445775e767d104f658fd68fdad21ec7bb601b9c8a3d`。以上协议页记录关键 RVA。日文与中文资源对照见 `dstr.dat` 的 `FILE 0x68` 与 `FILE 0x66`，索引 `0xB511–0xB51D`。dev/release 与 upstream-ref 都能读到该组文案。

以仓内 `PvfProbe` 对 ClientStore dev（SHA-256 前缀 `a97132dd`）、release（`e1f3a25c`）和 `DNFClient-A21-upstream`（`8fa275a3`）的 `Script.pvf` 查证。三份中 `etc/servereventinfo.etc` 与 `event/(r)selectservereventinfo.evt` 数据长度均为 0。三份 `stackable.lst` 都把 `7833`、`7834` 指向 `stackable/event/protectbreakaway/seriagift_2.stk` 和 `seriagift_3.stk`，同目录还保留其他礼物档。礼物条目可用于后续附件核对。此次没有找到把其中一个道具绑定到 A21 委托期次、资格或阶段的声明。

`WireCaptured / ClientVerified`。归档中已有经实机使用的普通结算 `0x0023` 样本，其场景没有记录赛丽亚委托。对 `ClientEvidence/traces`、`protocol/patterns/data/traces` 和协议样本目录按类型、方向与协议名检索，未定位委托三帧或启用状态下的玩家验收记录。以日文委托名、时限和邮件用词查 Nexon 公告，未找到可对应这条协议的 A21 期次。

## 70 服务端和上游对照

`70Reference`。只读检查 `Research/1995chen-dnf` 的 `504b4a3721dea6eb151d3fd536549ba3edbcdeeb`，使用 `build/dnf_data/home/template/init/df_game_r` 中的符号及反汇编。ELF SHA-256 为 `dd0ae672b1dce3ff9c6c403beaec71b3ef666b14deb567d4cab0da99d8711f9e`。本表为该 ELF 的 VA，报文号为 `put_header` 字面值。

| 70 实现 | 复核结论 |
| --- | --- |
| `CBreakAwayPreventEvent::StartEvent` `0x08109E26/0x08109E78`，`Inter_LoginInfo::dispatch_sig` `0x084C775C–0x084C77FF` | 登录恢复 DB 的剩余次数和截止时刻。事件开关和登录标志共同门控 `startBreakAwayPreventSystem`，后者读取距上次连接天数，按回归档选奖励。 |
| `Inter_LoadEtc::giveBreakAwayReward` `0x084D91FB`，`DB_LoadBreakAwayRewardData::dispatch` `0x0843932F–0x084395A4`，`Inter_LoadBreakAwayPreventMessage::dispatch_sig` `0x084D92B4` | 系统邮件附件由选定档位提供。DB 处理的档位 `0/2` 加 86400 秒，消息回调先推 NOTI `0x0111` 的该档位再推 NOTI `0x0136`（86400 秒、已通关 0），设置待通关次数 3。其他档位的消息回调只推 `0x0111`。这给出初始礼与完成礼分阶段的参照。 |
| `Inter_LoadEtc::dispatch_sig` `0x084C1541–0x084C1628`，`CParty::ClearDungeon` `0x085AA1FC–0x085AA224`，`CUser::UpdateBreakAwayDungeonClearCnt` `0x086522EA` | 仍需通关且未过期的登录恢复以截止减当前时间和 `3 − 剩余次数` 推 `0x0136`。队伍结算逐人在剩余次数为正时减一，更新路径把剩余次数交给 DB。 |
| `Dispatcher_Break_Away_Quest_Check` `0x081D38BA–0x081D3BBA`，`giveBreakAwayDungeonClearReward` `0x0831D164` | 读一字节。非零时服务端还检查剩余次数为 0，再选完成档 `1/3` 并尝试寄信。零值清除活动计数和时间并请求 DB 重置。回执为 CMD `0x016D`，成功写一字节 `1`，拒绝写 `0` 及两字节原因。 |

70 的通知 `0x0111/0x0136` 和检查响应 `0x016D` 分别对应 A21 本活动的 `0x0114/0x0139/0x016C` 语义。A21 日文资源和接收器支持这一对应。70 的数据库档位、发放顺序和资格仍为版本参照。

上游 `ServerS4A21` 检查提交 `5ea893b6056426d3e0167963d229a2a7efb7376c`。在 `Server/DfoServer` 与 `Docs` 查 `BREAK_AWAY_REWARD`、`BREAK_AWAY_QUEST_DATA`、`BREAK_AWAY_QUEST_CHECK`、`BreakAwayPrevent` 和 `protectbreakaway`，命中集中在 `Network/Core/PacketTypesA21.cs` 与 `PacketTypes.cs` 的枚举。未查到对应的收发、进度、资格和发奖实现。`E:/Project/86JP` 和 A21 NUT 参照服务端也仅定位到同名枚举。

## 主线覆盖和实施边界

`CurrentImplementation`。基线有普通副本结算、托管活动和系统邮件能力，活动三个身份没有注册和业务实现。核对 #537 的 timeline、依赖接口、分支、相关 PR 与历史，未发现其专用候选实现或显式阻塞依赖。活动盘点分支 `audit/a21-unfinished-activities` 的 `f71cb861a` 仅记录待办。相邻 #518 的 `1383eaf3e` 和 #530 的 `e69be869f` 分别是新手及回归奖励、适正地下城活动的取证提交，没有本委托可集成的实现。

本轮交付客户端可确认的协议字段、70 对照与取证路径。A21 初始资格、有效结算集合和两阶段邮件均缺原生证据，暂无可接入玩家路径的服务端规则。取得证据后，由本委托领域保存资格、截止和进度，正常结算提供可信的角色、`RunId` 和时间。由委托规则决定哪些局计数，并按 `RunId` 去重。登录投影沿用 [托管活动锚点](../../ManagedEvents.md) 中与实帧对应的阶段，`0x016C` 进入专用检查事务。若样本确认登记或完成时寄信，复用 [邮件投递接口](../../../Server/src/Dfo.Server.Abstractions/Inventory/IItemDeliveryDomainService.cs) 的 `MailOnly` 和交付键，在状态变更和邮件事务提交后投影。周签到和其他通关活动各自保留其计数规则。

## 验收与后续取证

本轮在独立工作树以 .NET 10 构建并执行 `PvfProbe`，三份 PVF 的空活动声明与两个礼物映射断言均通过，并只读复核 A21 内存镜像、DSTR 和 70 ELF。隔离生成的三个协议页和三个索引条目与交付一致，协议文档对账脚本自检通过。没有服务端行为变更，未起 Host 或客户端。下一次取证从**已知此委托启用的日服 A21 样本**或带同等身份元数据的归档开始。仅运行本主线无法触发委托。

1. 使用一个已知有资格的角色和一个普通对照角色，在登录前启用双方帧记录。记录客户端与 PVF 哈希、服务端或归档来源、角色等级、回归条件及登录时间。消费或领取前先记邮箱。完整采集选角、进城、首次弹窗及首次邮件，辨认 `0x0114`、`0x0139`、邮件帧的顺序和附件。
2. 用有资格的角色通关一次普通图，记录 `0x0023`、窗口进度和回城时间。正常退出后重登或换频道，检查已通关数和剩余时间是否继承。另用独立样本对照组队、练习及特殊图，保留实际地图 ID、模式和参与者。
3. 在时限内完成第三次有效通关并正常回城。记录出站 `0x016C` 的请求字节、同号回执及客户端窗口模式。对照完成前后的邮箱和附件数量，随后重登检查是否重复寄送。将首次答谢礼和此次完成奖励各自对账。
4. 用另一份活动会话在两次及以下通关时自然到期，采在城镇在线与离线后重登两种结果。补采临界样本，在第三次结算后留在副本直到超过期限，再回城比对请求 0/1、弹窗与邮箱。保留完整族、方向和结果信封，以区分同号的其他报文。
5. 日服证据足以确定规则后，在隔离 Host 用临时 SQLite 和空闲端口回归有效局计数、重复结算、跨角色与重登、过期拒绝及重复回执的邮件防重。另安排真实 A21 客户端重复以上成功与失败流程，并附原帧及邮件对账。
