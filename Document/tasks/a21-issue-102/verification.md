---
kind: rks-verification
decision: pass
---

# #102 验证记录

## 证据与交付边界

| 证据等级 | 可确认的内容 |
| --- | --- |
| ClientStatic / Confirmed | 固定 A21 `DNF.exe` SHA-256 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。复核 ClientEvidence 原转储 `6BD2746D…` 的 WDM `-1` 分支、地图筛选调用、难度上界比较和权限读宽。[原生选图](../../../protocol/game/server-to-client/NOTI-0x001B.md)、[权限消费](../../../protocol/game/server-to-client/NOTI-0x0005.md) |
| ContentStatic / Confirmed | 实读 dev 同版 `Script.pvf`，SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。漂流洞穴 WDM 中 150 的任务操作数为 `-1`。DGN150 声明最低 27 级、档位 0／1／2、普通迷宫和剧情迷宫。关联任务 1856、1857、1859、1863、1864 为 `[epic]`，14930 为 `[circle]`。 |
| WireCaptured / ClientVerified | 2026-09-20 的已有单人记录覆盖地图 150 的普通和冒险请求、实际入场和冒险局换房。权限由隔离夹具预置，重登再次显示普通／冒险。[抓包和验收记录](../dungeon-difficulty/manual-verification.md) |
| CurrentImplementation / Confirmed | `DungeonVisitDomainService` 在交互及普通再次挑战路径启用普通资格。地图主线与等级逐人检查，难度按 PVF 档位与当前队长账号判断。在材料规划、疲劳支出与创建房间之前拒绝。通关进度沿用原持久化事务及投影。 |
| 参照 | 70 的 `df_game_r`（SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`）有 `CheckQuestConnection`、`GetAppropriateMaze`，用于任务迷宫选择对照。ServerS4A21 的 `WorldMap.EvaluateDungeonAdmission` 与源版／v3.3 的 `DungeonDifficultyPermissionService` 用于对照地图准入和账号权限存储。 |
| Unknown | 官方 A21 对普通地下城未开图队员的组队判定与提示。WDM 条目的其它任务条件和原生特殊分支仍待取证。 |

## 自动验证

队长规则修订后，Release 全解决方案构建为 0 警告、0 错误。使用固定 dev PVF 的相关筛选共 295 项通过，0 失败、0 跳过。

| 测试项目 | 通过 | 决定性证据 |
| --- | ---: | --- |
| Application | 136 | 修订前，固定 PVF 150 的高权限队长／低权限队员用例复现无法入场。修订后，两种队长权限分别验证选图和再次挑战，高权限成员通过真实队长转让从槽位 1 带全队进入同一冒险 Run，低权限队长被拒且可改选普通。真实 PVF 150 仍检查队员等级和独立的主线前提。拒绝后无 Cell、Run 或疲劳支出。覆盖循环入口共用底座。 |
| Protocol | 151 | `PartySelectDungeonHandlerTests` 验证逐成员 `0005` 在 `001B` 前，队长有对应条目而队员为空。拒绝回归覆盖成员槽位、三种错误以及可重试。结算回归覆盖本服无需评分的进度触发。 |
| Persistence | 8 | `CharacterDungeonDifficultyTests` 验证同账号共享、跨账号独立、旧角色记录合并、重复通关幂等、回滚不持久化、重新打开 SQLite 后读取。 |

上一版 `612df1915` 的完整记录包括 Infrastructure 相关 25 项及隔离 Host 引导 1 项通过。该版四套全量扩展回归有 48 项失败。逐项用 `86259f8a9` 的独立 Git 归档、相同 PVF 和相同失败用例重跑，全部复现，用例身份和断言消息相同。分布为 Application 27、Protocol 1、Persistence 3、Infrastructure 17。该版协议台账检查在基线与任务分支输出一致的 726 条存量诊断。原始输出和 TRX 在工作树内忽略目录 `artifacts/a21-issue-102/`，供本机诊断。

## #103 集成

`9effe1421` 的 `Ordinary_interactive_entry_uses_one_cohort_and_one_settlement` 中，`difficulty` 用例只给队长解锁冒险，却预期返回队员槽位。集成时将其改为带队成功，再增加队长未解锁、队员已解锁时的拒绝及队长槽位检查。队员地图、等级、疲劳和会话失败仍各自验收。

## 2026-11-29 双人实机记录

- **Server runtime / Confirmed**：隔离服 CH10，A21Lead（10）邀请 A21Gate（11），服务端接受邀请、入队及换回 A21Lead 当队长。20:12:27 至 20:12:31，队长确认蜘蛛王国 150 后，服务端收到四次 `0x0010`，实际请求均为冒险。四次均判定 `MissingPrerequisite`，拒绝码 `0x13`，阻挡成员为槽位 1 的 A21Gate。随后两人回城，`runsEnded=0`。本机原始日志为 `artifacts/a21-issue-102/live/host.stdout.log`（3008、3026 至 3056 行）。
- **Server runtime / Confirmed**：同一队伍改选普通档后，20:14:08 至 20:14:10 共收到五次普通 `0x0010`，均因槽位 1 缺少地图前提而以 `0x13` 拒绝。两人回城时 `runsEnded=0`。同一日志见 3305 至 3334 行。
- **ClientVerified / 玩家反馈**：冒险和普通均能点击，两人均未进图，玩家未看到提示。按当前实现，服务端向队长登记正文为 `00 13 01` 的拒绝响应。该次环境未归档 `0x0010` 响应实帧。
- **测试库对照**：两轮拒绝后的读数与启动快照一致。A21Gate 无地图 150 的五个关联主线完成标志，A21Lead 与 A21Peer 均具备。在场角色的疲劳 `used` 和 `consumed_today` 均为 0，A、B 账号的地图 150 权限分别为 1 和 0（无记录视为 0）。
- **ClientVerified / 冒险入场与结算**：20:19:24，A21Lead 实际发起普通地下城 150 的冒险档，A21Peer 同队进入，两端完成首房加载并于 20:21:15 各自正式结算。请求通过了服务端对当前队长的校验，因而属于高权限队长带队；邀请记录中的发起者是 A21Peer。入场前 A、B 权限分别为 1、0，结算后实时测试库两账号均为 2，符合按实际通关档位解锁下一档。未采集该局入场与结算实帧。原始日志见 4137 至 4168、4549 至 4556 行。

## 86 版本的组队准入提示

- **官方公告**：日服 2016-12-07 更新为 Act21。2016-01-27 的组队改版说明区分普通、剧情、循环队伍，并明确剧情队共享队长当前主线。公告涉及普通地下城最低等级，未交代普通地图仅队友缺任务前置时的准入或提示。见 [日服 Act21 公告](https://arad.nexon.co.jp/news/update_view.aspx?no=7822)、[日服组队与剧情改版公告](https://arad.nexon.co.jp/news/update_view.aspx?no=6975)。
- **ClientStatic / Confirmed**：复核固定转储 `6BD2746D…53507`。`0x13` 分支在 RVA `0x00D0AC94` 取通用文案 `0x02D7`，在 `0x00D0ACC5` 调日志入口 RVA `0x023BE370`。仅特定公会标志命中时有额外可见提示 `0x11EF8`。这与普通蜘蛛王国实测点击静默一致。队员槽有效时，`0xAD` 仅在当前选图启用练习模式、队员角色对象存在且当日练习次数已用至少 3 次时选择 `0x1138A`「玩家[%s]的入场权限不足」。普通实战选取 `0x697F`「因[%s]超过进入上限次数」，无法表达未开图。见 [选图拒绝分支](../../../protocol/game/client-to-server/0x0010.md)。
- **其它原生提示**：`0x07` 的「队伍中有人未满足条件」分支查顺序地下城，测试 PVF 的 `etc/sequential_dungeon_info.etc` 七个 `[dungeon index check]` 分组均无 150。深渊在 `NOTI 0x001B` 有队友未完成深渊任务的提示，`NOTI 0x0105` 有重试阶段的队友资格提示。三条各有专用入口。[选图拒绝](../../../protocol/game/client-to-server/0x0010.md)、[深渊提示](../../../protocol/game/server-to-client/NOTI-0x001B.md)、[重试提示](../../../protocol/game/server-to-client/NOTI-0x0105.md)。
- **普通选图**：列表构建用选图端自己的任务管理器，RVA `0x0231D735` 把地图 ID 传给 `0x00A62D90`；确认路径 `0x0233AC70..0x0233AC95` 从已选记录取地图、难度并发包。A21Lead 带 A21Gate 时确实发出普通和冒险请求。
- **CurrentImplementation / 本服提示**：普通组选图因成员缺地图主线前置而拒绝时，队长收到同号拒绝，全队（包括未开图者）各收到一条 `NOTI 0x01F7 mode 2` 系统行。文案为「队员[A21Gate]尚未解锁该地下城，无法进入。」[服务端文本提示](../../../protocol/game/server-to-client/NOTI-0x01F7.md)。
- **ClientVerified / 双人全队提示**：用户确认 `d2ec32ed8` 的 A21Lead、A21Gate 两端聊天框均显示点名提示。20:51:56 普通档请求因槽位 1 缺地图前置被拒，20:52:00 两人回城，`runsEnded=0`。重启前快照与实时测试库比较，双方疲劳及地图 150 难度进度一致。本轮未归档提示实帧；三人及以上队伍由自动回归覆盖。
- **参照 / Unknown**：ServerS4A21 及 v3.3 的逐成员地图准入失败可映射 `0xAD` 加成员槽，未取得对应客户端界面或拒绝实帧。尚无原版 Act21 服务端针对普通蜘蛛王国「队长已开图、队员未开图」的响应实帧，原版判定及提示仍未知。

## 验收结论

全队提示版 Release 全解决方案构建 0 警告、0 错误。相关协议回归 162 项通过，覆盖两人及三人队伍、未开图者本人、队外角色、其它前置拒绝和重复尝试。队长先收到同号拒绝再收到提示，其余队员仅收到聊天系统行。

| 场景 | 结果与证据 |
| --- | --- |
| 逐人地图前置和全队提示 | 蜘蛛王国普通档拒绝没有开图的队友。两端实机均收到点名提示，回城无 Run，疲劳和权限未变。等级门及多成员收件范围由自动验证覆盖。 |
| 队长难度 | 高权限队长带未解锁冒险的成员进入冒险，已实机验证。用户确认低权限队长在正常客户端选图时无法选择冒险；本轮无这一路由的越权 `0x0010` 实帧。服务端拒绝及其无扣费、可重试由领域自动验证覆盖。 |
| 通关和账号共享 | 用户确认上一轮通关升级符合预期。该局可对照的服务端记录为冒险正式结算，B 从 0 升至 2。重启隔离 Host 后，20:53:40 从未参与该局的 A21Alt 打开选图，用户确认能看到同账号已解锁档位。测试库中 B 的地图 150 账号档位为 2，A21Alt 无角色级历史难度记录。普通档 0→1、重复不升档、回滚和重新打开 SQLite 由自动验证覆盖。 |

本轮 #102 实机验收已收口。完整复现可用 [双人步骤](manual-verification.md)。普通地下城全链路验收由 #104 归集。WDM 剩余规则以 #101 证据为准，组队会话及投递补偿由 #103 处理。

## PR 前主干同步验证

任务提交变基到 `8bc0f5a7b`。人工冲突仅在协议文档解决，`range-diff` 核对全队提示实现由实机产物的 `d2ec32ed8` 等价映射到 `42903063d`。上面的实机记录保留当时实际运行的提交。

- Release 全解决方案构建通过，0 警告、0 错误。`dotnet test Server/86JP.Server.slnx -c Release --no-build --no-restore --filter Category=Unit` 通过 2264 项。
- 相关协议回归 165 项、持久化回归 8 项通过。固定 dev PVF 的扩展 Application 筛选通过 329 项、失败 5 项。两项加载事务及三项幻影塔任务材料测试在 `8bc0f5a7b` 独立归档上以相同 PVF 复现，逐用例结果与断言一致。诊断 TRX 在本机忽略目录 `artifacts/a21-issue-102/`。
