# #297 光环组队传送任务契约

基线为 `d51f0f5b367f137ff3db275be73098bd74918fa8`，本轮开始时与 GitHub `main` 一致。任务分支为 `task/a21-followup-297`。生产接线以 A21 确证行为为条件，实机由用户另行安排。派发范围包括只读取证、隔离自动回归和本地提交。[Issue 正文与最新协议评论](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/297#issuecomment-7240512635)

## 证据与实现边界

| 需要确认 | 现有结论 |
|---|---|
| 光环装备资格和发起权 | A21 本地检查实际穿戴、能力类型、冷却及当前队伍的队长槽。原报告已见队长发来源 1。见 [CMD `0x01B3`](../../../protocol/game/client-to-server/0x01B3.md#a21-构包与光环入口) |
| 允许发起、收到邀请和抵达的地点 | 原报告目的地 `14:1` 是现行 PVF 的斯曼工业基地上街，声明最低 79 级。请求样本只证明可以选该地并发包。A21 发起地、远端队员、目标门禁及成员变更时的服务端规则待证 |
| 目标回应和移城 | 已确认 [NOTI `0x017A`](../../../protocol/game/server-to-client/NOTI-0x017A.md#a21-静态复核s2c-noti-0x017a) 的固定八槽读法和 [CMD `0x01B4`](../../../protocol/game/client-to-server/0x01B4.md) 的接受／拒绝。还缺原生发布、逐人确认、完成、取消与过期的实际帧序及接收方 |
| 过期、跨队和重复 | `0x01B4` 只有一字节动作，没有请求标识。后续需要绑定当前队伍及参与会话，并核对超时及新一轮请求遇到旧回应的结果。本轮自动验证无待确认时的安全边界，真实待确认状态尚无实现 |
| 公会来源 2 | #392（`83e39bdde`）已合入，2026-11-26 用户确认双端到银色村庄且次数 10 → 9。见 [公会实机验收](../guild-system/a21-guild-contents.md#L12) |

**CurrentImplementation。** `GameGuildPartyTeleportCommandHandler` 在来源分支前检查帧序号，来源 1 返回拒绝。来源 2 的 `GuildPartyTeleportDomainService` 准备队员和落点，公会权益服务负责扣次，角色落点由城镇域保存和投影。具体参见 [协议命令](../../../Server/src/Dfo.Server.Protocol/Game/GuildContents/GameGuildPartyTeleportCommand.cs) 和 [公会传送领域服务](../../../Server/src/Dfo.Server.Application/Guilds/GuildPartyTeleportDomainService.cs)。来源 1 要先得到可核对的原生状态样本再接待确认、冷却及多人迁移，当前分支交付证据和回归测试。

## 现行 PVF 和投放

**ContentStatic / Confirmed。** 从 ClientStore 的 dev `content:0.3.3-dev.1`（SHA-256 `a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`）和 release `content:0.3.2`（`e1f3a25c93502708d499283cf7a6b8840edb39c354ceb09ccb9e1133f3c123f2`）按 `equipment/equipment.lst` 解析，均有 113 个条目声明 `[aura ability] [party teleport]`。dev 的 113 个 ID 均给出 `600`。A21 槽 9 的能力类型／秒数到本地冷却的代码见上述协议页。普通或升级单人光环走 [`0x01D6`](../../../protocol/game/client-to-server/0x01D6.md)／[`0x01D7`](../../../protocol/game/client-to-server/0x01D7.md)，药剂 `2600014` 走 [`0x00ED`](../../../protocol/game/client-to-server/0x00ED.md)。

| dev 模板或配置 | 可核实的来源 |
|---|---|
| `101590324–101590326` | `stackable/10157943.stk` 自选盒的 `[equipment]` 三选一，装备表声明 `[all]`、1 级、可交易和能力 `[party teleport] 600`。适合作为隔离取证候选。现行常规发放尚未坐实 |
| `101590023/101590024`、`101590031–101590033` | 分别由带 `20141111_sao_package` 和 `20150922_nationalday_package` 的光环自选箱引用。文件保留历史活动来源，现行上线条件待证 |
| `2748000` | 皇室荣誉之光，最低 30 级。由 `chn_20120925_national_day_package` 引用，具有明确的旧活动路径 |
| `42700–42702` 等 24 个 ID | `etc/(r)serverparameter.etc` 的 `[unusable items]` 可见，对应 ID 未在 `etc/serverparameter.etc` 同样命中。备用区声明不能确定现行可用性 |

对 dev 的 `stackable/`、`shop/`、`quest/`、`etc/`、`cashshop/`、`event/` 中 token 脚本按上述 113 个 ID 交叉查找，观察到道具箱、旧活动与图鉴引用。另检查 `etc/cerashop.etc`，未见表内直接列出上述三个时代的候选光环与示例自选箱。间接礼包取得、活动时间和玩家库存仍需要实际核实。可用 `Tool/PvfProbe values equipment/equipment.lst "[aura ability]"`、`where equipment/equipment.lst "[aura ability]" "[party teleport]" 150` 与 `lst` 复核模板和自选盒。

## 参照与继续条件

- **70Reference / High**。台服 70 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`（SHA-256 `cf45f4e8514c3bf560dd322c146f8441249f6c28246ec8566dcf9ebc4e1b2eb7`）。`Dispatcher_PartyTeleport::check_error`（VA `0x081DC19A`）查队长、光环、冷却、目的地与队员可达性，`CPartyTelePort::process_teleport`（`0x085BBBB8`）重检并移动。70 的请求只读七字节，状态通知用四槽，确认有同号回执。A21 的相应偏移、队伍容量和回执须从其本身确认。
- **上游参照。** ServerS4A21 `5ea893b` 的 `TownHandler.Handle_ENUM_CMDPACKET_PARTY_TELEPORT` 同时检查队长、同房、落点权限，直接移动。确认号和状态号在枚举中，未找到对应的确认处理和状态生成。反编译 S4A21 v3.3 也走直接迁移，并识别公会标志。这两条路径无法提供 A21 来源 1 的等待、取消或超时帧。
- 下一步需要一个能真正完成来源 1 的 A21 对端样本。同一串双端记录须从点确定持续到接受、拒绝、取消或过期，并包含各端位置及公会次数。现有本服可用来复核原生入口与拒绝回包。 [待实机步骤](user-test.md)

## 本地验证

构建、日志、临时 SQLite 和测试宿主均位于仓库内 `artifacts/issue-297`，测试宿主由夹具动态申请回环端口。外层 `Document` 和 `ClientEvidence` 是共享链接，取证只读，提交文件均位于独立服务端仓库。

Host 构建通过。应用、持久化、协议和隔离 TCP 共 99 项通过（19 + 54 + 21 + 5）。[新增 TCP 回归](../../../Server/tests/Dfo.Server.Networking.Tests/Integration/GuildPartyTeleportWireTests.cs) 用原报告和一处公会合法落点同时验证来源 1 拒绝，覆盖队内外无有效请求时的确认、重复序号以及来源 2 双端迁移和 10 → 9 扣次。结果见本地 `artifacts/issue-297/results/`。真实待确认状态的超时与迟到回应尚未运行。

协议文档同步脚本在当前目录与基线 catalog 上均报告 786 个相同的注册解析问题。单独核对本次新增的相对链接，以及提交范围的空白格式。
