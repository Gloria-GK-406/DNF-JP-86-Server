# A21 街决斗（#451）

## 版本与入口

**ClientStatic。** 本轮使用 A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377c89c378751dd49d8b34de71281b0885e3bea6b2b00ba7859e30d9c2c0584`。用 b1 `DNF.unpacked-b1-full-e5a34bbf.exe`（SHA-256 `e5a34bbfcf5f7da99a71cbe6c4a7d10dd8ed700c68059f2c7ddafa3f141c0ee8`，基址 `0x00400000`）比对新增结论所用代码窗口。下列地址均为 RVA。

- **Confirmed。** 角色动作分派 `0x02195469` 经重映射表 `0x02196BAC` 跳转。动作 `0x19` 在 `0x0219627C–0x0219628D` 以目标 UID、角色名、模式参数 0 调 `0x022D14E0`，动作 `0xB4` 的公会分支在 `0x021962AC–0x021962BD` 传 1。入口会处理队员与队长分支（`0x022D1A21–0x022D1B2D`），常规确认窗为 `0xE7`（`0x022D1BA9–0x022D1BB7`）。`0x010F2160` 的确认回调把模式与目标 UID 交给 `0x022D0250`。后者拒绝自身目标，检查双方角色状态，并按模式构包。客户端预检可见，地区、等级、双方资格和服务端门槛仍需对照实际菜单可达性与原生回包。
- **Confirmed。** `0x022D161D–0x022D163E` 有经本地标志和模式谓词 `0x00FDB490(0xE)` 直接调用发包入口的街决斗分支。另一条 [CMD `0x01BF`](../game/client-to-server/0x01BF.md) 的报价成功回执打开 `0x292`，确认回调 `0x01192FC0` 也走同一发包入口。两条路径的适用场景、报价请求构包及实际扣费时机仍为 Unknown。
- **官方历史记录。** 2016 年 4 月公告确认日服加入可在城镇发起的街决斗。公告未给出 A21 的启用配置、资格或结算规则。[日服公告](https://arad.nexon.co.jp/campaign/2016april_other.aspx)
- **ContentStatic / Confirmed。** `PvfProbe tokens etc/popupmenu.etc` 在 `dev`、`release` 与 `upstream-ref` 都读到动作 25（`0x19`）「街头争霸」及动作 180（`0xB4`）「公会擂台战」。参照 PVF SHA-256 为 `8fa275a3fc91b482d66a2dcd744acf3d309ba95eadc23bbbb0c209e9c2dedfd7`。菜单资源与动作分派吻合，仍需实机核对可见性。
- **ContentStatic。** ClientStore `dev` 与 `release` 挂载的 `Script.pvf`，SHA-256 分别为 `a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2` 和 `e1f3a25c93502708d499283cf7a6b8840edb39c354ceb09ccb9e1133f3c123f2`。两版均有 `map/hendonmyre/hendon_pub_pvp v2.map`、`map/guild_fight/guildfight00.map` 与 `etc/power.etc`。`etc/serverparameter.etc` 保有 `[assault cost]`、`[assault user runaway notice]`、`[assault chaos point weight]` 和空的 `[assault channel]` 段。`etc/linksystem/charactermanage.etc` 下 `[contents revision]` 的 `[assault] 0` 与 `[pvp] 0`、`[fair pvp] 0` 同段。这些资源与数值的存在只证明内容保留，旧势力战参数、地图或冒险团修正字段的 A21 街决斗适用性为 Unknown。

## 生命周期证据

下表按观察阶段排列。现有静态证据证明客户端构包或消费路径，实际同阶段帧序、受众与状态推进仍需取证。

| 阶段 | ClientStatic / Confirmed | 仍需取证 |
| --- | --- | --- |
| 邀请与反馈 | [CMD `0x000A`](../game/client-to-server/0x000A.md#街决斗邀请451) type 4 发起，[NOTI `0x01BC`](../game/server-to-client/NOTI-0x01BC.md) 打开受邀窗，[NOTI `0x01BD`](../game/server-to-client/NOTI-0x01BD.md) 打开发起方等待窗，[CMD `0x000B`](../game/client-to-server/0x000B.md#街决斗应答451) type 4 回答。 | 原生发送 `0x01BC`／`0x01BD` 的先后、拒绝反馈、过期与换区的终态，以及是否先报价。 |
| 参战入房与城镇旁观 | [NOTI `0x0080`](../game/server-to-client/NOTI-0x0080.md) 建专用房，读两组名单并进入客户端模块 8。字段为 13 时选择公会专图。[NOTI `0x0086`](../game/server-to-client/NOTI-0x0086.md) 按对象键建／删城镇战旗。 | 实际入房地图键、第二名单用途、P2P 和同步线序。战旗的时点、同区受众、后到补发、旗位置与删除时点。 |
| 加载与开战 | [CMD `0x0091`](../game/client-to-server/0x0091.md) 空体加载完成，[NOTI `0x0081`](../game/server-to-client/NOTI-0x0081.md) 更新对应席加载标志，[NOTI `0x0082`](../game/server-to-client/NOTI-0x0082.md) 推进开战。 | 是否两端都必须完成、加载失败／超时如何收束，以及普通 `0x0025` 是否出现在同次加载。 |
| 死亡与赛果 | [CMD `0x0093`](../game/client-to-server/0x0093.md) 角色死亡上报，[NOTI `0x0083`](../game/server-to-client/NOTI-0x0083.md) 阵亡，[NOTI `0x0088`](../game/server-to-client/NOTI-0x0088.md) 血条，[NOTI `0x0084`](../game/server-to-client/NOTI-0x0084.md) 结束。街决斗结束分支只消费 `0x0084` 首字节。 | 死亡报告来源、判胜与超时规则、实际线长、结果的双方显示、虚弱、奖励及原生能否复活。`0x0094`／`0x0085` 的消费路径不能独立证明街决斗可复活。 |
| 取消、断线与回城 | [CMD `0x00A7`](../game/client-to-server/0x00A7.md#a21-静态复核) 跳转收尾的空体上报。[NOTI `0x0087`](../game/server-to-client/NOTI-0x0087.md) 移除房间席位，[NOTI `0x0089`](../game/server-to-client/NOTI-0x0089.md) 关闭房和应用条件性虚弱刻度，[CMD `0x00F4`](../game/client-to-server/0x00F4.md#a21-静态复核) 存在带本地门控的空体加载完成上报。 | 哪些街决斗场景触发 `0x00A7`／`0x00F4`、退出结算和关房相对顺序、断线双方复位、第三方城镇投影及是否等 `0x00F4` 再恢复。 |

**ClientVerified（发起）/ CurrentImplementation（基线）。** 2026-12-01 13:59:07，CH11 隔离服记录实机发送 `REQUEST_PEER type=4`，紧随 `is outside party scope; state unchanged`，用户确认 B 无弹窗。使用当前 A21 与 dev PVF。此记录来自服务端分发日志，未保留原帧。现有文本抓包归档尚缺同版街决斗双向生命周期。2026-08-26 地下城探查所见 `0x0084` 是地下城回城 CMD。[地下城探查](data/traces/a21-dungeon-admission-20260826.md)

**ClientVerified（邀请与应答）。** 同日隔离候选在 14:07 收到实机的拒绝 `decision=0` 与再次邀请后的接受 `decision=1`。用户确认 B 出现邀请窗、能拒绝、同意后出现候选提示。证据为用户界面观察与服务端日志。[实机记录](../../Document/tasks/a21-issue-451/user-test.md#2026-12-01-ch11-实测)

**ClientVerified（B 换区取消与重邀）。** 14:15 的旧候选只向 A 编码 CMD `0x000A`，用户看到 A 的拒绝文案与 B 残留的邀请窗。14:30 的修正版同时向在线 B 发送 CMD `0x000B` 的 `00 85 04`。用户确认 B 换区后邀请窗消失，回到同一区后可以重邀。服务端记录了新邀请和 B 对新邀请的拒绝。[换区复测](../../Document/tasks/a21-issue-451/user-test.md#2026-12-01-换区取消复测)

## 参照与主线边界

- **70Reference。** 70 `df_game_r`（SHA-256 `cf45f4e8514c3bf560dd322c146f8441249f6c28246ec8566dcf9ebc4e1b2eb7`）的符号显示旧 `CAssaultMgr::OnRequestAssault`（`0x082EDFBA`）、`GetRequestAssaultNeedMoney`（`0x082EDC86`）、`OnRevivalUser`（`0x082EF464`）与 `OnEvadeAssaultPlace`（`0x082EFBF6`）。`OnRequestAssault` 调用 `CPowerWarLog::IncAssaultAttemptCount`（调用点 `0x082EE27E`）。旧 Assault 与势力战、费用及复活有联系，其业务规则不能据此套给 A21 type 4。
- **Upstream / ThirdParty。** `ServerS4A21@5ea893b` 的 `GameProtocolHandler` 和 `PartyHandler` 有通用组队邀请及普通决斗分流，未见街决斗生命周期挂载。第三方 v3.3 的 `StreetAssaultHandler` 单独模拟双人邀请、房间和回城，`BeginAsync` 设置状态 3 并从城镇摘除双方，`EndAsync` 发 `0x0084` 后直接调用 `RestoreAsync`，该路径没有城镇战旗发布。第三方的同区单人准入、计时、虚弱和及时回城只供对照。
- **CurrentImplementation（隔离候选）。** `StreetAssault:InvitationProbeEnabled` 默认关闭，开启后由 [REQUEST_PEER／RESPONSE_PEER type 4](../../Server/src/Dfo.Server.Protocol/Game/Party/PeerStreetAssaultCommands.cs) 消费。待处理邀请绑定双方的精确选角会话与城镇停留，要求同一公共区域，复用组队、决斗、交易与双向黑名单检查。每人限一个待处理邀请，30 秒到期，每秒检查离区、断线和占用。邀请先发 A 等待，后发 B 弹窗。`0x85` 的街决斗等待窗关闭来自 A21 静态验证；零尾值、资格护栏、限时及取消共用该提示是候选规则。只启用邀请开关时，有效接受记录并清理邀请，双方仍在城镇。普通决斗房使用 type 2，公会战使用 `0x0D`。[#86](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/86)

## 双端对局候选

**CurrentImplementation。** `StreetAssault:BattleProbeEnabled` 默认关闭。与邀请开关同时启用时，以接受时的两名精确选角会话和各自城镇位置建立独立对局。先投递双方角色资料和 `NOTI 0x000B` 端点，再投递 `0x0080`。双方分别上报空体 `0x0091`，每名确认广播一次 `0x0081`。双方确认后广播一次空体 `0x0082`。对局中按 `0x0093` 的发送会话认定阵亡方，验证长度 17 和对方席位或 `FF`。对两端依次投递 `0x0083`、单字节 `0x0084`、携当前虚弱值的 `0x0089` 和城镇投影。`0x00A7` 和精确会话断开可结束对局。结果在收到 `0x00F4` 后通过 `0x01F7` 弹窗提示，无回载上报时在 5 秒后补发。超时使用「本局未分胜负」，阵亡按角色显示胜负。

**ClientVerified（进场、实战、超时回城、阵亡与双方提示）。** 2026-12-01 的首轮隔离实测确认双方进场并能打，约 180 秒后超时回城。强化装备复测在开战后约 33 秒记录 StreetB 阵亡，两端各自上报 `0x00F4`，用户确认都看到了胜负提示。[双端验收](../../Document/tasks/a21-issue-451/user-test.md#2026-12-01-双端阵亡与胜负复测)

**候选规则。** `0x0080` 采用双方原城镇地图键、type 4、席位 `0/1`、状态 `1/2`、空的第二名单。暂用 45 秒加载和 3 分钟战斗截止，关房后立即恢复城镇。原生服务器的线序、取值和对局规则仍待同版线样本。[双端复测](../../Document/tasks/a21-issue-451/user-test.md#双端对局候选复测)

## 城镇第三方显示

- **ClientStatic / Confirmed。** `0x0086` 的非零分支直接创建城镇 `CNRDAssaultIcon`，操作为零时按同一键删除。客户端切换城镇区域时会销毁此类对象。内层角色条目只在客户端已存在对应角色对象时调用朝向设置，外层创建不依赖该列表。[战旗字段与地址](../game/server-to-client/NOTI-0x0086.md)
- **70Reference。** 旧服在 `CAssaultPlace::StartAssault` `0x082E97A3` 和 `CloseAssault` `0x082E9E8C` 构造同号 `0x0086`，随后投递给房间关联城镇区。`CAssaultMgr::OnMoveArea` `0x082EF73B` 构造区域场次的旗条目。`0x082E8AAE–0x082E8AC5` 按队伍导出朝向并写入内层状态字节。旧服的地区及势力战条件只作参照。
- **WireCaptured（隔离服解码日志）/ ClientStatic / High。** A21 实战中两端发送四字节 CMD `0x0095`，开始为 `64 00 00 00`，StreetB 随受击依次发送 89、78、58、35、13，并在阵亡前另发 9854。`0x0088` 按角色 UID 更新显示数值，当客户端已有角色、其用户状态为 5 且通过额外标志检查时绘制血条。`70Reference` 的 `Dispatcher_ChangeHp` 读四字节，经 `CAssaultPlace::ChangeHp` 按场景投递 `0x0088`。A21 的同号配对、越界值处理和同区角色投影时点仍需线证。[血条复核](../game/server-to-client/NOTI-0x0088.md)
- **ClientStatic / ClientVerified（观战范围）。** `0x0080` 的第二名单在已复核的 A21 接收路径只读不使用。战旗已定位的鼠标逻辑只做图标命中判定，隔离实测点旗无界面响应。早期日服玩家记录称，同频道观察者能看到大剑两侧的静止角色和血条变化。结合 A21 三端复测，#451 的观战验收采用城镇旁观，移除点旗入房的假设。早期记录仅用于印证观战形式。[早期日服玩家记录](https://w.atwiki.jp/hangeimu/pages/19.html) · [A21 战旗记录](../game/server-to-client/NOTI-0x0086.md#城镇战旗候选)
- **CurrentImplementation（战旗隔离候选）。** 启用 `StreetAssault:TownFlagProbeEnabled` 后仅向原公共区域的在线第三方发旗。两边加载完成开战时发布，同区新停留补发，对局收尾时删除。固定取邀请方离城前的位置，对局 ID 为对象键，列表留空以避免未取证的朝向或角色投影变化。待三端验收实际显示。[三端验收](../../Document/tasks/a21-issue-451/user-test.md#城镇战旗候选复测)
- **ClientVerified / CurrentImplementation（战旗与城镇显示）。** 三端实测观察者能见旗，点击无响应。旧候选的部分 `0x0018` 相互覆盖导致回城缺人。修正候选发送完整回城名册，并在 `0x0080` 前投递只含参战者的原城镇名册。用户复测确认场内无观察者残影，观察者留原地可同时看到两名回城者。[三端实测记录](../../Document/tasks/a21-issue-451/user-test.md#2026-12-01-入房与回城显示修正复测)
- **CurrentImplementation / ClientVerified（城镇旁观血条候选）。** 额外启用 `StreetAssault:TownObserverHealthProbeEnabled` 时，给观察者的城镇名册加入两名参战者的静态显示和状态 5，投递各自的 0 至 100 血量。首轮实测看到人物与血条。修正候选沿用 70 双人站位，三端复测确认参战者分别站在战旗两侧，血条正常。后来者接收最新血量，接纳其他城镇成员时保留正在显示的参战者，对局结束或参战者断线时撤销显示。认证和范围沿用已开战的会话及城镇区域。[站位](../game/server-to-client/NOTI-0x0086.md#城镇战旗候选) · [血条](../game/server-to-client/NOTI-0x0088.md#旁观血条候选)
