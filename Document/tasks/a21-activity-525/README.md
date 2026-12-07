# A21 跳级／直升活动建角（#525）

[Issue #525](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/525) 对应
[活动队列 #547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 45 项。
**处置为暂不实现，保留探索记录。** 平台的普通角色初始化已可配置起始等级。隔离实机按该设置创建了
70 级角色。专用活动的账号资格、职业重选和阶段奖励留待同版样本验证。

## A21 玩家流程和缺口

| 环节 | 已知证据 | 待补证据 |
|---|---|---|
| 显示入口和资格 | **ClientStatic**。[`NOTI 0x01CC`](../../../protocol/game/server-to-client/NOTI-0x01CC.md#a21-活动建角资料) 接收标志和计数行，建角界面读取该列表。[`NOTI 0x02DF`](../../../protocol/game/server-to-client/NOTI-0x02DF.md#a21-条件读取) 更新另一个建角相关客户端对象。 | 同版选角／建角界面的按钮、通知时点、地区或频道限制、账号分群，以及标志和行值的含义。 |
| 选择职业并创建 | **ClientStatic**。活动资料关联的界面有自己的 [`CMD 0x0005` 构包分支](../../../protocol/game/client-to-server/0x0005.md#a21-活动建角相关构包点)，发送职业、名字和界面选择。特定成功分支还构造 [`CMD 0x02B2`](../../../protocol/game/client-to-server/0x02B2.md#a21-建角成功后的构包分支)。 | 活动可用职业与分支、账号额度在建角或确认后的消费点、`0x0005` 成功正文及名单刷新顺序。 |
| 重选 | **ClientStatic**。[`CMD 0x0324`](../../../protocol/game/client-to-server/0x0324.md#a21-重选确认与应答) 有独立确认回调，初始化值给出 `FF` 候选。客户端有四条专用失败提示。 | 真实请求值及定位语义、允许重选的状态与次数、成功是更新原角色还是替换角色、原资产与资格如何处理。 |
| 落地与发奖 | **ContentStatic**。同版 PVF 有 20 级建角配置，以及另一份 55 级和阶段奖配置，详见下节。 | 哪个活动版本绑定这套入口、最终等级／职业／觉醒、初始金币装备技能和任务、奖励进入库存或邮箱的时点，以及重登对账。 |

**WireCaptured / ClientVerified 待取证**。检索了协议页和样本目录、
`ClientEvidence/index.json`，以及 `ClientEvidence/traces` 中可按帧号或活动名搜索的文本记录。
未找到本活动的成功样本。界面、发送时点和落库行为均待实机确认。

## 取证来源

### A21 客户端和 PVF

- **ClientStatic**。指令复核使用 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`，
  SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。
  协议页地址均为 RVA，绝对指针另标 VA。读写原语见 [A21 普查锚点](../../../protocol/patterns/data/probes/a21-census-anchors.md)。
- **ContentStatic**。用 `Tool/PvfProbe` 的 `files jumping` 和逐文件 `dump` 核对
  `ClientStore/mounts/dev/content/Script.pvf`（SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`）
  及 `DNFClient-A21-upstream/Script.pvf`（`8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`）。
  两包均有跳级弹窗与 2015 活动界面的资源条目。下列有业务含义的脚本读值一致。

| 文件 | 声明及边界 |
|---|---|
| `event/jumpingcharacter.evt` | 可建数量 1、起始等级 20，排除黑暗武士和缔造者。数量的账号归属与消费时机仍待线证。 |
| `event/jumpingjumpingrev.evt` | 等级 55，起始奖励物品 `10151805 × 1`。随后按新手／回归与普通用户区分 56–75 级奖励。没有证据表明这份配置与 20 级建角同期开启，或由两条通知中的哪条选择。 |
| `etc/eventcharacter/chn_jumping_character_event.etc`、`event/chn_event/chn_jumping_character_event.evt` | 国服路径另有条件和 20 级设定。两份 `eventcharacter.lst` 只登记 `40_event_character`，没有登记该国服条目。文件存在只能证明资源保留。 |
| `n_quest/event/13_jumping_pre_event.qst` | 文件表条目为 0 字节。当前没有从该条目取得前置任务规则。 |

韩服官方 2015 年补发公告记载了首期自 11 月 12 日起的新账号建跳级角色、达到 56 级领奖。
这一日期与 PVF 中 `20151112_jumpingevent` 目录名相合，给出了 55 级配置的地区线索。
日服 A21 的开关和值仍待同版证据。后来的日服 2021 年活动提供选角和活动界面入口，职业重选限次，
初始等级已提升到 100 级。[2015 年韩服公告](https://df.nexon.com/community/news/notice/194993) ·
[2021 年日服活动公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=11876)

### 70 参照

**70Reference / High**。本地 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，
SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。
在 ELF 符号表查 `Jumping`、`JumpCharacter`、`RemakeJump`，并追到下列调用点（ELF VA）。

- `Dispatcher_AradJumpingCharacter::dispatch_sig`（`0x0819F1EC`）取得当前角色、读取多个字段，
  经 `checkWorkState`（`0x0819F44C`）检查安全状态、当前角色级别与物品槽。拒绝使用 CMD `0x0249`。
- `Arad_INTER_kAradJumpingCharacter::dispatch_sig`（`0x081999F2`）对当前角色扣物品、
  更新等级与转职、同步技能、处理主线任务与经验。随后 `sendHelperBox`（`0x0819973E`）
  按职业和脚本选物品，借 `ReqDBSendNewSystemMail` 发邮件。
- 这一流程依赖已存在的角色和库存，属于券触发的成长机制。该检索范围没有找到同样的
  选角资格通知、建角尾字段或职业重选实现。70 的准入、券值、等级与发奖时点不能用于裁定 A21 建角。

### ServerS4A21 与第三方上游

**上游参照**。本地 `ServerS4A21@5ea893b` 的 `PacketTypesA21.cs` 有
`NOTI 0x01CC`、`NOTI 0x02DF`、`CMD 0x0324` 及 `USE_JUMPING_CHAR_TICKET 0x03A1` 枚举。
搜索 `Server/DfoServer`、`Docs` 中这些名称及相关键，专用协议只找到枚举用途。
`GameProtocolHandler.cs` 中 `0x0005` 接 `CharacterSelectHandler.Handle_ENUM_CMDPACKET_CREATE_CHARACTER`，
其消费职业和名字，建 1 级、无转职角色，随后走普通初始化、ACK 和名单。也检查了
`Research/third-party-s4a21-v3.3/decompiled`，相关名字同样只见枚举，无可复用活动处理器。

## 主线覆盖及实机对照

**CurrentImplementation**。本服 [普通建角 CMD](../../../Server/src/Dfo.Server.Protocol/Game/CreateCharacter/GameCreateCharacterCommand.cs)
已有账号独占、事务内建角和提交后名单更新，复用 [角色名单领域服务](../../../Server/src/Dfo.Server.Application/Characters/CharacterRosterDomainService.cs)
分配槽位并校验名字。普通建角解码忽略名字后的尾字段。主线没有活动资格持久化、活动起始角色与资产、
重选命令或两条活动通知。

**ClientVerified（普通建角）**。2026-12-07 在隔离环境的 CH10 普通建角界面创建角色。
服务端记录建角成功，隔离 SQLite 的角色初始化配置 `initialization_settings` 设为 `Level=70`，
新角色落库为 70 级。该账号没有活动资格消费记录。活动入口、资格消耗、角色重选
及阶段奖励仍缺同版实机证据。

## 后续取证条件

1. 先找一套 **已知能开放该活动**的同版 A21 环境或历史双向明文帧。测试时使用 ClientStore
   生成的 trace 客户端和隔离账号。开启时从 Game 登录、到达选角屏和点击建角前就采集。
   记录客户端与 PVF 哈希、服务器和频道、活动开关、资格类型及同一账号现有角色数。
2. 首先只进入界面，对照开关关闭、符合资格、资格已用三个账号状态。采活动通知的命令族、
   type、完整 body、先后顺序及界面可达性。分别确认两条 NOTI 对入口、职业选项与可选状态的影响。
3. 用符合资格的账号走原生建角。保留 `CMD 0x0005` 全尾部、成功／拒绝响应、名单和
   `CMD 0x02B2`（若有）的完整链路。建成后记录角色 ID、等级与经验、职业和觉醒、技能、
   任务、金币、装备与邮箱。再尝试建第二个、换频道和正常退出重登，核对额度消费点和持久化。
4. 用可丢弃的隔离角色尝试重选。先取消，再确认，采 `CMD 0x0324` 的正文和回执。
   对照同账号未完成角色、完成角色和普通角色，核对角色 ID、职业、已有资产、剩余资格
   与名单刷新的变化。若可重复重选，记录首笔、末次及超限提示。
5. 若取得上述证据并重新立项，沿同一路径复测重复发送、失败后重试、换频道和重登，
   逐项对账资格、角色与奖励，再做一次普通建角回归。

## 本地验证

- `PvfProbe` 构建通过，两份 PVF 的专项条目已对读。
- 普通角色生命周期相关 79 项自动回归通过。协议 25 项、角色领域及命令 39 项、SQLite 15 项。
  这些测试覆盖已有普通角色入口。实机对照见上节。
- 新增的本地链接和标题锚点校验通过。`git diff --check` 通过。
  早期取证时，全量协议对账器在当时的基线和取证分支上均报告 833 项失败，当时未解析到入站注册。
