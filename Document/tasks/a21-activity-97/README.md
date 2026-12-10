# #97 大富翁／骰子取证与验收

[#97](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/97) 属于 M27，在 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 排第 26。另有 [#169](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/169) 将大富翁列为历史活动候选。当前个人棋盘基于 `main@2b24c0f0b`，随数据库结构 v101 接入。历史盘点分支 `audit/a21-unfinished-activities@f71cb861a` 可作证据索引。

## 当前候选

选取 2016 日服个人城镇棋盘作为玩法依据。当天 NEXON 公告和同期发布稿均记载登录／疲劳次数、双骰、落格与过圈奖励。专项视频搜索未取得可关联 A21 入口的实录。原生棋盘的协议取证见下文。 [NEXON 公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7300) · [同期发布稿](https://www.4gamer.net/games/030/G003013/20160525097/)

| 环节 | 本地首版规则 |
| --- | --- |
| 进入 | 活动管理的 `骰子棋盘`（`dice-board`，ID `9797`）默认关闭。管理员设有效期并启用后，客户端活动日历显示「骰子棋盘」。进城后点击活动栏骰子图标打开 A21 原生棋盘，也支持普通聊天 `!dice open`。普通聊天输入 `!dice` 可查询文字状态。回应只发给操作者。 |
| 投骰 | 点击棋盘的投骰按钮，或按文字状态中的 `!dice roll <code>` 投骰。服务端投两枚六面骰并前进相应格数。每账号每游戏日有两次普通机会。同账号现存角色当天累计消耗 30、60、90 疲劳各加两次，普通机会最多八次。重置沿用服务端游戏日配置，默认业务时区 UTC+8 的 06:00。 |
| 棋盘 | 28 格与 EXE 的移动取模一致。起点 0，3、9、17、25 为候选金币格，第 7 格「再来一次」返还一次投骰机会。落到第 4 或 12 格「卡坤的委托」后，棋位立即结算为第 21 格花店。普通投骰掷出对子获得一次额外投骰，优先消费该额外机会。 |
| 结算 | 第 7 格落点奖励当场结算。普通投骰扣 1 次后返还 1 次，面板剩余数与投骰前一致。返还的普通次数在本游戏日内重登后保留。到达或越过起点计圈，开盘和投骰时都会刷新「漂流洞穴」进度栏。金币格与过圈奖励可以叠加，以七日有效的金币邮件发至投骰角色。默认分别为 100 和 1000，GM 可在 0–100000 范围调整，0 表示停发该项。里程碑礼物和其他原版落格奖励仍待接入。 |
| 退出与恢复 | `!dice leave` 或客户端的额外机会退出上报会清除额外机会并使当前投骰码失效。额外机会绑定该次角色选中会话，重连、换角、换线及游戏日变化后失效。棋位、累计圈数和同日普通已用次数按账号及活动期次保存。新期次从起点开始。 |
| 拒绝 | 停用、过期、离开城镇、次数耗尽或使用过期投骰码均不推进棋盘或发奖。同一投骰码只能结算一次，重复原生传输序号也会拒绝。原生投骰请求无业务投骰码，每个新序号仍受账户次数和写事务约束。普通聊天内容走原有收件人规则。 |

文字入口复用 A21 [普通聊天](../../../protocol/game/client-to-server/0x0011.md#骰子棋盘候选入口) 和自收 [NOTI 0x000C](../../../protocol/game/server-to-client/NOTI-0x000C.md)。金币通过 `IItemDeliveryDomainService.GrantByMailAsync` 交付，确认收到一封邮件的回执后与棋盘状态在同一玩法写事务提交。历史 28 格资源、格增益、原生棋盘窗口及 Dragon Road 多人玩法保留在取证范围。

dev PVF `npc/npc.lst` 的 NPC 205 对应 `npc/bluemarble_dice.npc`，声明 `[blue marble]` 和商店 57，属于多人版入口候选。单人棋盘可从城镇聊天打开窗口，启停时不投影该 NPC 的 `0x027F`。若后续接入多人活动，应先按[城镇活动 NPC 显隐规范](../../TownEventNpcVisibility.md)核对点位及原生菜单，再接该活动的显隐。

## 玩家流程与期次

| 环节 | Blue Marble／Dragon Road 历史多人棋盘 | 2016 日服「アラド＆ダイス」城镇棋盘 |
| --- | --- | --- |
| 入口 | 专用频道 → 赛丽亚房骰子入口 → 等候三人开局。 | 活动期内在城镇打开棋盘。具体入口按钮及显示条件由 A21 实机确认。 |
| 资格 | 活动期、角色等级、入场次数。2015 日服公告为每日三次，另可在骰子商店买三次入场券。2012 版本为 41–70 级、每日五次。 | 登录按账号于 06:00 计每日一份，够投两次。消耗 30、60、90 疲劳各增加两次，普通机会每日最多八次。决斗场等非城镇环境不能投。 |
| 推进 | 投骰移动，格种触发增益、罐子、随机小游戏、首领或前进／回退。格副本属于棋局推进的一环，参与者各自推进。 | 双骰推动棋子。落格触发物品、金币／惩罚或增益。相同点数获额外机会，增益只保留最后一次，至一次通关为止。 |
| 完成与奖励 | 首位清完终点格的角色获胜。PVF 和 70 参照各有结果奖励线索。日服 2015 期另有使用双倍硬币以争取双倍奖励的玩法。现行版本的名次、物品和发奖时机待实机确认。 | 到达或越过起点发过圈礼盒，落格奖励按内容邮寄或直接发放。06:00 重置机会，保持棋盘位置。 |
| 退出、拒绝与恢复 | 70 有格子放弃、退出副本、离开房间和准入拒绝。A21 中断线是否允许恢复、离场是否退票、其余玩家如何继续需实测。 | 关闭窗口失去双骰额外机会。换角、换线、退出清除格增益。重登还原棋位及当日可用次数的实际帧序、重复请求与满包路径待取证。 |

历史规则来源为 [日服 2012 Dragon Road 公告](https://arad.nexon.co.jp/news/update_view.aspx?no=3258)、[日服 2015 Dragon Road 公告](https://arad.nexon.co.jp/news/update_view.aspx?no=6194)、[日服 2016 阿拉德与骰子公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7300)。2015 日服另有 [羊年骰子棋盘](https://arad.nexon.co.jp/news/notice_view.aspx?no=5751)，以干草和完走次数计奖。各期的准入数值、进度和奖品各自成套。2016 历史公告只描述城镇个人棋盘，房间权限与同步属于 Dragon Road 验收范围。

## 三方证据

### A21 原生客户端和 PVF

- **ClientStatic / Confirmed**。dev 与 upstream `DNF.exe` 均为 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。用登记的 [完整 b1](../../../protocol/patterns/data/probes/a21-census-anchors.md) 逐条查阅两套协议。Blue Marble 的 [棋盘动作](../../../protocol/game/client-to-server/0x01F0.md)、[参与确认](../../../protocol/game/client-to-server/0x01FC.md) 和 [房间通知](../../../protocol/game/server-to-client/NOTI-0x01AF.md) 属于房间路径。签到棋盘 [查询](../../../protocol/game/client-to-server/0x0276.md)、[投骰](../../../protocol/game/client-to-server/0x0277.md)、[双倍退出](../../../protocol/game/client-to-server/0x0282.md)、[额外机会通知](../../../protocol/game/server-to-client/NOTI-0x023A.md) 属于另一条路径。`0x0276` 的原生请求为空体，两个成功应答分别读取 16B 与 8B 业务载荷。业务字段及与 2016 EVT 的绑定待证。
- **ContentStatic / Confirmed**。dev PVF 为 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`，upstream 客户端 PVF 为 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`。两者均有 `event/bluemarble/bluemarble.blu`、地图表与格表、`ui/bluemarble/bluemarblechannelinfowindow.xui`、活动窗口及 Dragon Road 投骰动画。dev `dungeon/dungeon.lst` 的 3001 解析到带 `[bluemarble]` 标记的专用 DGN。`.blu` 声明容纳三人、入场等级 21–85、次数 3、入场券及名次奖励。具体启用资格仍以对应期次的行为为准。导出的 54 份 `.wdm` 和 46 份 `.twn` 未找到相应命名的选图入口。城镇的 `3002` 数字命中属于 `[need quest]`，不能作为 DGN 入口。
- **ContentStatic / Confirmed**。两份 PVF 都有 `event/attendancemarble.evt` 和 `event/2016_dice_marble/attendancemarble.evt`，各有 28 个 `[slot]`。第一份使用 `[reward clear]` 及 `[accumulate race info]`，第二份改为 `[reward fatigue]` 并在起点格配置 `10099000`，30、60、90 各给两次。后者与 2016 公告相符，活动按钮、周回策略和实发奖仍需原生帧确认。`ui/event/attendancemarble/`、`ui/event/chn_marble_dice_2014/`、`ui/event/chn_event_2016/attendancemarble/` 等窗口及 NPK 证明资源留存。
- **WireCaptured / ClientVerified**。检索 `ClientEvidence` 索引与 `traces`、协议 `samples`／`traces`、上游客户端及现有任务证据中的活动名和对应方向、族、type。未找到能关联棋盘入口、开局或投骰动作的样本，也未找到本活动实机验收。通用城镇入场、队伍通知与物品掷点都不能作为本活动的取证。

### 70 服务端参照

**70Reference / Confirmed（仅该样本）**。`Research/1995chen-dnf/other/等级补丁/70/df_game_r`，仓库 `504b4a3721dea6eb151d3fd536549ba3edbcdeeb`，二进制 SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。检查 ELF 动作分发、条件判断和结算调用：

- `Dispatcher_BlueMarble::read`（VA `0x081E5F86`）只读 `get_byte`。其 `process` 用首字节索引 `0x08BC1BE4` 跳表，动作 `0` 至 `7` 依次是开局、投骰、进格副本、放弃格、清格、退出格副本、离房及奖励。A21 同号构包写两个 `u8`。[A21 动作协议](../../../protocol/game/client-to-server/0x01F0.md)
- `BlueMarble::checkUserConditionEnterBlueMarble`（`0x080D8D02`）检查会话状态、当前空间、等级、角色侧入场计数、城镇、交易与组队。`userThrowDice`（`0x080D93D8`）查房间成员及投骰状态，生成点数并调用格效果和广播。`resultReward`、`getWinner`、`insertItem` 与 `CUser::updateBlueMarbleEnterCount` 分别提供结算、名次、奖品投递与计数落库线索。70 `sendBoardZoneActionInfo` 的字段宽度亦与 A21 [NOTI 0x01B3](../../../protocol/game/server-to-client/NOTI-0x01B3.md) 不同，不能搬用序列化。
- 70 的符号表中未找到对应的签到骰子或 2016 心形机会分发器。另查台服 70 `tw70-pvf-archive/extracted-0704`，本地已提取目录主要为 `equipment/`、`etc/`、`monster/`，未覆盖整份活动树。该范围只支持“未找到对应实现”。

### ServerS4A21 同版参照服务器

**上游参照 / Hypothesis（名称映射）**。检查 `ServerS4A21@5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `Server/DfoServer/` 分发、游戏逻辑、频道配置和 `Docs/`，并对照第三方 v3.3 反编译目录与旧单体 `E:/Project/86JP/Server`。相关业务标识仅命中枚举文件。`PacketTypesA21.cs` 将 `0x01F0/0x01FC` 和 `NOTI 0x01AF–0x01B5` 命名为 `BLUE_MARBLE` 组，将 `0x0276/0x0277/0x0282` 与 `NOTI 0x023A` 命名为 `ATTENDANCE_MARBLE` 组。它还列出 `MARBLE_DICE` CMD `0x0419–0x041B` 与 NOTI `0x040D`。这些身份在现有 A21 静态普查无对应条目。普查里的 CMD `0x040D` 属于另一族。参照服务器的 `[dragonroad]` 仅见于频道脚本的 `[dungeon]` 名称块。此次未找到可运行的上游棋盘逻辑或上游原生抓包。

## 主线覆盖与原生入口

**CurrentImplementation**。对账远端基线的 `Server/src`、`Server/tests`、协议注册与 `catalog.md`，均未找到上述棋盘请求、回应、持久化及玩家闭环。主线的 `channel_info.etc` 有 `[dragonroad]` 名称块，但 `ChannelScript.Listeners` 只从 `[server]` 组 1 的服务行建立监听。该名称块未关联专用活动和专用棋盘入场。主线普通地下城、签到、托管活动和资产交付可提供通用基础。

**Unknown**。尚缺现行启用条目、原生玩家入口与签到协议期次的可重复因果证据。候选通过游戏中现有的聊天协议进入。原生窗口和多人棋盘各自仍缺拒绝、恢复及发奖契约。保留 #97 开放。

城镇候选已按[托管活动指南](../../ManagedEvents.md)纳入期次和启停。将来确认原生窗口后可复用投骰和结算事务。证实 Dragon Road 后，由专用房间统一推进格与成员状态，格副本只回传本格结果。

## 原生窗口候选与实机接手顺序

**ClientVerified（修复前对照，有服务端发帧日志）**。1123 在城镇发送完整的 `!dice open`，隔离服向该连接编码了 32 字节 CMD `0x0276` 及后续聊天通知。实际画面只有聊天回显。运行中 A21 的骰子单例初始化标志仍为零，与未投影原生活动身份时尚未注册处理器相符。

**ClientVerified（修复后开窗）**。1123 重登后，初始化标志置位，疲劳条上方出现白色骰子图标。点击后服务端发出原生查询应答，客户端显示「多尼尔环游记」棋盘、起点和挑战次数 2／2。该次只验证开窗，隔离库读回棋位 0、圈数 0、已用次数 0。

**ClientVerified（原生投骰）**。2026-12-10，1123 从起点实测骰子动画并落到「再来一次」，服务端日志发送 `0x0277` 成功帧，隔离库读回位置 7、投骰序号 1。dev PVF `event/attendancemarble.evt` 的第 7 格声明 `[chance] 1`。现行规则用普通次数的返还实现该落点，补发后的面板效果待复测。

**ClientVerified（已保存圈数显示）**。2026-12-11，1123 在 #97 隔离服确认，重新打开棋盘后进度栏能显示存档里的 1 圈。将隔离测试进度设为 7 圈后，用户确认第二区域显示符合预期。投骰跨圈后 `0x0277` 和再次查询 `0x0276` 返回更新后的圈数已由隔离网络回归覆盖。

**ClientVerified（跳格后不同步）／ClientStatic（跳格）**。2026-12-11 用户观察到卡坤委托进入花店，随后投骰起点与花店不符。dev PVF 中第 4、12 格是全表仅有的 `[goto] 21`。A21 会在落点弹窗前把当前棋位移到目标，服务端在同次投骰事务保存第 21 格。圈数仍只取骰点实际跨过起点的结果。第 14 格检修走独立客户端分支，PVF 无 `[goto]`；回退条件待独立实机确认。花店扣费和燃油尚未接入。

**ClientStatic / ContentStatic**。b1 中窗口工厂 `0x59` 调 RVA `0x008E6600`。构造器解密并加载 `UI/Event/chn_event_2016/AttendanceMarble/AttendanceMarbleWindow.xui`，dev PVF 的该窗口标题为「多尼尔环游记」，使用 161117 主题资源。棋子动画从服务端两枚骰点求和，按 28 取模。日历键 `attendance marble event window` 指向 `0x58`，其构造器要求 dev PVF 缺失的 `AttendanceMarblePopupWindow_jp.xui`。候选通过日历发布编号 9797 的说明及无详情的客户端活动 145。A21 的活动信息刷新在 RVA `0x01019EE2–0x01019F2B` 发现 145 时初始化骰子模块，注册原生收包；活动栏刷新同样检查 145，并管理骰子图标 `0x3D`。图标点击发原生查询，也可在模块已初始化后用城镇聊天打开窗口。没有修改客户端或 PVF。

**ContentStatic / Confirmed**。国服 2014 年 7 月「幸运摇摇摇」的专属奖品 `10003792–10003794` 和 `chn_marble_dice_2014` 窗口、NPK 均留存。现行三份骰子规则表各有独立期次。`chn_dicethrow.evt` 的通关 2／6／14 后发机会及物品 `10006269` 对应 2015 金秋月下漫步，`event/attendancemarble.evt` 的通关 4／8／12 和起点物品 `490003392` 对应多尼尔环游记，`2016_dice_marble` 的疲劳 30／60／90 对应日服公告。[2014 同期报道](https://games.sina.com.cn/o/z/dnf/2014-07-28/0141559440.shtml) · [多尼尔同期报道](https://www.9game.cn/news/1309876.html)

1. 使用 #97 隔离服，选择 86 级角色 `1123` 进城。打开疲劳条上方的活动日历，找「骰子棋盘」并查看说明。
2. 点击疲劳条上方活动栏的骰子图标，预期打开多尼尔主题棋盘。也可在**普通聊天**输入 `!dice open`。记录可投次数、棋位和面板按钮状态。
3. 点击投骰，观察动画和棋子停点。对照聊天回报的两枚点数并用 `!dice` 核实当前位置、圈数和剩余次数。普通投骰落到第 7 格时，聊天应提示 `Extra roll +1`，面板剩余数应与该次投骰前相同，例如 `1/2` 仍为 `1/2`。再次投骰应能使用返还的次数，重登可核对同日余额。
4. 走到金币格或越过起点后看邮箱。默认金币格发 100、每圈发 1000，聊天会提示已邮寄。消耗 30、60、90 疲劳后回城核对每档多两次。
5. 重登再打开，核对棋位、圈数和当日普通剩余次数。GM 停用后检查日历条目移除、投骰拒绝及原进度保留。
6. 落到第 4 或第 12 格时关掉花店提示，确认棋子到第 21 格。关闭并重开棋盘应仍在第 21 格。下一次投骰从第 21 格按两枚骰点移动，跳转本身不增加圈数。

### 原生窗口取证

1. 获得测试窗口后，通过 ClientStore 准备 `trace` 测试端和隔离服务，先用当前 dev PVF 进城记录选角至城镇、活动列表和手动刷新。逐项查看活动图标、赛丽亚房的骰子入口与频道列表。记录 PVF 和 exe 哈希、角色条件、频道、服务器时钟和启用配置。若缺入口，再按相同动作对照 upstream PVF。保留关闭期的空白基线。两者都无入口时，先取得已知可触发的活动期配置或现成原生帧，再继续验证玩法。
2. 发现城镇棋盘时，先记录打开窗口发出的真实请求及同号回应。分别记录首次登录、普通投骰、相同点数、关闭窗口前后、次数耗尽时的帧组。对照 `0x0276/0x0277/0x0282` 和 `NOTI 0x023A`，同时留活动列表和资产／增益的关联帧，以实际发出的协议判断归属。
3. 同一账号换角重登、换线、断线重连并跨 06:00，比较棋位、累计圈数与可投次数。分别跨疲劳档位，落到普通格、增益／惩罚格及跨过起点，核对投递、满包、重复请求和多会话复试是否重复发奖。决斗场、活动关闭、资格不足分别留无资产变动的拒绝样本。
4. 发现 Dragon Road 频道及专用入口时，用三名独立角色在同一隔离服务取证。依次记录入房与次数、开局、每端投骰、格子进入／放弃／完成、过终点、名次、发奖和回城。再验证额度用尽、非当前操作者重复动作、交易或先组队、玩家离场和断线后的其余成员及重登表现。重点留 `CMD 0x01F0/0x01FC` 与 `NOTI 0x01AF–0x01B5` 的方向和原始载荷。
5. 用 ClientStore `evidence add --category traces --topic a21-activity-97 <日志目录>` 登记样本。将抓包对应到可复现的点击动作和服务器状态，只把实际通过场景标为 `ClientVerified`。服务端实现后再以隔离自动测试检查入口门禁、原子发奖、断线回收和重复请求，最后回填 #97 的对应验收条件。

## 本地验证

原生本地候选已通过 TCP 验证日历条目、开盘、原生查询和投骰、过圈邮件、重复序号拦截、额外机会退出及两种入口共用进度。当前 2 项 TCP 场景、77 项规则与命令边界、115 项迁移、6 项托管活动基线与清单检查均通过。#97 独立玩家库先做一致备份，再迁移到 v90，无损完整性检查通过。

- 隔离 TCP 场景覆盖 GM 配置与启用、城镇查盘、投骰、整圈、实际邮件金币、用完次数、线级与业务重复请求、主动退出、观众隔离及普通聊天、换角重登、跨 06:00 与离开城镇后的拒绝。规则单测覆盖金币、额外机会、跳格、精确过圈及奖励叠加。v100 → v101 迁移测试验证空棋盘表、账号保留及棋位上限。
- 变基后，骰子、既有聊天、活动基线、数据库结构与迁移等定向 .NET 回归共 188 项通过。GM 前端 204 个测试全部通过，生产构建成功。
- 隔离库保留了 86 级角色 `1123` 和复制时的物品、邮件。来源 v71 快照缺特卖表，按当前 schema 只在隔离副本补建了空表和索引。v89 的表声明检查和 `quick_check` 通过。启动器账号登录、GM 页面及活动启用回读均已验证。
- 可在仓库根复跑隔离 TCP 场景。测试宿主自动分配临时库和本地端口。

  ```powershell
  $env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
  dotnet test Server/tests/Dfo.Server.Networking.Tests --filter 'FullyQualifiedName~DiceBoardWireTests'
  ```

### 原生取证校验

- `PvfProbe` 构建为零警告、零错误。两个 PVF 均通过棋盘表、DGN 3001 标记、两份 EVT 的 28 格、疲劳档位与起点项检查。
- 对完整 b1 使用两种反汇编器复核。Capstone 断言通过 `0x0276` 的尾跳、`0x0276/0x0277` 的成功应答读取顺序、`NOTI 0x01B1` 的开局直接读取，以及 `0x01F0` 八种动作的双字节构包。
- 变更的 Markdown 链接、`git diff --check`、协议同步检查器 `--self-test` 通过。全局同步检查在主线基线与本次文档上均退出 1，完整输出一致，共 833 项既有报错。该脚本仅扫描 `Dfo.Server.Protocol` 中的常量，首个无法解析的 `ClientMessageType.GameAccountStrikerSelect` 声明位于 `Dfo.Server.Data/Networking/NetworkMessages.cs` 枚举。
- A21 聊天界面的候选状态显示与操作仍由上方实机步骤验收。
