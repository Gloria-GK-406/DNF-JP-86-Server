# A21 宾果取证与验收

[#96 宾果](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/96) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 25 项，属 M27。2026-12-03 远端读回为 OPEN，无评论、合入 PR 或 GitHub 阻塞依赖。任务分支 `task/a21-activity-96` 起点与远端 `main` 均为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。主线有活动框架、任务、道具与邮件能力，未接宾果棋盘、进度、连线、奖励或专用协议。当前处置为取证受阻。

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
- **ClientStatic / Confirmed**。见 [协议清单](../../../protocol/catalog.md#a21-宾果96静态取证)。盘面快照在接受长度分支读取 103 字节，标记通知和猜数成功响应复用标记位转换。印章相关消息有独立状态变化。各消息归属哪一期、上线启用字段和失败协议仍需线证。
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

## 本仓方案与实施边界

**CurrentImplementation**。已核主线 Protocol 注册和现有 wire 覆盖、Application 领域、Persistence 存储。未找到这组宾果入口或状态。普通物品使用已接 [UseStackableRegistration](../../../Server/src/Dfo.Server.Protocol/Game/UseStackable/UseStackableRegistration.cs)，#371 已合入通用能力与个别动作，其 [动作矩阵 A058–A060](../consumable-actions-371/action-matrix.md) 明确留待活动棋盘统一实现。没有发现独立待合入的宾果交付。`audit/a21-unfinished-activities@f71cb861a` 可用于查历史候选，无运行实现可集成。

活动期次确认后，拟按以下边界实施：

1. 复用 [托管活动](../../ManagedEvents.md) 的期次、启停和投影锚点。先确认图标所需数据与 A21 进入或回城帧序，再登记活动规则和开关。
2. 宾果领域保存唯一的账号、活动期次和棋盘代次状态。棋盘配置来自经核实的内容，标记、阶段及已发奖由领域判定。连接状态仅作投影，退出、换角和断线恢复从账号状态重建。组队适正掉落、贡献归属和是否计数须单独证明。
3. 复用道具使用、任务和 [邮箱领域](../../../Server/src/Dfo.Server.Application/Mail/MailboxDomainService.cs)。按已证实的绑定执行掉落和任务。每次开箱在同一写事务验证资格、扣箱并更新标记。每次发奖以账号、期次、棋盘代次和奖励档防重，同一写事务登记领奖和邮件。通过既有 [玩法执行与事务](../../GameplayExecution.md) 在提交后发投影。重置的计数取自真实资格的结算，只有达成且有重置额度才变更代次。
4. 协议切片只转发意图和投影经确认的帧。先拿到启用/快照字段、发奖和拒绝线序，再补齐 codec 和真实入口测试。当前交付只更新证据，未引入命令处理器、配置、状态表或资产改动。

## 用户接手取证和验收

1. 取得包含宾果启用期次的同版 A21 会话、可用的双向历史线证，或能说明图标启用及专用内容绑定的同版服务端数据。使用 ClientStore 管理的专用 trace 客户端和隔离测试账号。记录客户端、PVF、期次和角色标识。当前主线可做活动关闭对照。
2. 先采选角进城、点活动图标和关闭面板。保留活动信息、棋盘快照、同号回应及切换地图时的顺序。若正常入口缺失，给出活动栏和赛丽亚房间观察结果，停在启用条件取证。通过受控调试弹出 `0xD8` 只能验证界面消费。
3. 从找到的 NPC 验证交换和每日任务。比较符合资格与被排除的地下城，记录箱子 ID、掉落者、拾取者及计数是否变化。组队用两个不同账号比较个人归属和离队后状态。开箱分别走物品栏和棋盘，记录所选箱型、扣量、结果数字、棋盘前后差分及相关帧。若原生提供印章，另采有/无印章的尝试。
4. 采错误和正确猜数、重复数字、连成一线和一次多线。未达标和达标各试领奖，查回执、邮件附件和有效期，再试重复点击及背包满的情况。记录错误码和资产差分。
5. 对比关闭面板、正常重新选角、断线重登和同账号另一角色。条件允许时，比较不同账号及同账号重复请求。再验证低于门槛、达到门槛、已耗尽次数三种手动重置，以及跨日盒子失效和跨周自动清盘。核对进度、消耗与邮件始终对应同一账号和棋盘代次。

本地验证通过 PvfProbe 构建（0 警告、0 错误）、三个档案读取、b1 与内存镜像 14 个代码片段逐字节对比、70 ELF 路径复核、Markdown 引用和 `git diff --check`。协议对账器自检通过。全量对账在基线报告 833 项（含注册类型解析失败），改前改后输出逐字节相同。本轮验证范围为内容与静态行为，待取得原生闭环再记录隔离数据库测试和 ClientVerified。
