# A21 消耗疲劳累计领奖

适用 [#523](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/523)，[总单 #547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 18 项。Issue 开放、无评论、无登记依赖。远端 `main` 核对为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。首版在 `task/a21-activity-523`，继承该基线与取证提交 `b0920c439`。

## 首版玩家流程

1. GM 在活动页配置并启用「消耗疲劳累计领奖」，有效期包含当前时刻。默认 80 点、物品 `10089840` × 1，活动出厂关闭。GM 可配置门槛 1–10000、可邮寄堆叠物品及数量 1–1000（同时受单个附件堆叠上限约束）。
2. 选角后在活动日历查看说明。城镇普通聊天输入 `!fatigue`，由服务器私下回复账号当日进度。参与资格随所选角色的现有地下城准入，活动没有额外等级或任务要求。
3. 进副本消耗疲劳。活动只累加有效期内账本实际扣掉的点数，包括正常入场、首次新房和实际扣点的竞技地下城轮次。无需通关。免疲劳或零实扣的路径增加 0。疲劳恢复保留已经累计的进度，烧疲劳按实扣计。启用前花掉的点数不计入。
4. 达标后回城，在普通聊天输入 `!fatigue claim`。领取记录与发信同事务提交，奖励到发起领取的角色邮箱。每个账号在同一期次和游戏日只可领一次，切换角色、重复发送和重登均共用领取记录。默认日切为本服游戏日 06:00（UTC+8）。改期或停用再启用保留同一期次的记录，新期次使用自己的进度。期满即停止累计和领取。已发邮件按邮箱规则处理。
5. 默认参数与 dev PVF 一致时，选角和活动刷新在 `0x006C` 下发[底部图标身份 `156`](../../../protocol/game/server-to-client/NOTI-0x006C.md#疲劳累计领奖-hud523)，同时保留本服日历说明 `30523`。点底部图标打开原生窗口，原生进度与领取继续使用 `0x0239` 和 `0x0281`。达标未领时回城有聊天提示，不代领、不额外修改原生锁定字段。停用、期满或改动门槛及奖品配置时不再下发原生图标身份；自定义规则仅保留聊天领取。图标实机可见性和达标后的开窗仍待验证。

这是本服候选运营规则。A21 提供 80 点、奖励物品、确认请求和状态消费路径。账号参与与 06:00 重置的选择参考 2016 年日服桜タイム，同期报道也记载该期按消耗疲劳领奖。2014 年日服每日任务曾提供跨角色接续并排除特殊副本的另一套口径。本轮检索官方公告、同期报道及活动录像索引，未找到能绑定当前 A21 单档 EVT 的实录。 [桜タイム公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7104) · [同期发布报道](https://www.4gamer.net/games/030/G003013/20160316112/) · [2014 年每日任务公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=5753)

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

## 接线与数据归属

**CurrentImplementation（任务分支）**。[疲劳账本](../../../Server/src/Dfo.Server.Application/Characters/CharacterFatigueDomainService.cs) 发布同事务的实际正扣点，活动订阅者通过角色所属账号累计到独立账本。从 schema 63 到 64 只新增 `event_fatigue_reward`。领取键为账号、期次和游戏日，消费进度及收件角色 ID 随业务事务提交。发信复用系统邮件物品投递，不占用当时的背包槽位。[托管活动](../../ManagedEvents.md) 负责启停、有限期和新期次。协议参与者复用选角、回城和活动刷新锚点。聊天入口和原生请求共用 [领取用例](../../../Server/src/Dfo.Server.Application/Events/Features/FatigueReward/FatigueRewardDomainService.cs)。

**Unknown（原服）**。A21 当前发布条件、地图边界、重置和邮件线序尚无同版实帧。候选的默认 ACK 和通知顺序按客户端定点消费选择，实机验收后可修正。

## 实机取证与验收

默认 dev PVF 的 `ui/event/informationbuttoninfo.evn` 缺按钮 `66`。底部入口验收时，服务端与客户端需配对使用派生 PVF。用 `dotnet run --project Tool/PvfFatigueRewardHudPatch -c Release -- <源PVF> <新PVF>` 生成后，在专用 ClientStore 登记。该补丁只添加按钮定义，复用通用活动图片，历史用图待查。79/80 状态下的图标缺失与内存证据见 [HUD 协议记录](../../../protocol/game/server-to-client/NOTI-0x006C.md#疲劳累计领奖-hud523)。

派生 PVF 已实机确认能在 79/80 从底部图标进入窗口。1123 达到 81 点并回城后，客户端收到新进度并按原生逻辑隐藏图标。默认参数下从活动日历选择「消耗疲劳累计领奖」可测试原生开窗及领奖。验收此路径时，先保留未领奖状态，观察窗口数值、领奖按钮和邮箱。

1. 用户安排后，从本分支构建 Host，使用独立 DB、空闲端口和 dev PVF，`ClientStore` 创建指向隔离服的 `trace` 客户端。新建测试库直接使用 schema 64。若演练使用 v63 的离线测试副本，先用仓库 `Tool/DbMigrate` 迁移。准备账号的角色 A、B 和另一账号角色 C。
2. GM 活动页将门槛设为 **2**，物品 `10089840` × 1。配置有效期并启用。A 在城镇输入 `!fatigue` 和 `!fatigue claim`，确认 0/2、无邮件。进耗疲劳图并首次进入下一房，回城查到 2/2。可用一次重访和一张免疲劳图对照。确认普通状态查询不发奖。
3. 回选角进 B，确认仍是 2/2，在城镇输 `!fatigue claim`，从 B 邮箱收一封带附件的奖励信，A 邮箱没有该奖励。用 B、A 各重试一次，重登再确认。C 显示自己的 0/2。另测停用时拒领、再启用同一期仍无重复发奖。
4. 另建测试期次，恢复默认 80/10089840/1。先在 **79/80** 看底部活动图标，点开确认可显示进度但不可领。再进图实际消耗 1 点、回城，分别记录图标是否保留、窗口是否打开。可触达原生窗口时点击确认，留 `CMD 0x0281` 双向及对应的进度、邮件线序；否则记录界面状态，再沿聊天入口结算。最后停用活动，观察下次刷新或重登后图标是否消失。
5. 用隔离游戏时钟在日切前后重复查询、领取和邮箱对账，或安排跨 06:00 的同账号测试。记录 A21 客户端构建、PVF 哈希、频道、地图、动作、时间和请求序号。

## 本地复现

- HUD 接线回归直接读取隔离宿主发出的 `0x006C`：默认参数开放时有 `156` 无详情行及 `30523` 日历行；在线自定义数量时移除 `156`，恢复默认时重新出现，停用时移除两行。使用 dev PVF 的托管活动及类型清单回归有 72 项通过、1 项跳过；另 1 项成长装备强化券失败在修改前的独立快照 `e3a002756` 同样复现，未纳入本活动改动。
- `dotnet build Tool/PvfProbe/PvfProbe.csproj -c Release`，三份档案分别执行 `PvfProbe dump event/fatigueusereward.evt` 与 `PvfProbe dump event/usedfatiguegiveitem.evt`，dev 再执行 `PvfProbe lst stackable/stackable.lst 10089840`。
- 用 Capstone x86 在登记镜像按上述 RVA 复核构包、应答、通知和窗口门槛。用 `mail_elf.py asm` / `calls` 复核 70 对照函数。
- 隔离宿主验收使用 `dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --filter 'FullyQualifiedName~FatigueRewardFlowTests|FullyQualifiedName~ManagedEvent'`，36 项通过。用例通过 GM HTTP 启用、调用实际副本入场扣点、按注册表解码并派发原生与聊天领取、编码下行和查询 SQLite 邮箱。覆盖换角色、次日、同账号防重、未达标、拒绝非城镇领取、活动结束及扣费和领取回滚。
- dev PVF 下 Application 疲劳回归 84 项通过，Protocol 疲劳与聊天回归 83 项通过，DbMigrate 全套 88 项通过，GM 前端 202 项通过且构建成功。
- 本轮相对链接检查和协议对账自测通过。全仓协议对账器仍无法解析部分 C# 消息注册，基线为 833 条报告，任务分支为 834 条，新增的一条是本活动的入站注册。宿主用例按 `01:0281` 查到唯一注册，验证了空体解码、派发和应答。

## 2026-12-10 ??????

- #523 ?????????????????????????? PVF ???????????? NPC??? [???? NPC ????](../../TownEventNpcVisibility.md)????????? NPC ???????????? NPC?
- ? #530 ?????????? SQLite backup API ???????? v88 ? v92?`quick_check=ok`??? 1123?ID 2??? ID 4?86 ????????????????????????????????
- Host PID 51088??? 127.0.0.1 ? 52301/52311/52380/52381??? ClientStore ? Client-523 ?? `E:/Project/DNF/isolated-labs/a21-523/`?PVF ? Host ????????? Gate ???????GM ?? 30523 ????80 ??10089840 ? 1????????????? `artifacts/a21-activity-523/live/`?
- ??? Host ??????????0 ???0 ??????????? 14 ????????????????????SQLite ?? 4 ???????? 117 ?????? A21 ???
