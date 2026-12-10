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

## 本服首版规则

托管活动 ID `537`、类型 `seria-commission`，初始停用。期次内，账号每天首次以达标角色进入普通频道城镇时独立抽签。沿用服务器的游戏日切。落选账号次日可以再抽，中签账号每期只登记一次，进度和两封邮件归中签角色。

GM 可配置 `drawProbabilityPercent`（默认 5，范围 0–100 的整数百分比）、`durationSeconds`（默认 86400，范围 10–86400）、`minimumLevel`（默认 1）、`welcomeItemId`（默认 7833）和 `completionItemId`（默认 7834）。每封一件。启用前核对附件在 PVF 中可按实体堆叠物品投递。旧参数缺少百分比时取 5%。概率变更适用于当日尚未抽过的账号。

抽签日以账号、期次为键保存。首次抽签、成功登记与初始邮件在同一事务，客户端随后收到初始提示和委托数据。委托截止时间取中签时间加时限与活动期次结束时间的较早者。已登记角色重登恢复进度，期次内更换角色不会重新发礼。三次门槛与原生 UI 一致，计数采用已验证结算的普通非练习局，同一 `RunId` 计一次。第三次有效结算和完成邮件一起提交，`0x016C` 只确认服务端结果或登记到期已提示，避免客户端重登或漏报时丢失已达标的奖励。

时限、收件角色和完成礼在登记时保存。修改参数后新登记使用新值。停用期间暂停新登记和有效计数。已登记角色的个人时限继续流逝，重登可以确认过期。非普通图可能共用结算通知，界面若提前判定达标，服务端仍以已提交的有效结算为准。需用 A21 实测混合模式计数和提前检查后重登恢复的表现。

## 隔离演练

1. 用本分支构建 GM 前端和 Host。单独配置 `Database:Path` 为新建的测试库，或在测试副本上用 `Tool/DbMigrate` 升至 v100。设置 `PVF_ARCHIVE_PATH` 指向当前 dev PVF，只读挂载。按 [GM 启动](../../gm-web-admin.md#构建与启动) 和 [gate 接口](../../GateApi.md) 在隔离地址开启 GM、LauncherAuth 和游戏网络。给 Channel 与 Game 监听使用空闲端口。若用手工端口，关闭 `Channel:UseScriptCatalog`，逐项匹配 `Channel:Channels:N:Port` 和 `Networking:GamePorts:N`，并让 `LauncherAuth:PublicChannel:Port` 等于所选 `Networking:ChannelPort`。
2. 用 ClientStore 建连该测试服的 A21 trace 客户端。测试账号 A 准备一个能快速通关的普通角色和一个同账号对照角色。另准备账号 B 验证到期。在 GM 的「活动管理」进入「赛丽亚特殊委托」，设有效期覆盖当前时间和整个试验，将概率设为 100%，保存并启用。
3. 用 A 的首个角色从选角进入普通频道。应看到答谢礼提示和委托说明，邮箱应有标题「赛丽亚委托答谢礼」的邮件，附件 `7833 ×1`。另一个同账号角色不应另开委托或收到新礼。回原角色通关一次，正常退出并重登，应恢复 1/3 和剩余时间，只保留首封邮件。
4. 用原角色完成剩余两次非练习普通图结算。第三次结算后应有「赛丽亚委托完成礼」，附件 `7834 ×1`。正常回城应见完成窗口。领取后重登核对背包增量与邮件去重。另用独立账号对照练习、特殊图和组队的有效结算。
5. 将时限改为 15 秒，或新建短时限期次并启用。让尚未登记的 B 进城后不打图，待自然到期，应见失败窗口，只收到初始礼。可用另一账号在到期前退出并于到期后重登，核对短时恢复窗口、到期确认和再次重登时的状态。
6. 保存 `0x0114`、`0x0139`、`0x0023` 和双向 `0x016C` 的完整族、方向、时间和正文，附邮箱对账并标注候选构建及 PVF 哈希。追加一次第三局结算后越过截止才回城的测试，确认窗口和已发邮件如何对齐。

自动回归通过隔离 Host 的 GM 配置、选角发布、普通副本结算命令、委托检查和 SQLite 邮箱验证候选。私有临时库的 v63→v64 迁移保留原账号与活动配置。当前 dev PVF 验证默认两份附件可启用，服务端 Unit 3006 项、迁移测试 88 项、GM 前端测试 202 项全部通过，前端生产构建通过。当时日服的启用期次仍未找到可对应的公开公告或实录，后续原服取证可用同样线序与本候选对照。

## 2026-12-10 A21 实机验收

用户在隔离 Host 构建 `8b8500d86` 上用账号 1123 收到原生「特殊任务」弹窗。该构建在达标进城时直接登记，抽签规则是在这轮验收后确定的。角色依次通关地下城 194、192、190，服务端账本记录三次不同的副本结算。初始礼与完成礼各一封，附件分别为 `7833 ×1` 与 `7834 ×1`，两份附件均已领取。第三次结算、完成礼入账、领取和开盒均有隔离库或 Host 日志对应。

**ClientVerified** 覆盖委托入口、三次有效结算和完成礼领取。实机双向 `0x016C`、到期弹窗和混合副本计数仍待单独采样。抽签由隔离 Host 自动验证当日首次落选、同日重登、跨日中签及中签后恢复委托。该规则是本服配置，国服 70 版的回流资格只作为历史参照。
