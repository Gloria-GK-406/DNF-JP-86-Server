# A21 抽签、转盘与福引

[Issue #94](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/94) 属于 [#547 活动验收队列](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 27 项。范围为活动框架的奖池、权重、次数、保底和发奖，以及真实玩家闭环。2026-12-03 读回 Issue 为 OPEN，无评论、无 GitHub 前置依赖。远端 `main` 与开工时 `task/a21-activity-94` 同为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。

Issue 时间线只见父任务交叉引用。以活动名、`roulette`、`fukubiki` 和任务分支名检索 GitHub PR、本地引用、提交消息和远端分支，未发现可集成的玩法交付。已合入的 `2ab7de7fa` 可复用，内容为 `0x0254` 抽签棋盘静态取证。相邻 [#372](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/372) 的 `0x0453` 概率递增型礼包属于道具使用分支，尚无证据表明活动框架依赖它。

## A21 与活动资料

**ClientStatic / ContentStatic。** 以 A21 原始客户端 SHA-256 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD` 的注册表普查为入口。直接用本地 `ClientEvidence/binaries/DNF.unpacked-b1-full-e5a34bbf.exe` 核对指令，解包镜像 SHA-256 为 `E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8`。窗口路径字符串按 VA 与 `A21 NUT/分享包/rev/work/exports/exe-strings-decrypted.txt` 对照。PVF 只读核对了 dev `a97132dd…cfcd2` 与 upstream-ref `8fa275a3…dfd7`。活动证据指向以下几条可分别验证的流程。

| 活动 | 入口与资格 | 推进、结束和奖项 |
|---|---|---|
| 幸运签／运势轮盘 | 两份 A21 PVF 均有幸运签窗口及 `event/luckyroulettebuff/luckyroulettebuff.evt`。dev 事件配置指定 490000321、最低等级 1，NPC 7 的候选商店列该券。dev 全 `stackable.lst` 中有三件 `[roulette buff]` 道具。490000321 与旧券 10004699 最低 1 级，10004548 最低 30 级。历史券是否可用于当前期次仍待证。 | 原生窗口自身发 [`CMD 0x002C`](../../../protocol/game/client-to-server/0x002C.md#幸运签窗口上行94)，点击后进入动画状态。[NOTI `0x0435`](../../../protocol/game/server-to-client/NOTI-0x0435.md#a21-幸运签结果94) 消费结果。dev PVF 的结果键 1/2/3 映射 Buff 1041/1042/1043，权重为 10000/40000/50000，券说明有效期为五次入场。拒绝线序和入场扣次、换角色、回城、断线的服务端规则待采。 |
| 抽签棋盘 | [`0x0254` 的静态复核](../../../protocol/game/client-to-server/0x0254.md#a21-静态复核s2c-cmd-0x0254) 已定位 NPC、图标与 `EVENT_INFO` 条目 129 的线索。dev 有 `event/kingofpickevent.evt`，含最低等级、追加机会和条件奖励档。 | `0x0254` 回复渲染剩余机会、奖格和阶段。模型同组为 `0x0255`（2 字节选格候选）、`0x0256`（空正文追加机会候选）与 `0x0487` 标志通知。首个上行、具体期次的奖格和奖励档规则、关闭与重开是否刷新、可用的日服配置均待证。 |
| 公会地下城转盘 | [`CMD 0x04CB`](../../../protocol/game/client-to-server/0x04CB.md#a21-公会地下城转盘94) 第二个构包点直接引用公会地下城转盘窗口。两处上行均为 15 字节。 | 同号成功应答交付 48 字节状态块。两个动作对应的窗口状态、权限、次数、结算及队友可见性待实机。 |

**日服历史公告。** 2016 年快凪福引为账号活动。三名 35 级及以上角色满足资格，普通决斗场总力战日常发券，每天 06:00 重置。在决斗场快凪 NPC 处可单抽或五连抽，得四色球后在 NPC 商店兑换。同年另一项抽签活动由登录及适级地下城获得机会，在赛丽亚房间机器或活动图标打开棋盘，按格消耗机会并领取奖品，机会按日、棋盘按周重置。公开信息未给出权重或保底算法。两则公告可补玩家流程，和本地 A21 候选的对应关系仍为 Unknown。 [快凪福引](https://arad.nexon.co.jp/news/notice_view.aspx?no=7654) · [2016 年 5 月抽签活动](https://arad.nexon.co.jp/news/notice_view.aspx?no=7258)

**WireCaptured / ClientVerified。** 按活动名、道具和帧编号检索了 `ClientEvidence/index.md`、活动相关 trace 及仓库 `protocol/patterns/data/traces/`，未定位能与这些活动动作配对的双向样本。普通开罐的 A21 玩家验证覆盖其装备结果与入包，仍只适用于开罐。[普通袖珍罐实机记录](../../罐子随机抽取-20260922.md)

## 参照服务端

- **70Reference。** `Research/1995chen-dnf` 提交 `504b4a3721dea6eb151d3fd536549ba3edbcdeeb`，70 级 `other/等级补丁/70/df_game_r` 哈希 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。ELF `.symtab` 检索 `LuckyRoulette`、`KingOfPick`、`fukubiki`、`raffle`、`omikuji` 和公会／Buff 转盘组合未命中。能证实的旧版入口为 `DisPatcher_Lottery::dispatch_sig`（`0x081F8380`），调用角色用罐后回复，以及 `DisPatcher_MultiBoxLottery::dispatch_sig`（`0x0820B802`）的多箱结算。`CInGameAdvertisementManager::CheckFailMultiBoxLottery`（`0x080FCB3E`）有失败计数累加、清零和通知调用。该计数提供旧版多箱进度的对照。台服 2013-07-04 PVF（`7d136c6a…2fcf`）用随档只读读取器复核，轮盘文件名只命中时装轮盘，未命中 `kingofpick`。本轮未取得可套用于 A21 活动的保底阈值。
- **UpstreamReference，ServerS4A21。** `5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `Network/Core/PacketTypesA21.cs` 有幸运签、选择转盘和抽签棋盘相关身份。检索 `Network/Handlers`、`Network/Protocol`、`Game` 和旧 `86JP` 后，能落到处理器的近邻是 `LotteryItemHandler` 与 `Game/Lottery` 的开罐及概率递增道具，带账号奖励索引进度和重置。未见该参照为专用轮盘或快凪福引发奖。
- **UpstreamReference，第三方 v3.3。** `Research/third-party-s4a21-v3.3` 发布版本 `2026.11.11.4` 的反编译 `LuckyRouletteRequest`、`InventoryHandler.TryHandleLuckyRouletteAsync`、`LuckyRouletteService` 和 `LuckyRouletteNotifier` 提供可对照的具体活动。使用活动 ID 10974，城镇持有效券，消费一张并在同一 MySQL 事务提交角色 Buff、次数和重放凭据。进不同副本实例扣一次，回城清显示。登录可另有礼盒来源。其结算回复为普通使用 ACK、库存刷新、Buff 投影和文字消息，所查结算路径没有 `0x0435`。10974、3 秒冷却、礼盒、覆盖旧 Buff 及回城投影属于参照做法，实际 A21 开窗条件和包序须另取证。`A21 NUT/分享包` 的 EventHud 资料提供原生窗口地址线索，所述插件只修 UI。已有插件或它的验证无法提供本服活动结算实帧。

## 主线覆盖与实现边界

**CurrentImplementation。** 主线 `ManagedEventRegistration`、`EventManagementDomainService` 和 [托管活动扩展点](../../ManagedEvents.md) 已承担期次、启停、窗口入口投影与活动刷新。背包扣件、绝对状态同步和命令重放可复用 `UseStackableSlice` 与玩法执行器，权重抽样可用现有 `ILotteryRandomSource`。普通 [`0x001B`](../../../protocol/game/client-to-server/0x001B.md) 开罐交易在 `LotteryOpeningDomainService`，跟角色进场一道读取的概率递增领奖索引也有独立存储。本次基线没有幸运签的活动声明、抽中 Buff 与余次权威记录、`0x0435` 结算组合，也没有棋盘抽签或快凪福引的状态与发奖入口。

后续接线应由活动声明负责启停和期次，由专用领域状态负责库存外的次数、已抽结果和保底。资格、扣券或扣次数、进度以及奖项应在现有玩法事务内一起提交。出站从已提交事实组合。重复投递沿用现有命令重放行为，并按实机证据决定端侧补帧。Buff 应以有效副本实例标识原子计次，第五次的状态须覆盖完整一局。棋盘或福引的账号共享、轮盘的角色进度分别按其原生证据归属。概率、无空奖与触发保底是三个独立规则，现有材料够确定幸运签的权重和三档必出，尚不能确定通用保底条件或福引的奖池。

**Unknown。** 幸运签的 `0x0435` 处理会修改客户端本地票券。直接照参照补通用 ACK 和库存快照可能造成重复显示扣减或动画无法完成。开窗启用项、`0x0435` 的实际成功与拒绝序列，以及 2016 日服福引对应的本地入口和内容，都缺配对实帧。本轮交付已证的协议记录与下面的采样路径。玩法接线应以采样结果决定，先避免在无验证的入口上产生扣券、发奖或持续 Buff。

## 用户安排实机时的取证顺序

1. 由用户安排独立 A21 trace 客户端和测试服务，使用和 dev 成对的 PVF、隔离账号及数据库快照。记录连接目标、客户端与 PVF 哈希。优先选能证实该活动原生启用的参照配置。10974 和活动信息 129 分属不同观察路径，分别测试。发放测试券前记录角色等级、容器、槽位、模板和堆叠量。
2. **幸运签。** 在城镇用装有至少两张 490000321 的同一槽位打开原生窗口。先开、关、重开，观察哪一步发包。按一次开始，记录上下行 selector、type、seq、正文和顺序，对账 `CMD 0x002C`、`NOTI 0x0435`、`NOTI 0x000E`、动画结果与实际余额。再测单张耗尽、无券、低等级历史券、停用、快速双击、请求后立即关窗及掉线后重登。优先抓一组成功及一组拒绝，避免仅凭屏幕判定。
3. **幸运签 Buff。** 对一次成功保留原抽奖索引及实发 Buff，同一局换房重载和断线重入，再连续进入新副本五次，记录入场、回城、重登与第六次。比对 Buff 通知及存储，确认扣次、最终清理和队友投影。结算前后各记一次背包与余次。
4. **抽签棋盘及公会转盘。** 棋盘用 NPC／活动图标分别进窗，采 `0x006C`、`0x0254–0x0256` 和 `0x0487`。比较未抽格、已抽格、机会用尽、追加机会、同账号切角色与活动停用。公会转盘在已确认开放的公会地下城窗口采两种 `0x04CB` 操作，分别记录上述 15/48 字节数据，验证无资格、回城重开及发奖归属。
5. **日服福引。** 若有可用的原生开放配置，先在普通决斗场确认快凪 NPC 与总力战日常的入口，记录任务条件、券到达、单抽／五连抽、兑换前后和 06:00 切期对应的实际帧。账号资格不足、券不足及窗口退出各取一组差分。若参照服也无入口，保留其客户端、PVF、活动开关与频道证据，继续确认活动身份。

后续自动验证覆盖权重区间和档位边界、事务回滚、重复请求、同账号／角色并发、关闭期次、断线恢复及收包次序。实机反馈应同时有客户端结果及服务端已提交状态。

## 本轮本地验证

`PvfProbe` 隔离构建成功，核对了双 A21 PVF 的轮盘资源及 dev 的券、商店、奖池和最低等级。台服旧 PVF 用随档旧版读取器复核。通过 Capstone 复读 A21 结果分支、原生窗口构包及公会转盘的同号应答。主线相关定向测试共 114 项通过（Protocol 14、Application 93、Host 7），覆盖普通消耗品、开罐解码及结算、托管活动投影参与者。产物在独立仓库的 `artifacts/a21-activity-94/`，其中 `tests.log` 和 `results/` 留有自动化结果。验证未启动游戏客户端，未用玩家库。
