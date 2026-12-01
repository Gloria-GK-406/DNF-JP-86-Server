# #297 光环组队传送任务契约

基线为 `d51f0f5b367f137ff3db275be73098bd74918fa8`，本轮开始时与 GitHub `main` 一致。任务分支为 `task/a21-followup-297`。生产接线以 A21 确证行为为条件，实机由用户另行安排。派发范围包括只读取证、隔离自动回归和本地提交。[Issue 正文与最新协议评论](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/297#issuecomment-7240512635)

## 证据与实现边界

| 需要确认 | 现有结论 |
|---|---|
| 光环装备资格和发起权 | A21 本地检查实际穿戴、能力类型、冷却及当前队伍的队长槽。原报告已见队长发来源 1。见 [CMD `0x01B3`](../../../protocol/game/client-to-server/0x01B3.md#a21-构包与光环入口) |
| 允许发起、收到邀请和抵达的地点 | 原报告目的地 `14:1` 是现行 PVF 的斯曼工业基地上街，声明最低 79 级。请求样本只证明可以选该地并发包。A21 发起地、远端队员、目标门禁及成员变更时的服务端规则待证 |
| 目标回应和移城 | 已确认 [NOTI `0x017A`](../../../protocol/game/server-to-client/NOTI-0x017A.md#a21-静态复核s2c-noti-0x017a) 的固定八槽读法和 [CMD `0x01B4`](../../../protocol/game/client-to-server/0x01B4.md) 的接受／拒绝。还缺原生发布、逐人确认、完成、取消与过期的实际帧序及接收方 |
| 过期、跨队和重复 | `0x01B4` 只有一字节动作，没有请求标识。本服绑定当前队伍及参与会话，TCP 回归覆盖逾期、跨队和重复确认。携带新序号的旧一轮回应无法仅凭包体和新一轮回应区分 |
| 公会来源 2 | #392（`83e39bdde`）已合入，2026-11-26 用户确认双端到银色村庄且次数 10 → 9。见 [公会实机验收](../guild-system/a21-guild-contents.md#L12) |

**CurrentImplementation（实机候选）。** 两个来源均由现有落点规划器检查队长、同一公共区、成员可达性。公会来源直接迁移并扣次。光环来源由队伍域保存待确认状态，消费最终接受后重检队伍、站位和穿戴，在同一城镇事务中批量保存位置，成功后按 PVF 启动发起角色的冷却。光环冷却存在候选服内存中，服务重启后清除。具体参见 [协议命令](../../../Server/src/Dfo.Server.Protocol/Game/GuildContents/GameGuildPartyTeleportCommand.cs) 和 [光环确认状态](../../../Server/src/Dfo.Server.Application/Parties/AuraPartyTeleportDomainService.cs)。

本服采用 10 秒确认窗口，任一成员拒绝即终止，队长取消、过期、待确认队伍或会话变化也会撤销。状态包采用 A21 已查到的 30 字节读取结构，成员状态参考 70，尾字节使用 0。用户已[实机确认成功链](user-test.md#2026-12-01-光环成功验收)，失败分支的客户端界面仍有待验证。`0x01B4` 的一字节动作没有请求 ID，同一连接的陈旧序号会丢弃，跨请求的全新序号无法单凭包体区分。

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
- 原发行服务的对端样本仍是确定原生服务状态顺序和时限的独立证据。 [实机步骤与本服结果](user-test.md)

## 本地验证

构建、日志、临时 SQLite 和测试宿主均位于仓库内 `artifacts/issue-297`，测试宿主由夹具动态申请回环端口。外层 `Document` 和 `ClientEvidence` 是共享链接，取证只读，提交文件均位于独立服务端仓库。

候选 Host 已构建。88 项验证通过（应用 77、协议 9、TCP 2）。[隔离 TCP 回归](../../../Server/tests/Dfo.Server.Networking.Tests/Integration/GuildPartyTeleportWireTests.cs) 覆盖无光环、安全拒绝、队外确认、重复确认、逾期回应、确认前不迁移、光环成功后冷却及不扣公会次数，以及公会来源双端迁移并扣次。日志和 TRX 位于本地 `artifacts/issue-297/aura/`。

PR 前将穿戴资格与 PVF 冷却查询集中到规则服务后，本地 Windows Release 的 `Category=Unit` 通过 2291 项，使用 dev PVF 重跑上述 TCP 回归通过 2 项。日志为 `pr-unit-release.log` 和 `pr-wire.log`。

目录同步脚本无法解析基线的协议注册常量，首次纯取证提交已记录这一限制。候选新增的协议键由协议结构测试和真实 TCP 回归验证。
