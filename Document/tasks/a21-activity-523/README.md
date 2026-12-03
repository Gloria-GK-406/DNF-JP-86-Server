# A21 消耗疲劳累计领奖

适用 [#523](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/523)，[总单 #547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 18 项。核对时 Issue 开放、无评论、无登记依赖。远端 `main` 与本地起点均为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。Issue 时间线只有标签和总单引用。检索远端分支、PR 与本地任务分支历史，未见 #523 的交付或需要集成的前序提交。

## A21 客户端与内容

**ClientStatic / Confirmed**。A21 `DNF.exe` SHA-256 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`，复核镜像 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，基址 `0x00400000`。活动对象 `RVA 0x00AB9F50` 同时注册进度和领取应答。`0x00AB9FE0` 加载字串 VA `0x031F089C`，按 `0x023BACC0` 的字串解码路径得到 `Event/FatigueUseReward.evt`，`0x025C2F10` 的解析器读取阈值、物品及数量等配置。参见 [领取请求与应答](../../../protocol/game/client-to-server/0x0281.md#a21-原生领取请求与应答) 和 [进度及领取状态](../../../protocol/game/server-to-client/NOTI-0x0239.md#a21-累计进度与领取状态)。

三份 PVF 的两份脚本值一致，当前 dev 档案 SHA-256 为 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。参照客户端档案为 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`，ServerS4A21 构建目录参照档案为 `E0F24B1C7F33E6DF1CD82CFA4A709A2CDF4EF9D44BB30BF21277760C34CFB3F4`。

| 来源 | 确认内容与范围 |
| --- | --- |
| `event/fatigueusereward.evt` | A21 领奖对象读取本脚本。参照内容声明一档 80 点、物品 `10089840` × 1，并配置邮件标题和正文键。`10089840` 可由 `stackable/stackable.lst` 解析，为账号绑定材料。物品的绑定类型无法裁定活动进度或领取归属 |
| `ui/event/fatigueusereward/eventpopup.xui` | dev 档案存在专用窗口资源。窗口 `0xE4` 的开窗分支和确认路径见协议页 |
| `event/usedfatiguegiveitem.evt` | 另一份活动声明。表名 `event_1412_christmas_fatigue_reward`，门槛 100，`user type=0`、`fatigue accelerate use=1`、`max reward count=1`、`enable fatigue use only start=0`、`daily reset=0`。邮件块声明 `letter only=1`，`detail` 前四个数值为 0。未发现 A21 `0x0281` 共用该声明的证据 |
| 日服官方 2016-03-16 桜タイム | 历史期次为账号参加、30/60/90/120 四档、每天 06:00 带领取档位一起重置。前三档依次为代币、品级调整箱、一次强化机的随机箱，第四档为徽章充能石。公告未给协议号或 A21 构建标识。本期资料不能填补 80 点单档脚本的日切或账号规则。 [日服官方公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7104) |

**WireCaptured / ClientVerified**：在仓库协议样本、协议 traces 和 `ClientEvidence/traces` 按方向、帧族、opcode 与活动名检索，未找到本活动的配对帧或验收。普通疲劳、疲劳秘药及同号称号 CMD 皆有各自协议记录。

## 70 与 ServerS4A21 对照

**70Reference**。社区台服 70 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。用仓内 [`mail_elf.py`](../../outputs/mail-system-investigation/mail_elf.py) 查看符号、指令与调用：

- 旧 `importUsedFatigueGiveItemEventScript`（`0x0898491B`）与 `CUsedFatigueGiveItem` 对应 `usedfatiguegiveitem` 一族。`CUser::FatigueUp` 在 `0x08655F33` 调用 `CEventScriptMng::send_gift_fatigue_item`（`0x0810C1EA`）。该方法经过活动门槛和 `verifyApplyUser` 的职业及用户类型过滤，增加活动计数 `IncCurCharacUsedGiftFatigueQuantity` 后调用 `sendEventItemFromFatigue`（`0x081105F6`）。该函数检查跨过的阈值并调用 `process_action_send_mail`。70 在扣点时自动发信，A21 `0x0281` 由玩家确认发送领取请求。
- `DB_LoadEtc::LoadUsedGiftFatigueInfo`（`0x08406810`）与 `DB_UpdateUserGiftFatigueQuantity::dispatch`（`0x08441D1C`）读取该活动的角色维度开关，按不同 SQL 路径处理；`GameWorld::ResetAllFatigue`（`0x086CC3EC`）有清理活动计数的分支。这些是旧活动的存储和重置线索。符号检索未找到对应 A21 `0x0281` 的原生领取 dispatcher，`UsedFatigueRewardItem` 同名结构只见解析和查找线索。

**上游参照**。`ServerS4A21@5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `Server/DfoServer` 在 `Network/Core/PacketTypes*.cs` 声明 `CMD 0x0281` 与 `NOTI 0x0239`，在 `Network/Protocol/GameProtocolHandler.cs`、`Network/Handlers`、`Game/Events` 和 SQLite 迁移中未找到对应领奖、计数、邮件或活动登记。该上游 `CMD 0x0239` 的 handler 是称号外观。旧单体 `E:/Project/86JP@25e6f0af600b32e550a9126fff5758b602f42ce4` 的同名 C# 搜索同样只命中枚举。

## 主线与实施边界

**CurrentImplementation**。主线已有 [活动声明和客户端投影](../../ManagedEvents.md)、[疲劳账本](../../../Server/src/Dfo.Server.Application/Characters/CharacterFatigueDomainService.cs) 与 [地下城扣点边界](../../../Server/src/Dfo.Server.Application/World/DungeonVisitDomainService.cs)。进副本和首次进入新房按副本规则扣点，重访与免扣不增加扣点，退款不撤销 `ConsumedToday`。基线没有该活动声明、计量、领奖或对应协议注册。

**Unknown**。资格、合格地图与扣点口径，账号和角色的累计／收件归属，日切及期次边界，符合阈值时的原生入口、通知顺序和邮件结算。这些会改变奖励归属和次数。当前交付落在静态协议取证与实机步骤，等待同版活动线证或明确选定的运营规则后接入生产。

接入时用独立托管活动管理有效期，复用选角、回城及在线刷新锚点。先证实活动累计是否与通用 `ConsumedToday` 口径相同。若需按有效期或地图独立累计，从实际事务扣点记录合格增量，按已证主体和周期建活动进度。领奖在同一写事务校验会话、期次、阈值与领奖键，用已有邮件能力结算。领取记录与邮件一起提交，拒绝和重放不给资产。客户端状态同步由协议参与者和投递边界负责。跨角色、重登及跨日的行为以证据确定的周期和归属为准。

## 实机取证与验收

1. 优先使用有该活动生效记录的同版 A21 参照服或历史 trace。若只有本仓隔离服，先用 `ClientStore` 建独立 `trace` 客户端和测试账号，配置隔离 DB、端口及日志。可用单变量下发夹具对 `NOTI 0x0239` 测 `(79,0)`、`(80,0)`、`(80,1)`，每组从干净会话进入。比较选角后、回城时和开窗后的进度、控件和自动弹窗。夹具用来验证客户端消费路径，原服活动 ID、上线时机和第二字段业务值仍需原服证据。
2. 保留同一会话的场景和双向线序，记录 `NOTI 0x006C` 活动登记、`NOTI 0x0239` 进度、点击确认后的 `CMD 0x0281` 上下行，以及邮件到达和邮箱查询。附客户端构建及 PVF 哈希、频道、地图、动作、游戏日和请求序号。对照时区记录实际触发时刻。先过正常入口，补测 79、80、收到奖励、重复点击／重放、重登和换频道。
3. 找到原服可用期次后，用同账号角色 A/B 及另一账号角色 C。逐次进入和退出普通图、首次新房、重访、免疲劳图、开疲劳燃烧和使用恢复药，记录实际扣点及活动增量。另测门槛前后的资格、活动关闭和期满。通过 A/B 的分段扣点和交替请求判断归属，C 用于确认账号隔离。
4. 在确认的游戏日边界两侧复查未领进度、已领状态与邮件，再测试下一期。生产候选接线后补齐自动集成覆盖，包括不合资格、事务回滚、并发领取、跨角色、重连及重放，逐笔对账领取记录和资产。A21 实机以原生入口可操作、应答和界面一致、奖励邮件一次到账为准。

## 本地复现

- `dotnet build Tool/PvfProbe/PvfProbe.csproj -c Release`，三份档案分别执行 `PvfProbe dump event/fatigueusereward.evt` 与 `PvfProbe dump event/usedfatiguegiveitem.evt`，dev 再执行 `PvfProbe lst stackable/stackable.lst 10089840`。
- 用 Capstone x86 在登记镜像按上述 RVA 复核构包、应答、通知和窗口门槛。用 `mail_elf.py asm` / `calls` 复核 70 对照函数。
- 设置 `PVF_ARCHIVE_PATH` 指向 dev 档案，对 Application 与 Protocol 测试项目运行 `dotnet test -c Release --filter 'FullyQualifiedName~Fatigue'`。既有疲劳和相关用例分别通过 84 项和 14 项，均为 0 跳过。#523 的活动业务仍待实机取证。
- 本轮引用与锚点检查通过。全仓协议对账脚本只扫描 Protocol 项目并从常量声明解析消息身份，当前入站身份来自 Data 项目的枚举。使用主线 catalog 和本分支 catalog 各运行一次，均报告 833 项，退出码与完整输出一致。
