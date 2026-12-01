# #73 古代之门内容核对与采样

## 普通与魂古代门房

**ContentStatic / Confirmed。** 现行 dev `a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`、release `e1f3a25c93502708d499283cf7a6b8840edb39c354ceb09ccb9e1133f3c123f2` 和上游 `8fa275a3fc91b482d66a2dcd744acf3d309ba95eadc23bbbb0c209e9c2dedfd7` 的 `etc/ancientgate.etc` 解码一致。dev `worldmap/Ancient.wdm` 只列下表入口 ID。`dungeon/dungeon.lst` 对应入口定义均无 `[ancient gate pos]`，配对变体的 `[ancient gate pos]` 与 `[map specification]` 指向下表房间。该配对来自名单邻接、DGN 路径和 MAP 的 `[dungeon]` 归属，运行时如何选中变体待证。

| 地图 | 普通入口 → 带门 DGN → MAP | 魂古代入口 → 带门 DGN → MAP | 门房格 | 被动门物件 |
| --- | --- | --- | --- | --- |
| 王的遗迹 | `33 → 5040 → 55809` | `200 → 5047 → 55810` | `(2,0)` | `140306` |
| 比尔马克 | `1500 → 5041 → 55811` | `201 → 5048 → 55812` | `(3,0)` | `140306` |
| 悲鸣洞穴 | `1501 → 5042 → 55813` | `202 → 5049 → 55814` | `(2,0)` | `140306` |
| 诺伊佩拉 | `1502 → 5043 → 55815` | `203 → 5050 → 55816` | `(3,1)` | `140307` |
| 幽灵列车 | `1504 → 5044 → 55817` | `204 → 5051 → 55818` | `(2,1)` | `140309` |
| 痛苦之村 | `1506 → 5045 → 55819` | `205 → 5052 → 55820` | `(2,1)` | `140307` |
| 卡勒特指挥部 | `1507 → 5046 → 55821` | `206 → 5053 → 55822` | `(3,0)` | `140312` |

`map/map.lst` 的普通门房全部摆放 `59272`，魂门房全部摆放 `59275`。`monster/monster.lst` 都命名为「昨日之巴斯顿」，分别指向 `NewMonsters/Ancient_Legend/Basten/Basten.mob` 和 `NewMonsters/Ancient_Legend/R_Basten/Basten.mob`。王的遗迹物件 `140306` 指向 `ActionObject/AncientGate/Gate1_front.obj`，定义有开闭动作和 `[do not pass]`。门房与守护者使用 `Ancient_Legend` 内容族。`Event/TimeTrain`、`TimeGate/TimeLord` 同名怪，以及 `chn_event_20160114_ancient_dungeon` 财宝猎人药水均有自己的路径与机制。

## 守护者奖励

三份 PVF 的 `etc/independent_drop.etc` 中，按怪物 ID 核对得到相同的完整加权池。五档概率列和人数试投列是原始数据，尚无 A21 线证确认首遇检查在抽取前还是领取前应用。

| 怪物 | 五档概率列 | 人数试投列 | 池内条目 / 权重和 |
| --- | --- | --- | --- |
| 普通 `59272` | `333496` ×5 | `1 2 3 4` | 272 / 333496 |
| 魂 `59275` | `499869` ×5 | `1 2 3 4` | 278 / 500871 |

[当前独立掉落规则](../../../Server/src/Dfo.Server.Application/World/IndependentDropRuleService.cs) 会按怪物和难度读表并按人数试投，缺门专用的角色首遇约束。把守护者直接放进普通房间会让通用规则处理它。此处的整数列不能直接当作每角色最终获得装备的概率。现行 PVF 尚未定位守护者到必给材料壶 ID／数量的权威关系。`stackable/cash/booster_gateancient.stk` 和 `booster_gatelegendary.stk` 的 `[booster info]` 为 `[cera]` 奖池。该命名不足以连接守护者奖励。

## 自动验证

