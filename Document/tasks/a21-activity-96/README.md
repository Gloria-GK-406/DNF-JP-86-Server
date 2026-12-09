# A21 宾果取证与验收

[#96 宾果](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/96) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 25 项，属 M27。2026-12-04 读回为 OPEN，无评论、合入 PR 或登记的阻塞依赖。任务分支 `task/a21-activity-96` 原基于 `main@6352d39b2`，2026-12-09 变基到 `origin/main@b6e6574a4`。本地首版使用普通聊天作为玩家入口，真实 A21 测试待安排。

原生棋盘候选、隔离实机状态和复验步骤见 [原生接入](native.md)。本页以下保留文字盘规则与版本取证。

## 首版规则与入口

1. GM 在「托管活动 → 宾果」设有效期，调整每日箱数和单档金币，再启用活动。默认关闭，默认每日 3 箱、每档 1,000 金币。配置范围分别为 1–30 和 1–100,000。数值修改适用于之后的结算或领取，已发邮件以实际金额为准。新建期次生成独立进度。
2. 玩家在普通聊天输入 `!bingo`。只有自己看到 3×3 棋盘、虚拟箱余额、当日任务进度、连线与已领奖档位。首次查看或首次记有效通关时生成棋盘，1–50 互异，五个数字区间各至少有一格。
3. 每个账号完成一场符合适正等级的普通疲劳副本结算，获得一个虚拟箱并推进当日任务，直到达到配置上限。资格复用现有适正等级判定。练习、非普通玩法、无疲劳地图和未参与通关的角色不计。组队按各自角色的有效结算及账号归属计数，一个账号同一场最多记一次。
4. 用 `!bingo open 1` 至 `!bingo open 5` 选择 1–10、11–20、21–30、31–40 或 41–50。服务端从所选区间的未标记格中随机落一格。该段已无可标记格时不扣箱。`*` 表示已标记。横、竖及两条对角线共八线。
5. 用 `!bingo claim 1` 至 `!bingo claim 8` 领取指定档。达到对应线数即可领，每档每棋盘各一次。邮件发给请求角色，存留 15 天。关活动后停发箱、开箱和新领取，已有邮件继续由邮箱处理。
6. 账号、期次、周共同定位棋盘。重登或换同账号角色后，输入 `!bingo` 恢复同一进度，无单独窗口会话。虚拟箱和日任务在服务器配置的游戏日重置时间清空（默认 UTC+8 06:00），每周三游戏日开始换盘。重放同一网络序号会被忽略。

此版的 3×3 盘、无重复落格、通关虚拟箱和金币额度均为候选设计。历史实体掉落、NPC 换箱和收集任务、中央猜数、手动重置及原生宾果面板待实机反馈后再决定接入范围。

## 隔离演练与实机步骤

1. 在独立测试实例使用空库或经 `Tool/DbMigrate` 升级到 v88 的副本。使用 ClientStore 的 A21 trace 客户端连接该实例。新建两个账号，第一账号准备两个角色。先用普通聊天输入 `!bingo`，应只收到关闭提示。
2. 在 GM 配置并启用宾果。快速演练将上限设为 9，并设置易核对的每档金额。第一角色再输入 `!bingo`。另一账号在同一城镇不应看到宾果回复，自己打开时有独立进度。
3. 清一次适正普通副本并完成成绩结算，回城输入 `!bingo` 看箱和日任务各增 1。与练习、越级或其他非适正副本比较。组队时分别完成两名参与者的结算，再比较两账号的状态。
4. 重复有效通关，获得足够箱子。看棋盘第一行数字所在区间，用 `!bingo open <档>` 逐个标记对应区间。若同区间抽中该行以外的格，可继续开这一档。观察只扣一个虚拟箱，满段时不扣。无箱、错误档位和未达线领取应被拒绝。
5. 至少一线后输 `!bingo claim 1`，从玩家邮箱取金币。重复领取、返回选角再进、断线重登、换同账号另一个角色后复验。第二账号仍不能继承棋盘或奖励。调整隔离时钟跨游戏日及周三重置时，检查箱、棋盘和已发邮件各自的行为。

服务端入口见 [BingoChat](../../../Server/src/Dfo.Server.Protocol/Game/SendChat/BingoChat.cs)，普通副本结算与领取均调用 [BingoDomainService](../../../Server/src/Dfo.Server.Application/Events/Features/Bingo/BingoDomainService.cs)。盘面按账号/期次/周保存，落格与减箱同事务，领奖标记与系统邮件同事务。收件人与请求者绑定，出站使用仅本人的系统聊天通知和原邮箱投影。

从服务端仓根运行这条演练。夹具自行使用空闲端口和临时 SQLite，通过 TCP 登录、送成绩帧和聊天帧，检查实际的棋盘、邮件及换角结果。副本交战和 A21 界面由用户实机补验。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/tests/Dfo.Server.Networking.Tests -c Release --artifacts-path Server/artifacts/a21-activity-96/implementation --filter 'FullyQualifiedName~BingoWireTests'
```

隔离回归使用 dev PVF，选中的 3,143 项通过，覆盖宾果 TCP 闭环、活动基线、数据库迁移和聊天。另有一项写死旧奖励 ID 的周签到测试，用 upstream-ref PVF 单独通过。GM 前端 202 项通过且构建成功。现有 dungeon 内容解析器会拒绝 upstream-ref 部分早期副本的重复难度字段，宾果 TCP 演练使用 dev 档案。

## 日服历史规则与 A21 玩家路径

| 步骤 | 2016-08-17 至 2016-09-07 日服活动 | 当前 A21 证据和待确认点 |
| --- | --- | --- |
| 参与和资格 | 活动图标打开棋盘。符合条件的适正地下城掉落五档箱子。活动 NPC 在赛丽亚房间提供换箱和每日任务 | **ClientStatic** 确认棋盘窗口 `0xD8` 及原生打开分支。活动图标启用数据、NPC/任务表、准确掉落资格与概率仍为 **Unknown** |
| 棋盘和落格 | 同账号共享棋盘。箱子各覆盖 1–50 中连续十个数字，可从物品栏或棋盘使用，开出数字立即标记对应格 | **ClientStatic** 已确认快照和标记数据写入同一标记位集合。**ContentStatic** 有五档候选箱子。首帧线序、版本选择、重复数字和组队掉落归属待采 |
| 每日任务和猜数 | NPC 每日任务收集五类箱子各五个。棋盘中心另有每日更换答案的猜数，可反复尝试至正确 | **ClientStatic** 确认猜数请求写一个 `u32`，成功回调应用标记。任务登记、交付、两个动作是否在同一启用条件下可用待采 |
| 连线和发奖 | 横、竖、斜成线，活动公布 1–8 线阶段奖励，经邮件投递，邮件保留 15 天 | **ClientStatic** 确认独立空体领奖请求及成功回调。各阶段可领条件、多线同时达成、领奖回执与邮件线序待采 |
| 退出、拒绝和重置 | 棋盘按账号共享，每周三 06:00 自动重置。适正地下城累计 100 次可每周手动重置一次。箱子每日 06:00 清除，新棋盘从第一线重新计奖 | **ClientStatic** 确认手动重置成功会清客户端标记和领奖显示状态。退出、断线、拒绝码、周切换和同账号换角色恢复需实机验证 |

日服公告是该历史期次的运营规则。来源为 [Nexon 活动公告 7509](https://arad.nexon.co.jp/news/notice_view.aspx?no=7509) 及其所链的 [适正地下城排除项 6901](https://arad.nexon.co.jp/news/notice_view.aspx?no=6901)。公告所列活动期次与本地客户端和 PVF 的实际启用关系仍需核对。

## 三方证据

### A21 客户端与内容

- **ClientStatic / Confirmed**。在 b1 PE `E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8` 中，以 RVA 对照 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`（`9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`），14 个相关处理、转换和打开窗口代码段字节一致。窗口打开调用见 `0x00F9926A–0x00F99289` 和 `0x00EB9428–0x00EB943E`。另一条路径在 `0x012064B6–0x01206519` 设活动界面状态后打开同一窗口并设置模式。静态确认的是入口分支存在。图标绑定和正常服触发条件仍为 **Unknown**。
- **ClientStatic / Confirmed**。见 [协议清单](../../../protocol/catalog.md#a21-宾果96候选待实机)。盘面快照在接受长度分支读取 103 字节，标记通知和猜数成功响应复用标记位转换。印章相关消息有独立状态变化。各消息归属哪一期、上线启用字段和失败协议仍需线证。
- **ContentStatic / Confirmed**。用 `PvfProbe files bingo` 和 `dump` 比对三个档案。每个档案都有 172 个路径命中，三个 EVT 的探针输出逐一相同。规则表的作用域仍需由运行时引用或线证确认。

  | 档案 | SHA-256 |
  | --- | --- |
  | ClientStore dev | `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2` |
  | ClientStore release | `E1F3A25C93502708D499283CF7A6B8840EDB39C354CEB09CCB9E1133F3C123F2` |
  | A21 upstream-ref | `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7` |

  - `stackable/stackable.lst` 登记了 `stackable/event/bingo/` 下的 `10000104–10000108`，其 `[bingo]` 参数依次是 `10, 20, 30, 40, 50`。这与历史五档范围上界吻合，是日服期次的候选绑定。具体掉落、交换、消耗和原生触发仍为 **Unknown**。
  - `event/bingoevent.evt` 的 `[use item]` 指向 `10004752–10004754`，索引解析到 `chn_event_big_bingo_2015`，其中一个为 `[bingo] 50`，另外两个为 `[bingo stamp]`。`[reward]` 与 `[bingo_reward]` 分别声明 7 和 8 档。此表和五档箱子存在版本差异，当前证据不足以套用其棋盘、答案或奖励。
  - `event/chn_bingoevent.evt` 有 4 档奖励，保留 `[board]` 和 `[mission]` 段。另一个 `event/chn_event/chn_bingoevent2nd.evt` 用 `490002711–490002715`。`npc/npc.lst` 的 `3022` 与 `itemshop/itemshop.lst` 的 `105` 对应的商店售 `490002721–490002726`。这里的 NPC／店铺可绑定到数字解密系列。主 `n_quest/quest.lst` 未见以 Bingo 或 Memet 命名的路径，此检索未排除通用任务文件名。界面目录还保留普通、国服和二期 XUI。
- **WireCaptured / ClientVerified / Unknown**。查了仓库协议样本文件名、已归档 ClientEvidence 的 32 个 trace 目录中可检索的日志文本，以及 #371 道具动作报告。未定位到本活动关联的原始双向帧或原生入口验收。检索只覆盖已登记样本和可读文本。

### 70 服务端参照

**70Reference / Confirmed（该 ELF）**。样本为 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。用仓内 [ELF 符号读取器](../../outputs/enemy-reward-investigation/inspect_enemy_elf.py) 与 Capstone 复核以下路径，地址为 ELF VA。

| 关注点 | 该版本行为 |
| --- | --- |
| 启用、生成与日切 | `BingoEvent::StartAction` `0x080C9BB8` 投影玩家棋盘。活动在 `CUser::initBingoData` `0x086912BE` 查重复活动 `0x6A`。 `dailyresetData` `0x080C9D82` 按日选盘、重置题目、清在线棋盘后重发 |
| 格子和连线 | `StackableAction::Action::proc_bingo` `0x0827FB14` 进入 `BingoEvent::reqBingoMark` `0x080C9FF6`。使用随机数与当前棋盘更新状态。 `CBingo::calBoradMatchLine` `0x080CAB5A` 计算连线，`reqBingoQuizMark` `0x080CA262` 验证每日答案并走标记与奖励路径 |
| 奖励 | 普通连线与最大连线分别经过 `sendOneMatchLineReward` `0x080CA3D4` 和 `sendMaxMatchLineReward` `0x080CA622`。两条路径均请求系统邮件。 `Dispatcher_BingoReward::process` `0x0825E68C` 另外检查并领取最大连线奖励 |
| 持久化和线格式 | `DB_Login::GetBingoEvent` `0x08448BEE` 和 `DB_UpdateBingoEvent::dispatch` `0x08448EB8` 管登录与更新。 `CUser::updateBingoData` `0x086914CC` 在脏标志下按账号 ID 发数据库请求。 `sendBingoData` 在 `0x086913AF` 构造 NOTI `0x01C2`，body 为 `u8/u32/u8`。 `reqBingoMark` 在 `0x080CA1B8` 使用 NOTI `0x01C3` |

70 的日切、较小棋盘状态和已观察到的普通连线自动邮件与 A21 日服公布的按周重置、八阶段领奖存在版本差异。70 活动 ID、动作枚举、包号和字段不能用于确定 A21 正常开关。道具动作的旧版差异见 [#371 调查](../consumable-actions-371/investigation.md)。

### ServerS4A21 上游参照

本地参照提交 `5ea893b6056426d3e0167963d229a2a7efb7376c`。在 `Server/DfoServer` 及 `Docs` 检索 Bingo 标识、日中名称和对应 CMD/NOTI 字面值，只找到 `Network/Core/PacketTypes.cs` 和 `PacketTypesA21.cs` 的宾果身份枚举。相同数字在另一消息族有其他用途。此源码范围内未找到宾果 dispatcher、快照构建、掉落、数据库或邮件结算。上游同版枚举可辅助命名，不能验证 JP 入口。上游客户端 PVF 的三份同名 EVT 与 dev 一致，仍存在上述期次歧义。

同时期的 [4Gamer 活动报道](https://www.4gamer.net/games/030/G003013/20160817083/) 交叉说明了五档箱子与 1–8 线奖励。旧期次的 [2014 年日服活动说明](https://arad.nexon.co.jp/news/update_view.aspx?no=5498) 使用日清盘面规则。当前实机样本集中仍未定位到 2016 年期次的双向操作录像或原始帧。

## 2026-12-09 变基与实机候选

- 当前基线主线已加入统一物品交付、活动通关去重和镇内活动 NPC 刷新机制。本活动的数据库版本顺延为 v88；通关计数使用通用活动 run ledger，避免同账户同场重复计数。发奖使用统一的 IItemDeliveryDomainService.GrantByMailAsync，保留 15 天有效期和按期次、账号、周、档位的幂等键。当前规则只发金币邮件，不写入虚构的物品；五档开箱额度仍为虚拟计数。
- 候选 NPC：复用当前 PVF 的 3022（宾果相关但属于另一数字解密期次），放在赛丽亚房间 town=2 area=0、坐标 (330,245)、面朝左。开启 Bingo:EnableTownNpc 后，使用现有 NOTI 0x027F 动态显隐；随 GM 活动开关刷新，并检查正常和 (r)/(f) 地图变体中是否已有同 NPC。该候选位置和外观不代表日服历史期次原样复现。原生 NPC 菜单、原生棋盘和实物箱子 use 尚待实机证据；玩家操作仍通过 !bingo。
- 隔离实机环境使用熟悉的 1123 角色快照（SQLite backup API，只改副本），私有 ClientStore 的 dev PVF。仅监听环回地址，Channel 9601、Game 9611、Launcher 9680、GM 9681。仅启用事件 9696，每日 9 个虚拟箱，每档 1000 金币。
- 实机：启动隔离客户端，登录 1123 角色；在赛丽亚房间观察候选 NPC。GM 关闭、开启活动分别验证实时消失、出现，离开并返回检查地图重新加载；确认没有重复 NPC。普通聊天输入 !bingo，通关推荐地下城涨箱，以 !bingo open 1–5 标记，组成至少一线后 !bingo claim 1；邮箱金币到账后再领一次应被拒绝。记录 trace 和独立 Host 日志，原生菜单行为另行核对。
- Release 编译及 GM 前端构建成功；宾果 TCP 测试两项通过，覆盖真实协议聊天、通关结算、发奖去重与 NPC 添加/移除帧。数据库迁移 v83 到 v88 成功且 quick_check=ok。客户端渲染、点击、真实邮箱收件尚未确认。
- 扩展活动、架构和迁移回归：91 通过、1 跳过、1 失败；仅成长装备永久化后强化券测试第 170 行失败。使用 origin/main@b6e6574a4 的独立源码归档和同一 dev PVF 复现相同失败，属于主线基线问题而非宾果改动。按 #96 范围保留现状。

## 首次实机反馈：活动列表与文字棋盘

1123 进入测试服后报告活动列表无宾果、未见棋盘。只读检查账号已存在本期宾果进度，服务端入口已处理请求；旧实现只注册 GM 活动，未提供客户端日历条目，也没有原生棋盘开窗。

- **CurrentImplementation**：宾果在有效期开启时通过 `0x006C` 投影详细条目 9696，停用后移除。日历使用 GM 配置的显示信息，链接为空。dev PVF 的 event/eventlistwindow.evt 未检出宾果入口，不能借用麻将或其他活动的开窗链接。
- **CurrentImplementation**：普通聊天输入 `!bingo` 后，只对请求方发送 `0x01F7 mode=2` 系统消息，其中三行横排数字以斜杠分隔。仍不是 A21 原生棋盘窗口，也不依赖原生棋盘状态包。
- 即时启停日历条目、NPC 显隐和请求者私有系统回执均通过隔离 TCP 回归。待实机验证活动页是否渲染条目、聊天窗口是否显示系统行；原生面板入口和 `0x01C5` 状态体仍需独立取证。

**原生入口新线索（未投影）。** dev PVF 的 npc/event_npc_bingo.npc 以活动 106 控制候选 NPC 的脚本显隐；A21 b1 VA 0x0139D331–0x0139D39B 同样查询 106 并据此显隐 HUD 项 0x4C，VA 0x01606428–0x016064F6 查询 106 后可进入打开 0xD8 的分支。与 70 的 0x6A 相符。说明原生图标不是由当前 GM ID 9696 自动开启；不能只开 106，就把原生窗口与本服三乘三文字规则视为已联通。后续应在独立环境验证 106 和 0xD8 真实开窗，并完成快照及原生操作的服务端对应，再作为可玩入口开放。
