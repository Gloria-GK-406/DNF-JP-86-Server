# A21 抽签、转盘与福引

[Issue #94](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/94) 属于 [#547 活动验收队列](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 27 项。首版接入原生抽签棋盘，包含奖池、权重、次数、保底和发奖。2026-12-04 读回 Issue 为 OPEN，无评论。远端 `main` 为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。

## 首版规则与开服演练

活动 ID **129**，GM 列表显示「幸运抽签」，默认停用。配置当前有效期并启用后，在普通频道的城镇用原生活动图标或已有抽签 NPC 打开棋盘。新期次按账号当日获取与消耗计算余额：普通频道首次选角入城给 1 次，每完成两次适级普通地下城结算给 1 次。周六、周日两种来源都翻倍。本服候选把地下城来源翻倍后的日上限定为 10 次，不含登录奖励。翻开一个隐藏格会抽奖并扣一次额度，原生结果窗口显示物品，附件寄到操作角色邮箱。关窗重开、断线重登或同账号切角色时，已翻格和次数从数据库恢复。

| 默认奖项 | 数量 | 权重 |
|---|---:|---:|
| 碎布片 `3030` | 8 | 70 |
| 法罗湾的珍珠 `3032` | 4 | 20 |
| 银锭 `3031` | 2 | 10 |

连续三次未抽到末档时，下一抽保底末档。自然抽中末档也清零保底。账号间进度独立，组队时各自翻格与领邮件。额度按 `Game:DailyResetTime`（默认 UTC+8 06:00）重置，每周四游戏日开始时重置 100 格棋盘及本周保底。已翻格重复请求返回原结果，既不消耗次数也不再发奖。期次结束、停止活动、非法格、额度不足、处于副本或非普通频道时拒绝翻格。

这轮选择了日服公告与 A21 数据均能支持的棋盘流程。日服历史活动还有登录、适级通关获取机会、奖励格特效及商店兑换。登录和适级通关按 2016 年流程接入；材料奖池、保底阈值、通关来源日上限的计算顺序及邮件投递为本服候选规则。幸运签 Buff、公会转盘与快凪决斗场福引保留为各自的后续入口。

配置时可在候选 Host 的本地配置中设置 `LuckyPick`。`EarnedChances` 默认 true；设为 false 时新期次改用 1–10 的固定 `DailyDraws`，兼容首版。保底阈值 `GuaranteedDraw` 接受 2 至七倍 `DailyDraws`。`Prizes` 有 2–10 档，末档为保底。奖项为 PVF 可邮寄的实体堆叠物品，单档数量 1–100，权重 1–100000。已启用过的期次使用冻结规则。改奖池或次数后，重启候选服并在 GM 创建新期次，再配置时间和启用。

```json
{
  "LuckyPick": {
    "EnableTownNpc": true,
    "EarnedChances": true,
    "DailyDraws": 3,
    "GuaranteedDraw": 4,
    "Prizes": [
      { "ItemId": 3030, "Count": 8, "Weight": 70 },
      { "ItemId": 3032, "Count": 4, "Weight": 20 },
      { "ItemId": 3031, "Count": 2, "Weight": 10 }
    ]
  }
}
```

1. 在用户安排的独立 Host 配置里设专用数据库、频道、HTTP 端口与 dev PVF，启用 `Networking:Enabled` 和 `GmWeb:Enabled`。空库直接建 v89。旧库用 SQLite backup API 制作一致快照，只对副本运行 `dotnet run --project Tool/DbMigrate -- <快照路径>`。使用 ClientStore 准备 trace 客户端连接该 Host。 [Host 配置](../../BuildAndTest.md) · [GM 登录](../../gm-web-admin.md)
2. 在 GM 打开「活动」→「幸运抽签」，把当前时间放进起止区间，保存后点「启用」。用普通频道角色进城，在活动栏打开棋盘。暗黑城活动广场（城镇 2、区域 2）可从抽签 NPC 3017 打开；赛丽亚房间已有静态 NPC 的地图变体仍走原生入口。记录活动信息 `006C` 与选角时棋盘快照 `0254`。若窗口未出现，保留活动栏、所用 PVF 哈希与收发帧。
3. 任选未翻格，核对 `0255` 给出的物品与收件箱一致，剩余次数减一（工作日仅领登录机会时 1→0）。关闭再打开，再断线重登，同账号换角色后核对同一棋盘。耗完余额后尝试另一个未翻格，应无新邮件；完成两次适级图并回城后再确认获得一次。
4. 为了在一次会话内验证保底，可用通关获取至少两次机会，演练期把 `GuaranteedDraw` 改为 2、末档权重改为 1、首档权重改为 100000。首次抽到普通档后，下一格必须出末档。重复选同一格、在副本内尝试和 GM 停用后尝试，核对邮件与额度。用隔离时钟或测试期间跨日、跨周四复测重置。

服务端按一个写事务通过 GrantByMailAsync 发放奖励，以期次、账号、周和格键作为邮件交付幂等键，核对一封邮件的数量后才写入翻格、计次与保底记录。失败回滚。选格、机会刷新和快照格式分别记在 [`0255`](../../../protocol/game/client-to-server/0x0255.md)、[`0256`](../../../protocol/game/client-to-server/0x0256.md) 和 [`0254`](../../../protocol/game/client-to-server/0x0254.md)。A21 实际开窗和发奖表现待用户验证。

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

## 实机跟进：点机器不等于领取机会

日服 [2015 年公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=6244) 与 [2016 年 5 月公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7258) 把获取次数、点击 NPC／活动图标开棋盘、点击隐藏格消耗次数明确分开。2015 年适级图每 4 次通关给机会，并有追加机会券；2016 年改为每 2 次适级通关给机会，周末翻倍。不同期次规则不能混同。

1123 在赛丽亚房间点 NPC 3017 观察到机会增加弹窗。A21 开窗前会发 `0256`；原生成功回包会触发该提示，哪怕余额不变。候选先在选角、回城和 GM 状态刷新同步 `0254`；这条快照会关闭已开棋盘，因此点「刮奖」只回静默的 `0256`，不再补发快照。开窗修复当时保留原日额度、奖池及邮件写入。后续新期次按下节接入通关和周末规则；本次未改客户端资源。复验顺序：点机器和活动图标开棋盘 → 关窗重开确认无额外弹窗或增次 → 点一格扣一次并收一封邮件。

## 2016 年获取次数接线

- 账号在同一游戏日第一次在普通频道成功选角，入场事务记一次登录。换角、重新连接和开关棋盘均不重发；跨 06:00 持续在线时，要重新选角才记新日登录。
- 适级判定复用本服推荐等级。只采用真实结算完成的普通地下城，不计练习、特殊玩法或不适级通关，并沿用活动通关账本对账号和 run ID 去重。按账号当日计数，两次一组，不跨日结转；回城同步棋盘现有次数，不伪造追加机会提示。
- v89 仅新增日进度。既有已冻结期次的棋盘和固定额度保持原样；要启用这套规则，先在 GM 给活动 129 创建新期次并启用，再让玩家选角进入。爆炸格、追加机会券、历史兑换及奖励名单不在本轮。
- 1123 实机：工作日进城开板应先见 1 次；点一格耗完后重登仍为 0；连打 2 次适级普通图并回城，余额应为 1。周末登录与每对适级通关分别给 2 次，通关来源最多累计 10 次。日余额和周棋盘沿用 06:00 重置。

## 周重置与客户端文案

A21 配对测试客户端棋盘内显示的 2016-10-06 至 2016-11-03 期次写明：刮奖次数每天凌晨 6 点重置，刮奖板每周四凌晨 6 点重置。本候选按此客户端文案采用周四游戏日起点（隔离服配置为北京时间 06:00），不采用 2016 年 5 月日服另一活动期次的周三。周三日重置只刷新次数，不刷新棋盘和本周保底。周四重置不回收已发邮件。

已有周三分桶的测试库不要在周界线前切换，以免现有棋盘提前不可见；在周四 06:00 新游戏日首次抽奖前切换新版。无需修改数据库结构，旧分桶记录保留。

## 推荐地下城进度显示

实机 1123 单次登录翻牌后，当前期次的适级通关记录仍为 0，但棋盘显示「完成」。A21 把下一档为 0（含 `0254` 末标志非零时）画成完成图，不代表真的满足通关条件。客户端从 `event/kingofpickevent.evt` 的 `[condition reward bonus]` 选取下一档，现行基线档位是 4、8、…、40，不等于本服每两次通关的规则。

用 `dotnet run --project Tool/PvfLuckyPickProgressPatch -- <原档> <新档>` 生成候选。补丁只替换该活动十个门槛为 2、4、…、20；PVF 其他条件、在线奖励档和游戏资产不变。用 ClientStore `derive` 创建独立内容版本，配对的测试 Host 与客户端都须用同一派生档。Host 仅在识别到匹配门槛且处于获取次数期次时投影真实通关数，旧档或固定额度期次沿用兼容显示；不伪造通关或追加奖励，不改数据库结构。

实机：当天没有适级通关时应显示 0/2；第一次回城显示 1/2 且不增次；第二次显示 2/4 并获得一次（周末两次）。通关来源达到上限才显示完成：平日 20 次、周末 10 次。在线 15 分钟一栏不在本轮。

## 自动演练

从仓库根设置 `PVF_ARCHIVE_PATH` 指向 dev PVF，再运行以下命令。Host 测试使用独立临时 SQLite 与本地临时 HTTP 端口，通过 GM 配置和启用活动，以真实解码、分发与编码运行选格，再核对数据库及邮箱。用例包含同格并发、换角色重连、游戏日和周重置、保底、奖池边界、停用拒绝、注入邮件写入故障后回滚，以及真实 PVF 奖励投递。

```powershell
dotnet test Server/tests/Dfo.Server.Host.Tests --filter 'FullyQualifiedName~LuckyPickFlowTests'
dotnet test Server/tests/Dfo.Server.Networking.Tests --filter 'FullyQualifiedName~LuckyPickNpcWireTests'
dotnet test Tool/DbMigrate.Tests --filter 'FullyQualifiedName~ManagedEventConfigurationMigrationTests'
```

原首版（变基前）通过 Host 定向回归 47 项（包含真实 dev PVF）、服务端 Unit 分类 3009 项、迁移 88 项、GM 前端 202 项，GM 前端构建成功。各测试组独立计数。日志和 TRX 位于任务工作树 `artifacts/a21-activity-94/`。


## 2026-12-09 主线变基与实机入口

基线 `b6e6574a4`，数据库 v88。dev PVF 的暗黑城赛丽亚房间（2:0）经导入最终使用两个区域地图变体，`(r)` 有抽签 NPC 3017，`(f)` 无。服务端缺少客户端此处的变体身份，不能在 2:0 动态补点而造成重复。已有静态点位保留 NPC 声明的 `[open visible event] 129`，由 `006C` 投影活动。独立部署开关 `LuckyPick:EnableTownNpc` 启用时，在已核对无 3017 静态点位的暗黑城活动广场 2:2 动态提供 NPC（候选坐标 1000,245，朝右）；在线启用先撤后放、停用只撤。该路径复用 027F，未修改客户端/PVF。真实客户端实体、菜单及开窗待实机。

变基后自动验证：抽签 Host 回归 9/9（含真实 dev PVF、重复抽取、保底、写入失败回滚）；实际 TCP 显隐回归 1/1（原生点位不重复、活动广场启停与重新进入）；托管活动迁移回归 5/5。GM 前端构建、Release Host 发布成功。隔离测试副本来自 #516 的 1123 测试库，经 SQLite backup API 复制后 v83 → v88；quick_check=ok，角色 2、账号 4、等级 86，初始抽签记录为空。活动 129 已配置并启用。测试客户端与服务端使用同一 dev PVF。真实客户端未启动，后续以用户实测为准。
