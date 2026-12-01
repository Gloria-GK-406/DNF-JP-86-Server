# #82 公平决斗与数值投影

## 本轮交付

对照 [Issue #82](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/82)、当前服务端和 A21，确认是否有独立、可达的公平决斗规则。装备、属性、技能修正和消耗品规则须能绑定到明确场景，并由 A21 行为或静态消费路径证明。可确认的服务端缺口须走已存在的频道、房间与对局所有者，覆盖进入、同步、退出及普通场景隔离；入口、线序或规则缺证时，本轮交付证据和复测步骤。普通赛季 #83、王者战练习和街头决斗各有独立任务。

2026-11-30 查阅 Issue 正文和评论（仍开放，无评论）。分支 `task/a21-followup-82` 起点与远端 `main` 一致，提交为 `d51f0f5b367f137ff3db275be73098bd74918fa8`。任务文档、构建和验证使用本仓物理工作树。工作区外层的 `Document`、客户端与证据路径链接到 `E:\Project\DNF`，共享路径仅用于读取。

## 证据与裁定

现行 A21 `DNF.exe` SHA-256 为 `1f8244d3f7309bbe2fde4299e1863a894f6b28d5707bf01732980585b20b00dd`，dev `Script.pvf` 为 `a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`。静态探查使用 `ClientEvidence/binaries/DNF.unpacked-b1-full-e5a34bbf.exe`（SHA-256 `e5a34bbfcf5f7da99a71cbe6c4a7d10dd8ed700c68059f2c7ddafa3f141c0ee8`）。下列反汇编地址为 VA，减去 `0x00400000` 得 RVA。

| 范围 | 观察与证据等级 | 结论 |
| --- | --- | --- |
| 独立入口 | **ClientStatic / Confirmed**。`0x02AF3360` 按索引读 `0x04E20D50 + index×4`，`0x02AF3390` 反向查表。`0x02FEEB5C–0x02FEEB83` 解码 `0x036614BC` 和 `0x03661488` 后写表，索引 15 为 `CHANNEL_FAIR_PVP`，16 为 `CHANNEL_FAIR_FREEPVP`。`0x02AF33F0` 的普通 PvP 类型判断接受 8、13、24 等，跳过 15、16。 | **CurrentImplementation / Confirmed**。主线频道脚本及 `ChannelEntryDomainService.KindOf` 走 8、13、24，巅峰匹配用 8 加频道配置。现行 PVF 的 `etc/(r)pvpchannellist.etc`、`etc/matchingmode.etc` 与 `clientonly/pvpselectmodeui/pvpselectmodeui.co` 未提供已确认的独立公平入口。匹配菜单的四项是 1vs1、擂台赛、巅峰王者战、1:1 预选。**Unknown**。同版是否还有受活动或地区条件控制的独立入口。 |
| 地图与旧资源 | **PVF / Confirmed**。`town/town.lst` 的 10 指向 `Fair_PVP.twn`，包括普通大厅的 `Gate_Hendon.map`、`Hendon_Pub.map` 和 `Acto_` 地图。国服锦标赛资源 `etc/chn_tournament.etc` 另有频道、调度和奖励配置。**ClientStatic / Confirmed**。`0x026FE721` 解码路径 `Fair_PVP/Hendon_Pub_PVP.map`，`0x026FE731` 调用地图加载，用于练习场景。 | 普通大厅与练习都会使用 `fair_pvp` 目录。`Acto_` 地图和国服活动表缺少与本任务的入口绑定。`etc/linksystem/charactermanage.etc` 的 `[contents revision]` 中 `[pvp]`、`[fair pvp]`、`[assault]` 均为 0，这段属于冒险团资源，开关语义待证。 |
| 公平装备与属性 | **PVF / Confirmed**。`etc/fairpvpequipment.etc` 有职业分组与套装选择。其 `2220000` 可从装备表解析，物品描述标为公平决斗场频道专用。`etc/fairpvpstat.etc` 有职业和转职的固定属性，如 `job=0 / grow=0` 的最大 HP 为 58051。参照客户端 `upstream-ref` 的 PVF 同样包含两表。**ClientStatic / Confirmed**。`0x01649AA0` 的调试字符串分派将索引 17 命名为 `ENUM_ITEMSPACE_FAIRPVP_EQUIPSLOT`。 | **Unknown**。未找到装备表和属性表的 A21 生效入口、物品空间 17 的有效网络消费者或服务端替换时机。搜索 b1 `.text` 中指向 `.code` 的 38,050 个不同 `push imm32` 操作数并按 `0x027BACC0` 的格式解码，找到普通 `PvpParameter.etc`、公平频道名及练习地图，未找到两张公平表的直接引用。范围限于直接传址，计算路径、间接引用与服务端专用数据仍待证。 |
| 技能与职业平衡 | **ClientStatic / Confirmed**。`0x00A941A6` 和 `0x012C8AF0` 引用 `Etc/PvpParameter.etc`。**PVF / Confirmed**。该表含普通 PvP 均衡、独立的比赛及 APC 区段、职业速度上限和装备修正，技能另有各自的 `[pvp]` 段。**WireCaptured / ClientVerified**。CH50 已观察决斗技能切页、学习和换槽。 | **CurrentImplementation / Confirmed**。主线已使用独立 `SkillGroup.Duel`，房间投影读取角色当前决斗技能和实穿装备，王者战候选读取各角色的装备与决斗技能。**Unknown**。独立公平场景是否还有独有技能等级、冷却或职业修正，以及客户端和服务端各自的计算职责。 [主线规则](../../PvpDuel.md) · [CH50 取证](../pvp-duel/continuation/verification/ch50-skill-build-switch.md) |
| 消耗品与拒绝 | **CurrentImplementation / Confirmed**。`GameUseStackableCommand` 在 `IsPractice` 的练习房拒绝普通道具使用请求。现有 TCP 用例确认 CMD `0x002C` 拒绝且该槽数量不变。**ClientStatic / Confirmed**。`0x0295EBFD` 引用 `[disable pvp]`，该标签可在装备中观察。 | **Unknown**。未确认公平场景实际发送的道具请求、允许模板、服务端拒绝码或本地短路。练习房的拒绝规则和装备标签各自留在已有场景。 |
| 登录与战绩 | **ClientStatic / Confirmed**。[NOTI `0x0157`](../../../protocol/game/server-to-client/NOTI-0x0157.md) 的接收入口立即返回。[CMD `0x0177`](../../../protocol/game/client-to-server/0x0177.md) 由普通 HUD 动作查战绩。 | **Unknown**。目前没有公平流程的双向线序，也没有可用于数值投影的载荷。[既有决斗实机记录](../pvp-duel/verification/acceptance-review-20261126.md) 覆盖普通决斗和巅峰分支。 |

**参照。** 70 `df_game_r` 有 `CDataManager::initFairPVPSkillPoint`（`0x0835F1D6`）和 `fair_pvp::CFairPvPScore::UpdateScore`（`0x084A5A28`），表明旧公平玩法含独立技能与积分资料。ServerS4A21 `5ea893b` 的 `HandleFairPvpScore` 用 `0x0177` 提供第二、三季战绩统计。两套服务端只能解释历史命名和给出查证线索。 [70 与上游决斗调研](../pvp-duel/research.md#1-参照调研)

**本轮结果。** 交付证据和协议记录。独立公平入口、入场线序、装备与属性的实际消费者、技能及道具规则都有证据缺口，因此本轮没有实现公平数值投影。

## 自动验证

使用 dev PVF。复用现有 `CharacterizationHost` 和测试夹具的独立 SQLite 与空闲本机端口，`TMP`、`TEMP`、日志和测试输出均指定在 `artifacts/fair-pvp-82/`。覆盖频道准入、决斗技能与普通技能隔离、匹配、王者战、练习房以及普通道具请求。公平场景本身仍缺入口与线序，未进入自动用例。

- `dotnet build Tool/PvfProbe/PvfProbe.csproj -nologo`，通过。用 `files fairpvp`、`dump` 及 `lst` 复查资源、频道数据和样例装备。
- `dotnet test Server/86JP.Server.slnx --filter 'FullyQualifiedName~Pvp|FullyQualifiedName~ChannelEntryDomainServiceTests'`，386 项通过，其中真实 TCP 测试 25 项。日志为 `artifacts/fair-pvp-82/dotnet-test.log`。
- `dotnet test Server/86JP.Server.slnx --no-build --filter 'FullyQualifiedName~UseStackable|FullyQualifiedName~StackableActionOpening'`，50 项通过。日志为 `artifacts/fair-pvp-82/dotnet-items.log`。两组用例无重叠，均无失败或跳过。
- 新增的 13 个本地引用及两个协议页的机器区检查通过。全仓 `check-server-documentation-sync.py` 在基线与当前树均报告 786 项，完整输出逐字相同，包括现有 `ClientMessageType` 解析失败。全仓对账目前无法作为本轮通过项。

## A21 实机入口复核（2026-12-01）

**ClientVerified / 限本次环境。** 用户接手 A21 客户端后报告「没找到公平角斗场之类的入口」。测试服构建提交为 `1d83763d0`，使用上列 A21 客户端和 dev PVF。频道目录实测公布 CH11、CH50、CH60、CH68。服务端日志记录了本次窗口内的选角，并在 19:42:01 至 19:42:31（UTC+8）发送三次常规决斗频道信息应答 `0x00C3`。本次环境未配置独立公平频道类型 15、16，用户反馈仅覆盖其实际查看的界面。

原始运行资料留在工作树 `artifacts/fair-pvp-82/live/`，频道目录见 `channel-verification.log`，服务端帧记录见 `host.log`。本次没有公平入场的双向帧，装备、属性、技能修正及道具限制仍待确证。活动或地区条件下是否存在独立入口仍为 **Unknown**。

## 恢复取证条件

1. 取得能在同版 A21 到达独立公平入口的环境、原生样本或可复核的活动／地区启用证据后，记录可见入口、频道类型和条件，再捕获点击、登录、选角、进入及退出的双向帧。首次进入与重登各抓一次。
2. 进入同一公平场景后，用同职业、同转职、装备与强化不同的两名角色比较双方装备、属性面板、技能等级与冷却，记录同屏投影和对端所见。捕获变化前后帧并定位客户端读取字段，以确定公平数据的来源及生效时机。
3. 在候场、对战和离场后分别试用同一已知消耗品，记录客户端提示、是否发请求、ACK 和库存变化。用普通决斗和 PvE 作对照，复测退出、断线重登后的装备、技能和库存。若入口不可见，保存当时客户端、资源哈希及频道清单，保留触发条件为待证。
