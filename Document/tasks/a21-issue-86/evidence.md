# A21 公会擂台战取证

**本服务暂不实现 2016 年 4 月日服的 PvP 公会战，保留探索记录。** 已定位对另一名角色发起挑战的菜单项、确认窗和邀请协议，以及客户端保留的战斗与结算路径。菜单的实际显示、受邀后的双方编组及有效结算仍缺同版原生线路。[Issue #86](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/86)

## 版本与规则

| 来源 | 已知范围 |
|---|---|
| 2016-04-12 日服（历史规则） | 已入会、50 级以上，禁用职业与当时决斗场相同。双方人数差影响 HP 增益和里程。击破对方象征物或对方全灭获胜。胜负都有里程，官方只给 2～10 的区间及每角色每日 50 的上限，平局为零。同期试玩记载上限 4 对 4。[日服公会专题](https://arad.nexon.co.jp/campaign/2016april_guild.aspx) · [同期试玩](https://www.4gamer.net/games/030/G003013/20160407067/) |
| 2016-10-12 基地战 | 有战区进攻按钮、军资、VP 和世界树抽出机 `70620`。现行基地战调查只在隔离修复 PVF 后走通战区入口，尚无发起帧。[日服基地战公告](https://arad.nexon.co.jp/news/update_view.aspx?no=7671) · [基地战实测](../guild-system/a21-guild-hideout-war.md) |
| 2017-07-12 公会对战 | 官方明确是 PvE，以进攻和防御分计赛季排名，另有名誉及个人奖励。[日服公会对战公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=8272) |
| 更早的公会战活动 | 日文资源把活动 `33` 的排行榜按钮标成删除，70 服务端早已有同名活动和榜单查询。已有客户端计时及胜点提示，无证据将其用于本题的单局结算。[旧榜单](../../../protocol/game/client-to-server/0x006D.md#86-旧榜单与公会擂台战) · [结束提示](../../../protocol/game/server-to-client/NOTI-0x006D.md) · [胜点提示](../../../protocol/game/server-to-client/NOTI-0x006E.md) |

## 原生证据与剩余问题

| 阶段 | 已确认 | 证据缺口 |
|---|---|---|
| 发起及答复 | `ClientStatic / ContentStatic`。dev、upstream 的 `etc/popupmenu.etc` 都声明 `180 公会擂台战 warning 2`。A21 将菜单项 `0xB4` 接到公会子型的确认窗 `0xE7`，确认以 `0x000A` 子型 `13` 点名目标。客户端分别表现发起方等待和受邀端答复，且有等待队长文案。[菜单和请求](../../../protocol/game/client-to-server/0x000A.md#86-公会擂台战菜单) · [受邀](../../../protocol/game/server-to-client/NOTI-0x01BC.md) · [等待](../../../protocol/game/server-to-client/NOTI-0x01BD.md) · [接受与拒绝](../../../protocol/game/client-to-server/0x000B.md#86-公会擂台战答复) | 真实客户端菜单可用条件、当前限制配置和拒绝路径。分别验证未入会、同公会／同盟、不同等级／职业、单人及队伍场景。 |
| 编组及入场 | `ClientStatic`。`NOTI 0x0080` 模式 `13` 加载公会擂台图；处理器设双方展示角色并按第一名单填八席。`CMD 0x0091` 上报加载，客户端有独立的加载完成 `0x0081` 和开战 `0x0082` 消费者。[入场](../../../protocol/game/server-to-client/NOTI-0x0080.md) · [加载上报](../../../protocol/game/client-to-server/0x0091.md) · [开战](../../../protocol/game/server-to-client/NOTI-0x0082.md) | 双方队长与邀请目标如何映射，队员是否须同会、名单席位和第二名单语义、加载广播受众与顺序。只有定向挑战证据，自动匹配队列为 `Unknown`。 |
| 目标及胜负 | `ContentStatic / Confirmed`。两份 PVF 均有 `Map/Guild_Fight/GuildFight00.map`、红 `72005`／蓝 `72006`，dev 两物均声明 `[hp max] 2600000`、`[hp destroy] 1`。`ClientStatic` 的 `0x0307` 单字节按红 `0`／蓝 `1` 报击破。`0x0093` 报角色阵亡。公会结算分支 `0x0084` 读 `u8 1`、`u8` 结果、`i16` 展示量；正展示量绘制数字。[击破](../../../protocol/game/client-to-server/0x0307.md) · [阵亡](../../../protocol/game/client-to-server/0x0093.md) · [结算](../../../protocol/game/server-to-client/NOTI-0x0084.md) | 目标报告的发送端和归属验证、重复上报与断线处理，以及全灭、超时和 `FF` 分支的实际线序。角色死亡上报与全场结算的因果须在双端核对。 |
| 排名与里程 | `ClientStatic`。`0x02EA` 历史行支持动作 `6` 的公会决斗文案和 GM 增量显示。`0x006D` 排行榜走活动 `33` 及另一个窗口。2016-04 专题支持当时里程制。[公会里程历史](../../../protocol/game/client-to-server/0x02EA.md#86-公会决斗历史行) · [旧榜单](../../../protocol/game/client-to-server/0x006D.md#86-旧榜单与公会擂台战) | 未取得本局的 `0x0084` 展示量、里程增量及落账变动三者对照。人数差公式、日切、每人资格、重登、专属 PvP 排名的当前权威字段均待证。 |

## 参照与主线

- `70Reference`。台服 70 参照 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `cf45f4e8514c3bf560dd322c146f8441249f6c28246ec8566dcf9ebc4e1b2eb7`。`CGuildWarEvent::StartEvent`（`0x0811D024`）设活动标志并为频道型 6 安排计时。`DisPatcher_RequestGuildWarInfo::dispatch_sig`（`0x0820439A`）在选角状态下通过 `CGuildServerProxy` 发公会榜单请求。只能作为旧活动家族的参照。
- `UpstreamReference`。ServerS4A21 `5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `PacketTypesA21` 有枚举，未找到公会擂台战生产链。第三方 v3.3 的 `StreetAssaultHandler`、`StreetAssaultPacketBuilder` 是街头决斗参照，不能代定子型 `13` 的组编、奖励或关房时序。两版相同的地图和菜单数据只证明资源仍在。
- `CurrentImplementation`。本服的邀请及答复分流未处理公会擂台子型 `13`。`guild_power_war` 是选角读取的既有字段，未找到它为本玩法结算的写入路径。普通街决斗的子型 `4` 另有实机记录。[邀请分流](../../../Server/src/Dfo.Server.Protocol/Game/Party/PartyProtocolCommands.cs) · [街决斗取证](../../../protocol/patterns/street-assault.md)

## 自动验证

- 只读反汇编以 A21 RVA 镜像 `ClientEvidence/dumps/dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin` 为准，基址 `0x00400000`，SHA-256 `9377c89c378751dd49d8b34de71281b0885e3bea6b2b00ba7859e30d9c2c0584`。菜单、邀请／答复、旧榜单和里程历史的 12 个指令窗口在 `ClientEvidence/binaries/DNF.unpacked-b1-full-e5a34bbf.exe` 复核一致。dev `DNF.exe` SHA-256 为 `1f8244d3f7309bbe2fde4299e1863a894f6b28d5707bf01732980585b20b00dd`。
- `Tool/PvfProbe` 构建通过，用 `dump` 按路径逐档只读检查 `etc/popupmenu.etc`、公会擂台地图及象征物，双档均通过菜单编号、地图上目标坐标及对象耐久字段校验。dev `content:0.3.3-dev.1` 的 PVF SHA-256 为 `a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`，`content:upstream-ref` 为 `8fa275a3fc91b482d66a2dcd744acf3d309ba95eadc23bbbb0c209e9c2dedfd7`。
- 按 `selector/type` 复扫仓库与 `ClientEvidence/traces` 中 8 份 JSONL 的 141 帧，未找到公会战目标、入场及结算链。这个范围不覆盖无分类旧日志，也不能据此判断日服未开放。本轮无新增 `WireCaptured` 或 `ClientVerified`。
- 独立工作树中，Protocol 的 `PartyCommandHandlerTests`、`GuildInfoCodecTests`、`GuildDonationCodecTests`、`GuildPresenceTests` 为 44 通过，Application 的 `GuildTravelRuleTests`、`GuildInvitationEligibilityTests`、`GuildAttendanceDeliveryTests`、`GuildDungeonAccessTests` 为 40 通过，Persistence 的 `GuildDomainTests` 为 54 通过。合计 138 通过、0 失败、0 跳过。日志和 TRX 在仓库 `artifacts/issue-86/`，临时 SQLite 路径在其 `tmp/`，未起 Host 或游戏监听端口。这些测试覆盖现有公会和组队接口。

## 后续重启探索时的取证顺序

1. 用未改入口的配套 A21 与两个在同一普通城镇、分属不同公会且满足历史等级门槛的角色。先记录双方公会身份、队伍状态、右键菜单和确认窗。若菜单缺席，留画面、频道、客户端及 PVF 身份，并定位菜单过滤条件。
2. 两端分别记录按下确认的 `01/000A`、邀请与等待通知、拒绝及接受的 `01/000B`。现有主线会停在未接处理的邀请，不据此推断原服拒绝。取得支持该玩法的同版接受链后，再核对单人及双方人数不等时的队长、成员、入场名单和加载顺序。
3. 保留一局击破、一局全灭和超时／离场的双向完整帧。对比结果界面、`0x0084`、关房／回城与 `0x02EA` 历史，核对双方里程账户、同日重复结算和重新选择角色后的账本。通过相邻帧与实际数值绑定奖励字段，再决定是否有本玩法的独立排名路径。
