# #97 大富翁／骰子取证与验收

[#97](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/97) 为 OPEN，无评论，属于 M27，在 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 排第 26。GitHub 未登记阻塞依赖，时间线只见总单引用。另有 [#169](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/169) 将大富翁列为历史活动候选，要求先确认当前原生入口。远端 `main` 与本任务基线均为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。本地和远端分支名、提交主题、PR 搜索及 Issue 时间线均未找到本项可复用的服务端交付。盘点分支 `audit/a21-unfinished-activities@f71cb861a` 可复用作索引。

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

## 主线覆盖与实施边界

**CurrentImplementation**。对账远端基线的 `Server/src`、`Server/tests`、协议注册与 `catalog.md`，均未找到上述棋盘请求、回应、持久化及玩家闭环。主线的 `channel_info.etc` 有 `[dragonroad]` 名称块，但 `ChannelScript.Listeners` 只从 `[server]` 组 1 的服务行建立监听。该名称块未关联专用活动和专用棋盘入场。主线普通地下城、签到、托管活动和资产交付可提供通用基础。

**Unknown**。尚缺现行启用条目、玩家入口与签到协议期次的可重复因果证据。两条路径都缺注册为可玩的活动前必须确认的拒绝、恢复及发奖契约。此次交付的安全差额是更新协议证据与范围判断，提交取证和验收步骤。保留 #97 开放。

证实城镇棋盘后，按[托管活动指南](../../ManagedEvents.md)纳入期次和启停。在同一玩法事务内更新账号机会、位置／周回、格效果与一次性奖励，用既有发件箱及物品／邮件交付。按证实的协议字段进入领域编排。额外机会和格增益按实测失效边界单独处理。证实 Dragon Road 后，先确定活动频道和专用房间协调边界，由房间统一推进格与成员状态，格副本只回传本格结果。复用现有准入、会话投影和事务，不将普通地下城结算用作棋局结算。

## 实机接手顺序

1. 获得测试窗口后，通过 ClientStore 准备 `trace` 测试端和隔离服务，先用当前 dev PVF 进城记录选角至城镇、活动列表和手动刷新。逐项查看活动图标、赛丽亚房的骰子入口与频道列表。记录 PVF 和 exe 哈希、角色条件、频道、服务器时钟和启用配置。若缺入口，再按相同动作对照 upstream PVF。保留关闭期的空白基线。两者都无入口时，先取得已知可触发的活动期配置或现成原生帧，再继续验证玩法。
2. 发现城镇棋盘时，先记录打开窗口发出的真实请求及同号回应。分别记录首次登录、普通投骰、相同点数、关闭窗口前后、次数耗尽时的帧组。对照 `0x0276/0x0277/0x0282` 和 `NOTI 0x023A`，同时留活动列表和资产／增益的关联帧，以实际发出的协议判断归属。
3. 同一账号换角重登、换线、断线重连并跨 06:00，比较棋位、累计圈数与可投次数。分别跨疲劳档位，落到普通格、增益／惩罚格及跨过起点，核对投递、满包、重复请求和多会话复试是否重复发奖。决斗场、活动关闭、资格不足分别留无资产变动的拒绝样本。
4. 发现 Dragon Road 频道及专用入口时，用三名独立角色在同一隔离服务取证。依次记录入房与次数、开局、每端投骰、格子进入／放弃／完成、过终点、名次、发奖和回城。再验证额度用尽、非当前操作者重复动作、交易或先组队、玩家离场和断线后的其余成员及重登表现。重点留 `CMD 0x01F0/0x01FC` 与 `NOTI 0x01AF–0x01B5` 的方向和原始载荷。
5. 用 ClientStore `evidence add --category traces --topic a21-activity-97 <日志目录>` 登记样本。将抓包对应到可复现的点击动作和服务器状态，只把实际通过场景标为 `ClientVerified`。服务端实现后再以隔离自动测试检查入口门禁、原子发奖、断线回收和重复请求，最后回填 #97 的对应验收条件。

## 本地验证

- `PvfProbe` 构建为零警告、零错误。两个 PVF 均通过棋盘表、DGN 3001 标记、两份 EVT 的 28 格、疲劳档位与起点项检查。
- 对完整 b1 使用两种反汇编器复核。Capstone 断言通过 `0x0276` 的尾跳、`0x0276/0x0277` 的成功应答读取顺序、`NOTI 0x01B1` 的开局直接读取，以及 `0x01F0` 八种动作的双字节构包。
- 变更的 Markdown 链接、`git diff --check`、协议同步检查器 `--self-test` 通过。全局同步检查在主线基线与本次文档上均退出 1，完整输出一致，共 833 项既有报错。该脚本仅扫描 `Dfo.Server.Protocol` 中的常量，首个无法解析的 `ClientMessageType.GameAccountStrikerSelect` 声明位于 `Dfo.Server.Data/Networking/NetworkMessages.cs` 枚举。
- 本交付仅含取证文档。运行期验收等待已知可触发的 A21 活动配置或原生样本。
