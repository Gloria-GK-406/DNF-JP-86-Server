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
| CurrentImplementation / Confirmed | `DungeonVisitDomainService` 在交互及普通再次挑战路径启用普通资格。内容源复用 DGN 迷宫任务关联，规则层按任务类别取主线，准入层按成员读取等级、任务状态和账号权限。在材料规划、疲劳支出与创建房间之前拒绝。通关进度沿用原持久化事务及投影。 |
| 参照 | 70 的 `df_game_r`（SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`）有 `CheckQuestConnection`、`GetAppropriateMaze`，用于任务迷宫选择对照。ServerS4A21 的 `WorldMap.EvaluateDungeonAdmission` 与源版／v3.3 的 `DungeonDifficultyPermissionService` 用于对照地图准入和账号权限存储。 |
| Unknown | A21 双人权限不一致时两端地图和难度展示、先拦截的位置、拒绝提示与重选行为。本次服务端规则限定在有证据的 DGN 主线前提，WDM 条目的其它任务条件和原生特殊分支仍待取证。 |

## 自动验证

固定 PVF 下，Release 全解决方案构建为 0 警告、0 错误。相关筛选共 290 项通过，0 失败、0 跳过。

| 测试项目 | 通过 | 决定性证据 |
| --- | ---: | --- |
| Application | 105 | 旧代码会让低权限队员通过普通冒险确认。修正后，混合权限失败于该队员。真实 PVF 150 测试分别触发等级不足、关联主线不足、冒险未开放，并确认失败后没有 Cell、Run、疲劳支出。改选普通创建一局，角色持有剧情任务时仍选普通迷宫。 |
| Protocol | 151 | `PartySelectDungeonHandlerTests` 验证逐成员 `0005` 在 `001B` 前，队长有对应条目而队员为空。拒绝回归覆盖成员槽位、三种错误以及可重试。结算回归覆盖本服无需评分的进度触发。 |
| Infrastructure | 25 | `PvfDungeonDefinitionSourceTests` 验证地下城内容及固定档位等现有边界。 |
| Persistence | 8 | `CharacterDungeonDifficultyTests` 验证同账号共享、跨账号独立、旧角色记录合并、重复通关幂等、回滚不持久化、重新打开 SQLite 后读取。 |
| Host | 1 | `LauncherAuthenticationEndToEndTests` 使用独立临时库和动态选取的空闲端口，验证发布 Host 引导与连接。 |

四套全量扩展回归有 48 项失败。逐项用 `86259f8a9` 的独立 Git 归档、相同 PVF 和相同失败用例重跑，全部复现，用例身份和断言消息相同。分布为 Application 27、Protocol 1、Persistence 3、Infrastructure 17。协议台账检查同样在基线与本分支输出一致的 726 条存量诊断。原始输出和 TRX 在工作树内忽略目录 `artifacts/a21-issue-102/`，供本机诊断。

## 待实机

按 [双人步骤](manual-verification.md) 记录地图前置差异、难度差异、共同普通通关和同账号换角。区分 A21 本地拦截与服务端收到请求后的拒绝。普通地下城全链路验收由 #104 归集。WDM 剩余规则以 #101 证据为准，组队会话及投递补偿由 #103 处理。
