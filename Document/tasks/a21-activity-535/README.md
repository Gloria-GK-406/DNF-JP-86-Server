# A21 麻将活动候选与验收

适用 [#535](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/535)，[总单 #547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 33 项。远端 Issue 为 OPEN，评论为空，GitHub 的阻塞依赖为空，时间线仅有标签及总单引用。工作树 `task/a21-activity-535` 起点与远端 `main` 同为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。查阅 Issue 时间线、PR 搜索、本地与远端分支名及服务端源码历史，未定位到已有麻将玩法交付或应复用的前序提交。

## 三方证据

| 来源与版本 | 已核实 | 适用边界 |
|---|---|---|
| A21 ClientStatic，ClientEvidence 镜像 `dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，镜像基址 `0x00400000` | `VA 0x0140D9E7 → 0x008A4610 → 0x008A44E0` 注册麻将协议。其初始化在 `VA 0x008A45AA–0x008A45B6` 解码路径并加载 `Event/chn_event/chn_MahjongEvent.evt`。加载器 `VA 0x02A30B70` 读取最低等级、最大参加数、最大回合、通关数和完成组数。专用窗口路径及开局、摸牌、弃牌、局态见下文协议链接。 | 确认 A21 保留国服 2015 的客户端代码和窗口。正常点击入口、活动开启来源和服务端结算未实机验证。 |
| 70Reference，`Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7` | ELF `.symtab` 的 349,389 个符号名和镜像 ASCII 搜索均无 `mahjong`、`mah-jong`、`majak` 命中。台服 2013-07-04 PVF 用其 legacy 归档读取器复查，321,277 个文件路径中无 `mahjong`。 | 这两份 70 样本未提供可用的麻将规则、状态或发奖参照。 |
| 上游 ServerS4A21 `5ea893b6056426d3e0167963d229a2a7efb7376c` | `Server/DfoServer/Network/Core/PacketTypesA21.cs` 与 `PacketTypes.cs` 含三条 CMD、两条 NOTI 的枚举。对 `Server/`、`Docs/`、`Tool/` 检索名称、协议号、NPC 和奖励 ID，仅定位到枚举，无对应 handler、规则或数据库状态。另查旧单体 `86JP@25e6f0af600b32e550a9126fff5758b602f42ce4`，也只见旧号枚举。 | 上游服务端的随附 PVF 与其参照客户端均保留国服麻将素材。旧号不能用于 A21，旧 `0x03FB` 在 A21 已用于婚房配偶定位相关路径。 |
| CurrentImplementation，任务分支 | 注册活动 `2248` 和五个协议。隔离宿主经正式解码、分发、SQLite 与出站编码完成四回合。测试 PVF 只补 `npc/npc.lst`。 | 远端主线仍只有协议普查记录。 |
| WireCaptured / ClientVerified | 检索仓内样本、协议 traces、客户端证据索引及共享取证目录，未找到五个协议对应的原版线样本或实机验收。 | 隔离宿主用合成请求和确定性测试牌面验证服务端闭环。 |

国服 2015 体验服的同期试玩记录描述暗黑城麻将桌、适正副本累计机会和凭证兑换，只用于交叉定位。日服官方在 **2018-03-28** 公布的麻将活动走通知图标，玩家和 NPC 比牌并各自打掉 10 张，奖品为点棒。日服这期规则与本镜像载入的四回合国服玩法不同，不能用于推定 A21 的日服启用记录。[国服 2015 同期试玩](https://www.qianzhan.com/game/detail/382/150309-0fa5f47d.html) · [日服 2018 官方公告](https://jp.nexon.com/news/132851)

同期体验服试玩还记录了登录首送一次、每三次推荐地下城追加一次，以及摸弃牌后凑顺子或对子。其体验服轮数和回合限额与 A21 PVF 不一致。2016 国服复刻记录的四回合奖励为逐轮 1、2、3、4 张，和 A21 PVF 相符。[2015 体验服实战说明](https://ol.gamersky.com/z/dnf/201503/531512.shtml) · [2016 国服维护活动报道](https://dnf.17173.com/content/05182016/101424268_all.shtml)

2016 年的玩法说明把点击暗黑城土豪金麻将桌列为参与方式。1123 的 A21 截图确认本候选的同名 NPC 菜单显示「商店」和「参加」。测试档案与 upstream-ref 的 `npc/chn_mahjong.npc` 均保留 `[item shop] 1236`、`[open event popupwindow] 0` 和 `[event open] 2248 50 40`。据此采用「麻将桌 → 参加 → 原生窗口 → 开局」作为入口验收路径。[同期玩法说明](https://www.ctmanga.com/a/dnfti-yan-fu-huo-dong-qiang-xian-kan-ma-jiang-da-tiao-zhan-huo-dong-wan-fa-gong-lue.html) · [2016 国服维护活动报道](https://dnf.17173.com/content/05182016/101424268_all.shtml)

## PVF 入口及玩家流程

以 ClientStore dev 挂载 `content:0.3.3-dev.1` 为本任务内容基线。档案 SHA-256 为 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。上游参照客户端 `content:upstream-ref` 的档案为 `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`，上游服务端随附档案为 `E0F24B1C7F33E6DF1CD82CFA4A709A2CDF4EF9D44BB30BF21277760C34CFB3F4`。

1. **入口与期次。** dev 的 `town/underfoot.twn` 第 2 区、`town/underfoot2.twn` 第 1 区均引用 `map/town/underfoot/underfoot_event.map`，该地图的 `[NPC]` 段含 `20066`。dev 保留该 NPC 文件及 `[event open] 2248 50 40`、`[open event popupwindow] 0` 和商店 `1236`，但 `npc/npc.lst` 没有登记 `20066`。另抽查正式档案 `content:0.3.5`，目录与地图表现相同。上游参照客户端有目录登记，活动广场地图的 `[NPC]` 段缺该项。两份档案中 `underfoot_dt_or_icewall2.map` 的同值位于 `[day specific attacked monster info]`，不能作为 NPC 入口依据。`2248` 目前只确认是 NPC 声明中的参数，当前启用投影、期次和该 NPC 点击到窗口 `0x01E2` 的实际行为待验。
2. **资格与机会。** `event/chn_event/chn_mahjongevent.evt` 写有最低等级 17、最大参加数 5、通关计数 3、最大回合 4。A21 的开局按钮另检查角色至少 20 级且机会数大于 0。优先验 20 级以上角色，在能开局后对照 17 至 19 级。国服历史报道提及每日 06:00 重置、公共频道参加及关闭窗口按失败处理，这些只作为取样变体。账号或角色归属、何时消耗、是否有初始次数，以及具体副本与周期间隔仍待验证。[国服 2015 公测活动汇总](https://dnf.17173.com/content/2015-03-12/20150312101815665_all.shtml)
3. **牌局推进。** A21 具备首次开局、发牌、摸牌、选牌弃牌、牌局投影、继续下一回合与败局表现。PVF 按回合配置完成组数 `3 / 3 / 3 / 4`、`[exchange]` 值 `15 / 10 / 8 / 5`，以及 NPC 和玩家牌面行。仍需同版证据确认牌面行选择算法、组的具体判法、摸弃何时消耗额度、判定顺序、回合结束和整局终止时的线序。币种相同的历史玩法说明不能确定这些细节。
4. **发奖和兑换。** PVF 的四个回合奖励档指向账号绑定物品 `10004875`，数量分别为 1 至 4。商店 `1236` 的七个条目均以该物品为 `[need material]` 兑换成本。国服同期报道为邮件投递，需要抓到中途失败和四回合完成各自的邮件结果，确认累计、发放时点、收件角色、重复发奖与重登表现。

[开局 CMD 0x0456](../../../protocol/game/client-to-server/0x0456.md) · [摸牌 CMD 0x0457](../../../protocol/game/client-to-server/0x0457.md) · [弃牌 CMD 0x0458](../../../protocol/game/client-to-server/0x0458.md) · [机会 NOTI 0x0445](../../../protocol/game/server-to-client/NOTI-0x0445.md) · [牌局 NOTI 0x0446](../../../protocol/game/server-to-client/NOTI-0x0446.md)

## 候选规则与正常入口

- 托管活动默认关闭。GM 页面配置有效期并启用「麻将挑战」，默认邮寄凭证。启用时冻结该期 PVF 规则。入口覆盖普通频道、至少 `max(20, PVF 最低等级)` 的城镇角色。默认只同步机会，保留 GM 自动唤起选项用于诊断。暗黑城活动广场的 NPC 和兑换沿用游戏原有资源。
- 每账号每游戏日有一次初始机会，每三次已结算的适正普通副本加一次，每日总机会最多五次。练习及特殊副本不计。日界线沿用当前服务器配置，默认 UTC+8 06:00。开始第一回合消耗一次，晋级不扣。关闭窗口后若无法继续，可以换区或重登结束旧局，次数不会退回。进行中的牌局绑定原会话和城镇停留。
- 首版每回合从三门、每种四张的牌组随机发 13 张。摸至 14 张、弃回 13 张，每次摸牌消耗一个交换额度。每张牌最多参与一组，候选组合为两张相同牌或同门连续三张。摸牌后满足组数即通过，否则在最后一次摸牌后结束。四回合组数为 `3 / 3 / 3 / 4`，额度为 `15 / 10 / 8 / 5`。牌面颜色对应本轮计算出的牌组。首版的牌序及牌组判法取自 PVF 数字和同期说明，PVF 预置 NPC／玩家牌面行留待实机对照。
- 每通过一轮即发送对应的 1、2、3、4 张凭证到当前角色邮箱。邮件保存 15 天，四轮共 10 张，失败只保留此前到账的奖励。机会和牌局由 SQLite 保存，邮件和当轮完成同事务写入。所属会话、轮次、牌面和请求序号限制重放及越序操作。

## 本地演练与 A21 实机

从独立服务端仓运行以下命令。用例自建 SQLite 和 HTTP 端口，走生产活动配置、三条协议和邮箱。固定牌面保证可重复演练胜负。

```powershell
dotnet test Server/tests/Dfo.Server.Host.Tests/Dfo.Server.Host.Tests.csproj -c Release --filter 'FullyQualifiedName~MahjongFlowTests'
```

用户安排实机时按以下顺序操作。

本轮隔离客户端使用 `Client-535` 的 `DfoLauncherLocal.exe`，连接 `127.0.0.1:53580`。测试库保留 1123 的原有登录和 86 级角色，GM 地址为 `http://127.0.0.1:53581/gm/`。进入普通频道后，先到暗黑城活动广场核对桌子和兑换菜单。若要单独验证显隐，保持角色在场，通过 GM 停用再启用，观察同一位置的麻将桌消失再出现。重新启用后，打一个回合，领邮件并查看凭证入包。

1123 实机首次点击 NPC「参加」后未生成牌局。服务端已发送计次和麻将桌显隐，同段日志里的 `0x02CC` 是商店限购查询。补发详细活动链接后，同账号实机触发了 `0x0456`、`0x0457`、`0x0458` 并存至第 3 轮。当时 GM 窗口唤起仍开启，服务器日志无法确定本次窗口由哪个入口打开。验收 NPC 时关闭自动唤起，请有剩余机会的角色直接点麻将桌「参加」，观察开窗及窗口内的开局操作。[活动链接证据](../../../protocol/game/server-to-client/NOTI-0x006C.md#麻将挑战535)

服务端按 PVF 分开发送活动开关 `2248` 和窗口条目 `458`。1123 复测仍无窗口。现场只读检查确认 A21 已将 `458` 解析为麻将窗口 `0x01E2`，却没有在 `chn_mahjong.npc` 的脚本缓存填入窗口绑定。缓存已读取「商店」和「参加」，而脚本后段的 `[field name]`、`[click area]` 和 `[event open]` 均未载入。同环境的 `chn_epic_tomb.npc` 缓存有一项绑定 `2210 280 187`，与该脚本的 `[event open]` 相同。

A21 点击处理在 `VA 0x025A7950` 分派「参加」动作 `0x95` 到 `VA 0x02593450`。该函数按 NPC 编号取缓存，遍历其 `+0x1240` 的 `[event open]` 条目，再由客户端活动管理器打开窗口。这一分支没有独立的开窗请求。隔离 PVF 将麻将桌的 `[event open] 458 50 40` 提前到 `[role]` 之前，沿用已有「参加」和商店项。自动回归验证两个服务端条目、无提示的次数帧以及四轮牌局。

2026-12-08 1123 在新版隔离客户端确认窗口正常打开。现场读回麻将桌缓存为 `458 50 40`，原生窗口 `0x01E2` 进入活动窗口列表，GM 仍关闭自动唤起。服务端处理了开局、摸牌和弃牌，本期账本已记录第 3 轮。

用户完成本轮实机验收，确认通关三次推荐地下城增加一次参加机会，且通过麻将回合后收到麻将硬币。

1. 准备独立 Host、临时 SQLite、空闲端口和 ClientStore 客户端。在两端使用同一份独立测试 PVF，由 ClientStore 登记并绑定测试客户端。
2. 普通频道登录一个至少 20 级的角色。在 GM 活动页配置包含当前时间的有效期，关闭自动唤起并启用活动。到暗黑城活动广场点击 NPC `20066` 的「参加」，预期打开原生麻将窗口并显示 1 次机会。「商店」应进入兑换商店 `1236`。另用 17 至 19 级对照。
3. 开局并抓 `0456`、`0446`、`0445`。核对 13 张手牌及次数从 1 降到 0。摸牌看第 14 张及剩余额度，点击所选牌弃回 13 张。用顺子或对子推进，逐步核对牌面颜色、下一轮开始及次数保持不变。
4. 分别记录一次中途失败和完整四轮，核对邮件凭证增量。领取后重登，核对邮箱、背包及未消耗机会。用 NPC Shop 兑换一项可负担商品，核对材料扣除。
5. 在新的游戏日做一次初始机会对照，之后完成三次适正普通副本回城，观察追加机会。加非适正副本、同账号角色切换、人工关闭窗口和下线重进等对照。留存五条协议的帧顺序和可见动画。

隔离 NPC PVF 可复用 `artifacts/a21-activity-535/live/Script-native-entry.pvf`，SHA-256 为 `05BB5E6D0F3FFEF31DD6F7DCA3C9CE968B6B0FBC65A58EE3C78934C61502C3A9`。需要复建时将下例最后一个参数指向新的测试文件。工具补 NPC 目录和菜单绑定，去掉活动广场的静态桌位以使用服务端显隐。

```powershell
dotnet run --project Tool/PvfMahjongNpcPatch -c Release -- 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf' 'D:/test/a21-mahjong/Script.pvf'
```

## 本地复核

- Release 单元与隔离宿主测试 3,006 项通过。麻将宿主用例覆盖 GM 启用、选角投影、合法和越序请求、四轮奖励各一次、末次摸牌失败、回城次数变化，以及关闭唤起和发奖后的牌局。
- 数据库迁移全套 88 项通过。GM 页面 202 项测试及生产构建通过。另用 dev PVF 跑通麻将规则读取，验证四轮配置、等级、次数和通关门槛。
- `dotnet build Tool/PvfProbe/PvfProbe.csproj --nologo -v quiet` 通过，使用只读探针比对上述档案。
- 真实 dev PVF 下运行 `dotnet test Server/tests/Dfo.Pvf.Tests/Dfo.Pvf.Tests.csproj -c Release`，83 项通过。覆盖 PVF 读取基线。
- 独立断言核对 dev 与 upstream 的规则头、NPC 索引、地图 `[NPC]` 段、事件声明及商店编号。7 份 Markdown 的新增本地链接可达，5 个协议页的机器区与基线相同。
- 最终 NPC 补丁读回 `20066 → chn_mahjong.npc` 和窗口绑定 `458 50 40`。验证 721,185 个档案条目，共替换目录、NPC 脚本和活动广场静态桌位三项。
- 当前全仓协议对账脚本只扫描 `Dfo.Server.Protocol`，无法解析 `Dfo.Server.Data` 中的入站消息目录。基线报 833 项，本分支报 835 项，新增两项都来自这一限制对麻将入口注册的解析。生产注册表及三个 CMD 已由独立宿主运行验证。
- 可复核内容的探针命令如下。切换 `PVF_ARCHIVE_PATH` 后同样可核上游参照。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
$probe = 'Tool/PvfProbe/bin/Debug/net10.0/PvfProbe.dll'
dotnet $probe lst npc/npc.lst 20066
dotnet $probe dump npc/chn_mahjong.npc
dotnet $probe dump event/chn_event/chn_mahjongevent.evt 24
dotnet $probe dump map/town/underfoot/underfoot_event.map 12000 |
    Select-String '(?<!\d)20066(?!\d)' -Context 1,1
dotnet $probe lst itemshop/itemshop.lst 1236
dotnet $probe lst stackable/stackable.lst 10004875
```
