# 每日首领塔活动首版

首版基于主线 `6c8895881`。用户已在隔离 A21 确认领主塔流程、活动面板、邀请函领取和通用物品获得提示。 [活动 #533](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/533) · [常规塔 #165](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/165)

## 候选规则

| 项目 | 首版规则 |
| --- | --- |
| 开放 | GM 活动「每日首领塔」（ID `2295`）默认停用，配置开始、结束时间后启用。日历提供活动说明，玩家从亡者峡谷原有领主之塔入口进图。 |
| 领取邀请函 | 达到当前领主塔最低入场等级的角色，结算推荐普通地下城满 5 次和 10 次后，在活动页各点一次「领取」。每档发一张邀请函 `2749110` 到背包，背包满时腾出空间后可重试。推荐等级沿用当前 PVF 及服务端等级区间规则，练习和其他玩法种类排除。 |
| 挑战 | 沿用 `2329` 的日常开放、已有补票和 `3505` 的专用八层流程。每位参加者入场消耗一张邀请函，沿用塔内掉落、结算和兑换。 |
| 额外奖励 | 每名角色当天第一次完整通关八层时额外获得强韧的亡灵碎片 `2749094`，默认 15 个。部署配置 `DailyBossTower__ClearFragments` 允许 1～100 个。同日再次通关只有原塔奖励。 |
| 结算与日切 | 推荐通关以服务器结算时刻计入，塔通关以末层完成时刻计入，首通碎片通过邮件发放。沿用服务器 `Game:DailyResetTime`，默认 UTC+8 06:00。领取标记与邀请函入包使用同一提交。旧测试版已积累的当日次数接续计算，已寄过的邀请函档位视为领取过。 |

首版按角色计数，把同期活动的额外碎片改为首次完整通关奖励。克雷娅的活动收集任务和隐藏怪概率变化留待取证。

## 为什么采用这条玩家路径

- 2015 年国服同期的体验服截图与正式期报道都支持「每日开塔、推荐地下城第 5 和第 10 次额外获票」。正式期报道还记录了限账号一名角色的收集任务和隐藏怪的 15 个碎片。 [新浪体验服截图及说明](https://dj.sina.com.cn/article/fxmazmz8942184.shtml) · [同期正式期玩法报道](https://www.chinaz.com/game/dnf/2015/1204/479261.shtml)
- **ContentStatic / Confirmed**。dev PVF `a97132dda09…` 中有 `ui/event/chn_event_2015/everyday_boss_tower/everyday_boss_tower.xui`。DGN3505 声明八层、最低 60 级和 `2749110 ×1`，碎片 `2749094` 与已有塔商店兑换相符。**ClientStatic / Confirmed**。A21 的 NOTI `0x0434` 识别事件 `2295` 并设置面板次数与两档领取位，CMD `0x04AE` 的动作 0 和 1 对应两档按钮。用户提供的 A21 面板截图显示两档各有一个「领取」按钮。 [状态协议](../../../protocol/game/server-to-client/NOTI-0x0434.md) · [领取协议](../../../protocol/game/client-to-server/0x04AE.md)
- **70Reference**。参考独立领主塔的逐层推进、每人准入和终局结算语义。**UpstreamReference**。ServerS4A21 仅发现 `EVERYDAY_BOSS_TOWER` 枚举和旧选角 `0x021F` 塔占位，无可复用的活动处理逻辑。**CurrentImplementation**。主线已有 3505 的完整运行时和常规入口的实机通过记录。 [70 与上游调查](../../LordTower-Research-20261019.md) · [常规塔验收](../../LordTower-Acceptance-20261019.md) · [上游枚举](https://gitgud.io/rewio/ServerS4A21/-/blob/1870c85860375f7232a022b6b1b98e78cf840e4f/Server/DfoServer/Network/Core/PacketTypesA21.cs#L2429)

## 克雷娅显隐

**ContentStatic / Confirmed**。dev PVF 将活动克雷娅 `20117` 登记到 `npc/Nea_event.npc`，资源声明 `[open visible event] 2295`。亡者峡谷 `2:9` 的地图未静态放置她。启用 `DailyBossTower__EnableTownNpc=true` 后，服务端在该区域按活动 `2295` 投影 `0x006C` 和 `0x027F`。坐标 `530,182` 是候选点位。活动开启时先撤后摆，关闭只撤；目标区域已有同 NPC 静态点位时跳过动态放置。塔内商人 ID 为 `1010`。 [城镇活动 NPC 显隐规范](../../TownEventNpcVisibility.md)

活动 NPC 资源没有商店或传送角色。玩家沿原有塔入口挑战，在「领主之塔天天闯」面板领取邀请函。用户实机确认了活动 NPC 可见和活动面板可打开。TCP 回归用真实 dev PVF 核对了 `2:9` 首次进入、原地启停和切区返回的帧序。

## 隔离演练

1. 启动独立 Client-533，用测试账号选择 86 级角色 1123。从暗黑城到亡者峡谷，在希莫娜附近确认只有一名活动克雷娅。留在原地，用 GM 活动管理停用再启用 `2295`，核对消失和重新出现。切区返回再核对一次。常规领主之塔 `2329` 保持开启。
2. 1123 打寂静城对 86 级推荐的普通地下城，例如光之舞会（DGN194）。完成结算后回城打开「领主之塔天天闯」，核对两档累计次数。满 5 次点左侧「领取」，满 10 次点右侧「领取」，每次核对客户端通用的物品获得提示、背包多一张邀请函及该档按钮不可再领。可以换另一张推荐图累积。练习、放弃和重开结果页均不增加次数。
3. 从亡者峡谷选原有领主之塔，记录入场前后邀请函差值为一张。清空每层再走门，打完第八层。回城后在邮箱查看「每日首领塔」的首次通关邮件，并核对附件数量。同日再打完整塔或重登，首次通关邮件仍只有一封。中途失败也不追加该奖。
4. 重登核对次数和领取状态，日切后核对两档归零。用同一角色完成 5 次后可再次领首档票，重新完整通塔后核对碎片邮件。需要排查时，用 trace 测试端核对面板 NOTI `0x0434`、两个按钮的 CMD `0x04AE` 和背包增量 NOTI `0x000E`。

2026-12-05 隔离服用 ClientStore 生成 trace 客户端，Launcher、GM、Channel、Game 分别使用回环端口 `53380`、`53381`、`53301`、`53311`。SQLite 以 1123 的独立验收快照通过 backup API 建立，迁移至 schema 65。账号资料和运行状态位于本工作树的 `artifacts/a21-activity-533/live/`。

**ClientVerified，2026-12-05。** 1123 在 A21 实机通关多张寂静城推荐普通地下城，完成两档面板领取。右侧 10 次档的最终提示复测使用隔离库预置的 10/10 可领状态。用户确认领取后的通用物品获得提示符合预期，数据库确认右侧已领且任务栏邀请函堆叠从 4 张增至 5 张。NPC 原地启停、背包满和跨日重置另由自动回归覆盖。 [商店堆叠品发放路径](../../../protocol/game/client-to-server/0x0015.md)

## 自动验证

- `dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --filter 'FullyQualifiedName~Daily_event_runs'` 通过。使用独立 SQLite，走普通通关结果 CMD `0x002E`、活动页领取 CMD `0x04AE` 和实际八层塔运行时，覆盖两张地图累计、结算后推送进度、未达标、背包满后重试、重复请求、末层回滚和日切。
- `dotnet test Server/tests/Dfo.Server.Networking.Tests -c Release --filter 'FullyQualifiedName~DailyBossTowerNpcWireTests'` 用真实 dev PVF 验证活动开启后下发空进度、旧版寄出的 5 次档无法再领、10 次档可领一次、原有 3 张票的槽以 `0x000E` 更新为 4 张，重复领取时不发背包更新。
- 变基至 `6c8895881` 后使用 dev PVF 重跑活动闭环、常规塔基础、托管活动、内容分层、次数存储和 TCP 场景，共 15 项通过。实机复测使用的独立 Host 已核对游戏登录、GM 登录及活动开放状态。