- `dotnet build Tool/PvfProbe/PvfProbe.csproj` 成功，0 警告、0 错误。使用 `dump etc/ancientgate.etc`、`dump worldmap/ancient.wdm`、`lst dungeon/dungeon.lst <id> 10000`、`lst map/map.lst <id> 10000`、`dump etc/independent_drop.etc 1000000`，脚本核对 28 个 DGN、14 个门房和三份档案的配置与守护者装备池，全部通过。
- `Dfo.Server.Protocol.Tests` 以 `DungeonClearCodecTests|DungeonSelection|SelectDungeonHandlerTests` 过滤，通过 133 项。现行 `001B`、`0023` 的回归覆盖当前投影，古代之门流水待线证。
- `Dfo.Server.Infrastructure.Tests` 使用 dev PVF，`PvfDungeonDefinitionSourceTests` 及 `Restored_ancient_random_dailies` 通过 25 项、跳过 1 项。跳过项要求额外恢复后的远古每日任务档案。扩大到两个内容测试类时，通过 67、跳过 2、失败 1。失败项 `Projects_every_neutral_eligibility_input_from_the_real_archive` 在未改动的基线上按旧 `c5cce534…` PVF 快照断言 3295 条，实际 dev 档案为 3255 条。[快照断言](../../../Server/tests/Dfo.Server.Infrastructure.Tests/Content/PvfQuestDefinitionSourceTests.cs#L260)
- `Dfo.Server.Application.Tests` 以 `Fixed_ancient_difficulty|Ancient_dailies|IndependentDropRuleServiceTests` 过滤，使用 dev PVF 通过 29 项。既有全表缓存快照断言 3046 行，当前档案为 3179 行，故该项失败。缺真实 PVF 时，同一测试组通过 29 项并跳过快照用例。[全表断言](../../../Server/tests/Dfo.Server.Application.Tests/World/IndependentDropRuleServiceTests.cs#L220)
- `check-acceptance.py` 在基线与本轮文档上均报告同样的 3 个旧问题：45 篇协议无普查身份，以及 `00B3`、`00E0` 页面缺身份区。注册覆盖检查 `check-server-documentation-sync.py` 在基线同样无法解析现行 C# 消息标识，新增文档链接经直接检查可达。`git diff --check` 通过。

## 待安排的 A21 采样

参考端应具备实际古代之门功能。现有主线可用于普通入场对照，ServerS4A21 当前调查仅定位到枚举。可以先向用户收集已有成功录像与配套双向抓包，随后再约实机窗口。

1. 使用同一 A21 版本、Lv.85+ 已解锁远古及魂门口的两个角色，在 CH100 保存客户端和 PVF 哈希。以王的遗迹为可复现地图，分别采未创建队伍的单刷、主动创建单人队伍和双人队伍的选图、通关和回选。记录狮子图标、`001B` 偏移 4、`0023` 尾部第二个 `u32` 和所有 `NOTI 02FC`。
2. 连续普通图通关，插入一次魂图，记录完成次序、难度、队伍实例与成员变更前后的值。至少采到一次实际出门及一次同关注值未出门的会话（若会出现）。比较先出现非零值还是先切换 DGN，连续保留 `CMD 0010`、`NOTI 001C/001D`、进入门房的客户端命令及服务端回应。双端各记录地图、坐标、守护者和掉落归属。
3. 第一局看到门后中途退出，另一局击杀守护者后退出，再对照完整通关。逐场核对关注度是否重置以及变更所在帧；比较换队长、加入／离队、解散重组、重登和切频道后的值。
4. 让当日首遇与已遇角色同队，记录守护者死亡、地面物品、拾取归属与结算卡，取材料壶 ID 和数量。跨 06:00 后保留同队复测，分别核对角色奖励资格和关注度。普通副本、远古每日与镇魂开光仅作回归对照。

## 普通王的遗迹零关注度对照

2026-12-01，用户用隔离库的 86 级剑神 `Gate73A` 在 CH100 单人通关 `33`。服务端 `ff644bb2e`，客户端 DNF.exe `1F8244D3…B00DD`，`Script.pvf` 为 dev `A97132DD…CFCD2`。20:26:51 入场，首房 `4801`，20:28:18 在房 `4806` 击杀首领完成结算，20:28:22 免费翻牌，20:28:29 离场请求获处理。来源为隔离目录的 `sample-control/host.stdout.log`，时间均为 UTC+8。

**WireCaptured。** `Client-73-Control-A/clienthack-a21-card-trace.log` 记录 `2026-12-01T12:28:18.647Z` 的 `0023` 下行 346 字节正文，未截断。古代关注度位于字节 328，值为 0。正文 SHA-256 `C75C648B56D4E1D3AF95A4C3B83A84AF609BE36BF5DD4EE955CC6754035498DD`。[正文样本](../../../protocol/game/server-to-client/samples/NOTI-0x0023-20261201-01.hex)

首局的发布补丁包含 `0050` 卡牌定向记录，可核对结算正文和卡片。全量记录客户端 `Client-73-Trace-A` 使用已登记的 `debug:20261115.4`，启动时 `0100_NetworkHook` 初始化失败且游戏退出。后续回用 `Client-73-Control-A`，通过服务端记录和独立 TCP 对照补充该客户端可记录的 `0023`。

在只有对照服的情况下，下一轮可在独立采样构建里发送 A21 已知字段，比较 `0`、引导线 `83`、上限 `100` 的狮子图标与进入下一张图时的客户端请求。带门变体的走图和守护者另做定向探查。由探针设置的数值和房间只能验证客户端消费行为，实际出现概率、奖励分配与状态重置仍待独立证据。

## 镇魂曲模式入场与通关

**ClientVerified。** 2026-12-01，用户在 CH100 的选图页用「镇魂曲模式」按钮进入并通关魂·王的遗迹，报告难度与普通图不同，并观察到两个守护和两个炎。服务端日志在 20:35:16 记录实际 `DGN 200`、首房 `17200`；20:38:14 在 `17205` 完成结算并记录 8 次击杀。普通 `33` 的对照局为 `4801 → 4806`、6 次击杀。两局请求档位均为 `Tier2`，模式差异体现在进入另一套地图和怪物配置。

**WireCaptured。** 同次 `0023` 于 `2026-12-01T12:38:14.841Z` 由定向卡牌抓包记录，正文 362 字节，古代关注度偏移 344，值为 `0`。正文 SHA-256 `844F0043A7C63C3C46F387E09C8D0BC4E1870540DEDF25FFCD1CD8296EDAA0C5`。[正文样本](../../../protocol/game/server-to-client/samples/NOTI-0x0023-20261201-02.hex)

## 古代之门注视度隔离探针

2026-12-01 从同一基线的源码导出目录构建探针（0 警告、0 错误）。运行目录为任务工作树内的 `artifacts/a21-issue-73/attention-probe`，使用控制服数据库的 SQLite backup API 副本及独立 Gate、Channel 和 Game 端口。实机回用 `Client-73-Control-A`，连接探针时使用同一 A21 原始 exe 和 dev PVF。

探针输入三列依次控制 `001B` 偏移 4、`0023` 尾部第二个 `u32`、`001B` 之后可选的 `NOTI 02FC`。`-` 表示不附发独立通知。登录独立服的 TCP 验证确认 `001B` 在 0、83、100 时正文均为 37 字节，且在 `001B=0` 后收到独立 `02FC=100` 的 `64 00 00 00`。另以部署的 `0023` 编码器核对 0、83、100 三组，均只更改 274 字节测试正文的偏移 256 处四字节字段。

**ClientVerified（探针）。** 20:43:34，CH100 的 `Gate73A` 无队进入远古选图，隔离服下发 `001B=83`，用户报告无狮子图标。回城后主动创建单人队伍，20:44:36 的 `SET_PARTY_INFO` 成功，用户随后看到狮子图标及「关注度高」。20:45:55 与 20:46:16 在单人队伍中重新选图，隔离服下发 `001B=100`。用户先报告「关注度高」，随后看到「非常高」，两次均未报告百分比。看到「非常高」时，切到 0 后的新一轮选图通知尚未发出。

20:47:58，单人队伍重新打开选图，隔离服只发 `001B=0`，用户报告关注度变成「无」，并且没有找到狮子图标。20:48:24 至 20:50:01 用同一角色多次重新选图，日志逐次记录 `001B=0` 后再发 `02FC=100`。用户在这轮观察到狮子图标变色并提供截图，确认独立的四字节通知可更新队伍关注度显示。这组样本覆盖选图界面，实际出现古代之门时的入场演出仍待采样。

关注度显示和「镇魂曲模式」按钮各自独立。日服同期公告把古代空间列为普通与魂古代共有的队伍遭遇，现行 PVF 为两种模式各配一套带门变体，见上表。每次通关增量、抽选条件和关注度重置时机仍待核实。[日服 2016 年 7 月公告](https://arad.nexon.co.jp/news/update_view.aspx?no=7398)
