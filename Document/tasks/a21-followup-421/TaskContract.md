# #421 夫妻简况与婚姻解除

## 范围与验收

基线 `d51f0f5b367f137ff3db275be73098bd74918fa8`，与本轮核验的远端 `main` 一致。Issue #421 正文已更新为配偶定位、传送及不可用提示通过，更新时无评论。PR #444 已在基线。它的成功、失败提示和零钥匙扣券已有[双端验收](../a21-issue-421/user-test.md#2026-11-30-实机结果)。其余传送场景及 `03FB/03FC` 实帧按原记录继续补测。

本轮核实 [夫妻简况 NOTI 03DD](../../../protocol/game/server-to-client/NOTI-0x03DD.md)、[解除关系 NOTI 03D2](../../../protocol/game/server-to-client/NOTI-0x03D2.md) 和 [#234](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/234)。上线条件是接收权限、状态变化和资产结算均有 A21 证据或明确的本服规则。交付包含协议页和 catalog、隔离验证结果、本地提交与实机补证步骤。

## 证据和停点

| 范围 | 已核实 | 开放条件 |
|---|---|---|
| 夫妻简况 | ClientStatic 确认 14 个直接读取字节，已有他人对象才应用，刷新对象的戒指及婚房属性。符合本地配偶条件且缓存名缺失或不同才追加 `03F3`。当前服务端配偶查询按本人持久关系限定。 | 取得首次可见、戒指／家具变更、离婚清除的三端帧和 UI 证据，确定收件人、对象创建顺序和跨区失效。现有接收器可处理他人对象，发送方的公开权限仍未知。 |
| 离婚入口和费用 | ClientStatic 确认 `03F0` 的 5/6/7 和 `03F1` 的协议答复。现行 dev PVF 含暗黑城广场大司祭、离婚菜单与两个 500,000，A21 报价 getter 按婚姻阶段从两项取一个值。协议离婚提示涉及双方特权。 | 实扣由谁支付、拒绝或余额不足对双方的影响、离线方是否允许被单方解除、重登是否补通知、疗伤期采用的日界与起算点。 |
| 离婚状态和数据 | ClientStatic 确认 `03D2` 的 5/6/7 提示、关窗和婚姻缓存清理。主线没有已婚解除状态转换或 `03D2` 发送。 | 确认双方线上帧序与婚房离场，重登及重启后验证关系和属性，裁定心意点、婚戒、仓库、家具、树、胶囊、任务及再婚资格。 |
| 配偶删角 | 隔离 SQLite 复现生产删角领域入口完成软删除，关系仍为 Married，当前测试会话生成的 `03D0` 仍带配偶，婚房仍可读。健在一方收获成熟树遇到 `MailFailure.CharacterNotFound`，两封邮件、收获登记和树变更均回滚。 | #234 需要原生删角行为或本服裁定，涵盖订婚与已婚、已存在孤立关系、存活方权益和未领资产。 |

主线的关系与婚房状态分别由 [CoupleLedger](../../../Server/src/Dfo.Server.Application/Marriage/CoupleLedger.cs)、[HousingReadView](../../../Server/src/Dfo.Server.Application/Marriage/HousingReadView.cs) 及关系 ID 下的[持久化记录](../../../Server/src/Dfo.Server.Persistence/Schema/CharacterDatabaseSchema.cs#L933) 承载。现有[删角](../../../Server/src/Dfo.Server.Application/Characters/CharacterRosterDomainService.cs#L170)与[爱情树收获](../../../Server/src/Dfo.Server.Application/Marriage/HousingOperations.cs#L75)复现见下文。

## #234 删角联动候选

用户实测确认本服的订婚和已婚角色可直接软删除，并授权把关系解除一并实现。选角删角、婚姻关系关档、双方解除占用以及清理存活方绑定到旧关系的婚礼任务进度在同一 SQLite 工作单元完成。待答复的求婚或预约失效，准备中的婚礼复用取消、退款和清场流程。离线配偶在选角恢复时读取无配偶状态。在线配偶使用已有 `03D8` 空房与 `03D0` 无关系快照。仍在婚房的在线配偶通过城镇迁移回到进入前的位置。

删角解除沿用现有终态 `Closed`。它不收金币或增加冷却。旧关系的仓库、家具、戒指、树、胶囊及心意点保留为历史数据，正常入口按活动关系读取，不会继承到新关系。资产处置与既有孤立关系修复另行裁定。主动／协议离婚、`03D2` 成功结果及 `03DD` 旁观投影仍按 #421 跟踪。

验收使用删角前的隔离 SQLite 快照。先删 B 的订婚角色，A 的订婚角色重登确认取消。再让 A 的已婚角色进入婚房，B 正常退出到选角并删除已婚角色。观察 A 回到进入婚房前的位置、婚姻和戒指显示刷新、旧房无法再进入，重登后核对同样结果。测试库确认双方占用解除、金币不变及旧房资产行仍存。

### 2026-12-01 删角联动实机结果

- **ClientVerified。** 隔离候选 `15af7a710`。A 的 `Follow421A` 从赛利亚房间进入婚房。B 在选角删除 `Follow421B` 后，A 被送回赛利亚房间，婚姻信息消失。赛利亚房间里的婚房入口门同时消失，A 无法再次进入原婚房。
- **WireCaptured。** `host-delete-fix.stdout.log` 记录 B 在 18:01:50 发出 `0006`，成功回包正文为 `01 00 00 00`，A 随即收到 15 字节全零的 `03D0`。A 在 18:02:44 再次进角时收到同样的空快照。
- **ClientVerified / WireCaptured。** 18:01:13 删除 `Engaged421B` 成功，回包正文 `01 00 01 00`。离线的 `Engaged421A` 在 18:01:16 进角时收到 `03D0` 空快照。用户确认界面已无订婚心形图标，未再显示婚姻关系。
- **隔离库对账。** B 的两个角色均已软删除，两段关系均为 `Closed`，四条参与人占用均释放。已婚双方各保有 2,000,000 金币，旧婚房房间、仓库、家具摆放和树记录与测试前快照一致。库通过 `quick_check`。

## 参照与实帧检索

- **现行内容。** 复读 ClientStore `content:0.3.3-dev.1`，`Script.pvf` SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。`town/underfoot.twn` area 2 选用的广场放置 20013，`npc/chn_father.npc` 有 `[wedding]`，`etc/popupmenu.etc` 含 1015/1016。婚姻配置和匹配的 A21 静态消费支持本轮核查。PVF 中的旧西海岸地图放置、国服历史玩法及同号活动仅提供地区和版本线索。[PVF 调查](../../outputs/marriage-research-20261016/pvf/pvf.md)
- **上游与 70。** 本地 ServerS4A21 `5ea893b6056426d3e0167963d229a2a7efb7376c` 的两个 NOTI 命中枚举，婚姻固定帧回放可供查刷新线索。70 的有界扫描没有找到可核实的解除入口或旁观发送策略。[上游资料](../../MarriageHousing-ReferenceAndSeams-20261018.md) · [70 扫描](../../outputs/marriage-research-20261016/reference/70-bounded-scan.txt)
- **第三方 S4A21 v3.3。** 本地 `Research/third-party-s4a21-v3.3`，源 `Server.exe` SHA-256 `DA091EE559C0E615FBDDC8D9FD11BD332EBDB120F12F880959EBC766310AE701`。`WeddingHandler.EndRelationship/ProjectRelationshipEnd` 支持对方离线时作单方解除。协议同意时绑定双方会话，由发起方付款。`WeddingRelationshipRepository.EndInTransaction` 对 5 取零、6 和 7 用不同索引。其取值条件与 A21 报价 getter 不同，现行 PVF 两列相等会掩盖差异。参照事务清任务并记录冷却，MySQL 删除夫妻行时级联移除仓储、装饰及成员等数据。在线端发送单字节 `03D2` 后另发关系、任务与离场。没有定位到 `03DD` 发送路径。这些结论仅限该第三方实现。
- **已归档帧。** 本仓样本和 traces、`ClientEvidence/traces` 按方向、族和 type 检索，未找到能归属到此次两条 NOTI 的实帧。原生客户端登录本仓隔离主线的请求及拒绝证据见下节。

## 2026-12-01 A21 隔离服观察

隔离服基于 `5a6ce8a1a`，额外开启任务帧日志。A21 `1F8244D3…20B00DD` 和上述 dev PVF 匹配。`_421-followup-local/live/logs/host-trace.stdout.log` 为本任务原始日志，`baseline-421-followup.db` 与 `players-421-followup.db` 用于只读前后对账。

- **ClientVerified / WireCaptured。** 强制离婚确认窗报价 500,000 金币，协议离婚窗口未显示金币声明。两项提交后均提示未搜索到对应玩家。服务端收到两个 action 7 和一个 action 6 的 `03F0`，均回 `status=-1`，双方各 2,000,000 金币和关系状态未改变。未进入协议离婚邀请或成功结算。协议窗未报价这一现象不能确定协议模式的实际费用。[03F0 实帧记录](../../../protocol/game/client-to-server/0x03F0.md)
- **ClientVerified / WireCaptured。** `Engaged421B` 和 `Follow421B` 均可删除，无婚姻相关阻止。两次 `0006` 响应均成功，库内 `delete_flag` 均为 1。存活方仍可见配偶和婚姻状态。订婚阶段 1 和已婚阶段 4 的关系行及版本号均保留。
- **ClientVerified / WireCaptured。** 存活方点击收割后掉线。`0402` 请求正文 0B，邮件投递抛出 `CharacterNotFound`，请求没有完成业务回包。树的成长 30、收获轮次 0、版本 1 保持原值，邮件和收获记录均为 0。两份库 `quick_check` 均通过。这次复现支持将收割拒绝作为独立修复，关系及奖励归属仍需 #234 裁定。[收获协议](../../../protocol/game/client-to-server/0x0402.md)

## 隔离自动验证

`dotnet build Server/86JP.Server.slnx` 通过，0 警告、0 错误。现有定向回归共 255 项通过、0 失败、0 跳过。Application 177 项、Protocol 68 项、Infrastructure 9 项、Networking 1 项。Networking 由夹具分配本机空闲端口。另用本地临时夹具做 1 项 #234 特征复现，通过后移除临时源文件。构建产物、SQLite 夹具、反汇编和测试日志均在本任务目录内，现行 PVF、A21 EXE、字符串和登记镜像仅读取。运行实机的原 #421 环境未参与验证。

收割断线候选用同一事务内的角色归属查询预检双方收件资格。该查询由邮件领域同样用来排除软删除角色。配偶不存在时在收获登记和发信前返回原生拒绝。Application 婚姻及婚房 178 项通过，包含同连接连续两次 `0402`、精确回包、无关闭、无树或邮件变更，以及正常双份奖励和非业务异常回滚。候选的原生提示仍待复测。

删角联动候选通过 Application 262 项及 Protocol 68 项定向测试，Release Host 发布成功。验证范围包括婚姻阶段转换、删角与关系回滚、订婚及已婚双方占用释放、在线空态与婚房退出、离线快照、旧房资产保留、婚礼任务清理及准备中婚礼一次性退款。隔离 A21 门禁与 5 个回环监听已验证，专用快照通过 SQLite 完整性和外键检查。

## 待实机

1. 用 A、B 已婚测试角色和路人 C，在具备原生路径的隔离参照环境记录三端 `03DD`。先分别进同区及切区，再区分直接看名牌、打开资料、加好友和组队。保存对象创建前后的帧序，换戒指等级或家具档再对照显示和属性。随后用 `03D2` 场景核对三端旧状态何时消失。
2. 用可复原的已婚测试数据分别跑强制离婚双方在线、配偶离线，及协议拒绝、超时、同意和余额不足。保留双方 `03F0/03F1`、`03CD/03CE`、`03D2/03D0` 及库存、任务和地图帧。逐次比较双方金币、婚房访问、属性、仓库、家具、树、胶囊和心意点，再重登并跨日界验证。
3. 收割拒绝候选使用仍保有旧孤立关系的 `players-421-followup.db`。用 A 进入婚房并收割两次，验证两次都显示配偶信息找不到且连接仍可用，再检查成熟度、收获账和邮件均未变。
