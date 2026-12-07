# #515 宝石争夺战

[Issue #515](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/515) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 39 项。取证基线为 `origin/main@6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。远端 Issue 开放，无评论、登记的阻塞依赖或关联 PR。当前分支为 `task/a21-activity-515`，未发现其他对应候选分支或合入实现。

## 三方证据与适用范围

| 来源 | 检查范围与结论 |
| --- | --- |
| A21 ClientStatic / ContentStatic | 核验 ClientStore dev 的 `DNF.exe` 为 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`，`Script.pvf` 为 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。PVF 的 `map/common/(r)gate_seria.map` 在 NPC 区有卡西 `20208`，`npc/jewelry_battle.npc` 绑定活动可见条件 `2380`、小游戏角色和兑换商店 `101217`。独立客户端窗口和活动数据同样使用该活动键。UI 资源位于 `ui/event/chn_event_2016/20161215_jewelrybattle/`。客户端中日英韩语言表中，`0x12AF0`–`0x12AF2` 本次仅在中文表找到。可确认国服历史内容保留于当前二进制和 dev 资源，当前日服语言环境的入口与提示表现待测。 |
| 70Reference | `Research/1995chen-dnf@504b4a3721dea6eb151d3fd536549ba3edbcdeeb` 的 70 级 `df_game_r`（SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`）用 `llvm-nm --defined-only --demangle` 检索宝石、贪吃蛇、小游戏符号。命中装扮徽章与抓娃娃活动，未见宝石争夺战对应符号。台服 2013-07-04 PVF（目录 321277 项）用其 legacy reader 搜索 `jewelrybattle` 和 `jewelry_battle` 均为空。这两份参照没有提供入场、积分或奖励规则。 |
| 上游参照 | `ServerS4A21@5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `PacketTypesA21.cs` 和通用枚举保留三个专用帧名。检索 `Server/DfoServer` 的 Game、Network、SQL/配置及本地 v3.3 反编译参照，宝石专名和帧号命中枚举，无活动处理器、开放配置、积分校验或发奖实现。上游有 `0x049D` 的每日签到形态，活动载荷属于签到，供信封参考。上游客户端 `Script.pvf` 哈希为 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`，宝石活动 EVT 完整探针输出与 dev 相同。 |

**WireCaptured / ClientVerified**：仓内协议样本和归档 trace、ClientEvidence 登记会话按帧类型查找，未见本活动样本。日志中其他帧正文恰好出现相同四位十六进制串的记录已排除。当前没有日服 A21 原生入口、计分或资产验收。

**release 内容对照**：ClientStore release 的 `Script.pvf` 哈希为 `E1F3A25C93502708D499283CF7A6B8840EDB39C354CEB09CCB9E1133F3C123F2`。活动 EVT、卡西 NPC、赛丽亚房间地域地图与兑换货单的探针输出和 dev 一致。当前服务端开放状态仍以活动登记和线序为准。

**历史旁证**：2016-12-15 国服更新转载、体验服玩法记录和同期攻略都描述了卡西、悬赏令、三档难度、方向键、碰撞提前结束、90 秒时限和硬币兑换。同期报道还给出每日首登邮件、推荐地下城掉碎片、每日五次和邮件奖励。检索未取得可复核的原服完整抓包或发行方原公告，其余服务器细节采用下述候选。 [更新转载](https://www.9game.cn/news/1427300.html) · [体验服玩法](https://www.9game.cn/news/1427571.html) · [当期攻略](https://www.9game.cn/news/1502313.html)

## 玩家流程

| 阶段 | 已确认的客户端或 PVF 行为 | 落地前要核对的行为 |
| --- | --- | --- |
| 开放和入口 | 赛丽亚房间地图列卡西 `20208`。菜单分支查活动表键 `2380` 后请求打开原生窗口 `0x038B`。原生窗口有累计与当日次数投影，经 [NOTI 0x049D](../../../protocol/game/server-to-client/NOTI-0x049D.md#宝石争夺战活动键-2380) 接收。 | 现行 dev 默认进房是否实例化该地区 NPC，活动日历 [NOTI 0x006C](../../../protocol/game/server-to-client/NOTI-0x006C.md) 与 `049D` 的原服先后、发帧时机和本地化。 |
| 门票和资格 | `chn_jewelrybattle.evt` 要求一张 `490003590` 悬赏令并给出上限 5。碎片 `490003589` 明示 `[compound item]` 指向悬赏令，成品声明配方用 5 份碎片。国服配置支持与内容相符的普通、困难、地狱三个难度。 | 右键合成的真实 CMD 与结果，首登发放和掉落规则，是否在开始成功后扣券、哪一帧确认，以及账号计次与日切。 |
| 开始 | 玩家切难度并点击开始，[CMD 0x04F2](../../../protocol/game/client-to-server/0x04F2.md#a21-原生开始) 携带难度。成功回执让客户端进入本地玩法状态，失败回执有缺券、次数耗尽和未开放分支。 | 原服成功及失败的字节、先后与真实资产变化。 |
| 计分和结束 | 独立的单人计分小游戏。客户端本地移动、收集宝石、增加矿车并处理加减速、狂热及炸弹。墙、矿车碰撞、炸弹结束及超时都有原生日志。PVF 时长 `90000` 毫秒，`[step max jewelry count]` 的配置值为 130。 [CMD 0x04F3](../../../protocol/game/client-to-server/0x04F3.md#a21-本地积分与结束上报) 分过程和结束两条路径发送阶段分与总分。 | 过程触发频率、合法积分增量与难度对应上限，正常退出、断线和重连如何清理，哪些原生数据可让服务端校验上报并避免重复结算。 |
| 发奖和兑换 | [NOTI 0x04BF](../../../protocol/game/server-to-client/NOTI-0x04BF.md#a21-宝石与硬币结果提示) 消费宝石数和硬币数用于结果提示。EVT 的单局分数档 `1 / 30 / 60 / 90 / 120` 对应 `490003582 ×1–5`。累计次数档 `5 / 25 / 50 / 75 / 100 / 120` 对应 `490003583–490003588`。卡西商店 `101217` 的五件兑换商品都以 `490003582` 作材料。 | 确认零分与阈值边界、累计进度是按开始或完成推进、发奖与进度的线序、邮件或背包落点、终止时发奖条件与幂等。 |

## 主线覆盖和实施边界

变基基线 `8ff5bf416` 已有[托管活动及日历](../../ManagedEvents.md)、NPC 商店及统一道具发放服务。首版接入这些能力和现有在线门票补发。日券、硬币和累计礼盒通过 `GrantByMailAsync` 写入邮件，使用现有物品生命周期、邮件附件和领取流程。商店 `101217` 沿用通用购买事务，卡西只能在活动开放且角色位于赛丽亚房间时兑换。通用 [CMD 0x0019](../../../protocol/game/client-to-server/0x0019.md) 要求 `[recipe]`，当前碎片声明使用另一种机制。掉碎片与右键合成留作后续内容扩展。

### 卡西显隐

**ContentStatic。** 暗黑城 `2:0` 的区域脚本是 `Town/Underfoot/Gate_Underfoot.map`。开发 PVF 的四个 `Gate_Seria` 地图变体中，只有 `map/common/(r)gate_seria.map` 静态放置卡西 `20208`，`npc/npc.lst` 已登记对应脚本。候选工具 `Tool/PvfJewelryBattleNpcPatch` 输出独立 PVF，仅删除该地图的卡西静态行。NPC 资源、菜单、可见条件 `2380` 与商店保留。

**CurrentImplementation。** `JewelryBattle:EnableTownNpc=true` 与派生 PVF 配套使用。在暗黑城赛丽亚房间 `2:0`，活动开时 `0x027F` 先撤后显，关时只撤，沿用选角、回城、切区和托管活动刷新。原生菜单继续接收 `0x006C` 的 `2380`。若检查到任一赛丽亚房变体或区域导入仍有卡西，服务端跳过动态摆放。卡西在 A21 客户端的渲染和点击待实机。

## 首版候选规则

- 托管活动 `2380` 默认关闭。GM 为宝石争夺战设定有效期并启用后，下发可见键。开始请求仅接受站在赛丽亚房间的当前选角会话，使用原生 `0–2` 三档。关闭或到期阻止新局，同一期次内已经扣券的当局可以在报告时限内结束。创建新期次另起账户进度。
- 每账号在每期每个游戏日，向首个入场角色发一张 `490003590` 悬赏令邮件。持续在线角色在统一日切补发。每局实际扣一张，扣券与账户当天计次同事务提交，上限 5 次。额外悬赏令可由已有 GM 发放，便于同日测试。
- 客户端处理移动、碰撞和 90 秒游戏。服务端只接受当局精确选角会话的报告。候选规则要求阶段分不超过总分、总分单调，且不超过 `min(300, 8 + 4 × 开局后完整秒数)`。扣券后 3 秒内的终止视为取消，100 秒后失效。重复开局拒绝。超时或旧会话离开后可开始下一局，旧局已耗门票与次数保留。
- 有效结束累计一次完成，按 PVF 表发 0–5 枚硬币及命中的累计礼盒，存档与邮件同事务。邮件期限 15 天。原生累计栏显示已完成数，当日栏由已用入场数推算剩余。使用现有卡西商店兑换。
- 活动期次和启停在 GM 网页配置。宿主配置 `JewelryBattle:DailyTicketMail` 和 `JewelryBattle:RewardsEnabled` 默认均为 `true`，可分别关闭每日门票或一局、累计奖品。PowerShell 环境变量名为 `JewelryBattle__DailyTicketMail` 与 `JewelryBattle__RewardsEnabled`。活动启用会检查所需物品定义。计分限制是本服首版的限额与一致性校验，尚缺原服对移动与宝石来源的独立校验依据。

数据库结构 v74 新增 `event_jewelry_battle`，按账号和期次保存入场、日券、累计以及当前局。空测试库由候选 Host 自动创建，主线 v73 的副本按[数据库迁移指南](../../DatabaseSchemaMigration.md)升级。

## 本轮离线复核

- `dotnet build Tool/PvfProbe/PvfProbe.csproj --artifacts-path artifacts/a21-activity-515/dotnet --nologo -v quiet` 通过，0 警告、0 错误。离线断言通过，覆盖两份 PVF 的版本和活动 EVT 一致性、卡西放置与可见条件、门票合成、积分档、累计档和五件商品的兑换成本。
- 离线断言通过，覆盖 A21 内存镜像哈希、原生菜单、开始请求、两条上报、进度跳表、结果字段读取及 ClientStore `dstr.dat` 四种语言的提示键。
- 变基前，解决方案 Release 的 Unit 和指定活动及迁移回归合计通过 3,043 项，独立迁移套件通过 88 项，GM 前端通过 202 项。
- 变基后，活动 Host 和注册清单通过 6 项，在线补券注册通过 3 项，Dungeon 协议路由通过 9 项，数据库版本和配置迁移通过 42 项。两份真实 PVF 的回归核对了活动启停、私有房间进入时的显隐投影、原 PVF 有静态点位时不叠加动态 NPC，以及领券开局、扣券、结算写入与关停后的兑换拒绝。GM 前端已重新构建，隔离服已验证启动器登录、GM 开关及测试券邮件落库。

## 可执行的隔离演练

从服务端仓库根目录用 PowerShell 执行。宿主测试自建 SQLite 临时库和 HTTP 回环监听，Game 请求经实际注册的解码器、派发、命令与出站编码。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet run --project Tool/PvfJewelryBattleNpcPatch -c Release -- $env:PVF_ARCHIVE_PATH artifacts/a21-activity-515/test-cashy.pvf
$env:JEWELRY_BATTLE_TEST_PVF = (Resolve-Path artifacts/a21-activity-515/test-cashy.pvf).Path
dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --filter 'FullyQualifiedName~JewelryBattleHostTests'
```

带实际 PVF 的用例从选角开始，走每日邮件领取悬赏令、卡西活动开局、扣券、结算、领取硬币和 `101217` 兑换。其余隔离用例检查期次入口、重复开始与结束、关闭后已开局的结算、当日上限、无券和错误地点拒绝、日切、无效及超时报告与第五局礼盒。

## A21 实机步骤

1. 打开隔离客户端 `E:/Project/DNF/isolated-labs/a21-515/Client-515/DfoLauncherLocal.exe`，用工作树 `artifacts/a21-activity-515/live/test-login.md` 的隔离账号，选角色 `1123`。角色位于暗黑城赛丽亚房间 `2:0`。启动器入口 `51680`、频道 `51601`、游戏 `51611`、GM `51681` 均绑定 `127.0.0.1`。客户端与 Host 使用同一份派生 PVF。
2. 活动 `2380` 已启用。核对房间只有一位卡西。在 GM 页停用、启用，观察当前房间的撤下、显示和菜单，切区返回再核对一次。第一次选角应另收到一张每日悬赏令，测试补给邮件预放五张。领取任一邮件前可先点开始，核对缺券拒绝与未计次。
3. 领取后选普通并开始。确认少一张券和一次日限。正常移动、采宝石后碰撞结束，再用另一档试一局自然超时。核对两类局的 `04F2`、过程和终止 `04F3`、`04BF`、`049D` 与实际邮件，记录日文或中文界面所显示的提示。
4. 领取测试补给凑足六张。完成第五局后确认累计礼盒只有一份，第六次拒绝且保留门票。领硬币并在卡西处兑换一件，再退出、重登和换同账号角色，核对已用次数及实际资产。另测关闭窗口、中途断线和重进，确认前一局的上报无法再次发奖。
5. 若赛丽亚房间正常加载而卡西或窗口未出现，保留选角到入房的 `006C`、`027F`、`049D`、角色位置与客户端语言记录。若能开始但没有正常结算，保留难度、时间、两种结束时的完整双向正文、回执与停局提示。此处的候选实机结果与日后取得的原服样本分别记录。
