---
kind: rks-verification
decision: manual_required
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
| Unknown | A21 双人难度权限不同时的难度展示、队长切换、成功入场及其余拒绝场景。WDM 条目的其它任务条件和原生特殊分支仍待取证。 |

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
- **测试库对照**：启动快照与实时库均显示 A21Gate 无地图 150 的五个关联主线完成标志，A21Lead 与 A21Peer 均具备。两名在场角色的疲劳 `used` 和 `consumed_today` 前后均为 0。A、B 账号的地图 150 权限分别仍为 1 和 0（无记录视为 0）。

## 待实机

按 [双人步骤](manual-verification.md) 换 A21Peer，验收同队换队长前后的难度差异、共同普通通关和同账号换角。普通地下城全链路验收由 #104 归集。WDM 剩余规则以 #101 证据为准，组队会话及投递补偿由 #103 处理。
