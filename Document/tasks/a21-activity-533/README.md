# 每日首领塔活动首版

基线为远端主线 `6352d39b2`。既有八层领主塔任务已关闭，本地活动候选待 A21 实机验收。 [活动 #533](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/533) · [常规塔 #165](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/165)

## 候选规则

| 项目 | 首版规则 |
| --- | --- |
| 开放 | GM 活动「每日首领塔」（本服 ID `20533`）默认停用，配置开始、结束时间后启用。日历提供活动说明，玩家从亡者峡谷原有领主之塔入口进图。 |
| 赚取邀请函 | 达到当前领主塔最低入场等级的角色，结算推荐普通地下城第 5 次和第 10 次时各获一张邀请函 `2749110`。推荐等级沿用当前 PVF 及服务端等级区间规则，练习和其他玩法种类排除。 |
| 挑战 | 沿用 `2329` 的日常开放、已有补票和 `3505` 的专用八层流程。每位参加者入场消耗一张邀请函，沿用塔内掉落、结算和兑换。 |
| 额外奖励 | 每名角色当天第一次完整通关八层时额外获得强韧的亡灵碎片 `2749094`，默认 15 个。部署配置 `DailyBossTower__ClearFragments` 允许 1～100 个。同日再次通关只有原塔奖励。 |
| 结算与日切 | 活动奖励自动发到该角色的游戏邮箱。推荐通关以服务器结算时刻计入，塔通关以末层完成时刻计入。沿用服务器 `Game:DailyResetTime`，默认 UTC+8 06:00。进度和发奖在对应结算事务内一同提交。 |

首版按角色计数，把同期活动的额外碎片改为首次完整通关奖励。克雷娅的活动收集任务、隐藏怪概率变化和原生专窗属于后续实机取证范围。

## 为什么采用这条玩家路径

- 2015 年国服同期的体验服截图与正式期报道都支持「每日开塔、推荐地下城第 5 和第 10 次额外获票」。正式期报道还记录了限账号一名角色的收集任务和隐藏怪的 15 个碎片。 [新浪体验服截图及说明](https://dj.sina.com.cn/article/fxmazmz8942184.shtml) · [同期正式期玩法报道](https://www.chinaz.com/game/dnf/2015/1204/479261.shtml)
- **ContentStatic / Confirmed**。dev PVF `a97132dda09…` 中有 `ui/event/chn_event_2015/everyday_boss_tower/everyday_boss_tower.xui`。DGN3505 声明八层、最低 60 级和 `2749110 ×1`，碎片 `2749094` 与已有塔商店兑换相符。**ClientStatic / Confirmed**。原生 CMD `0x04AE` 有两条 18B 路径，动作区别与成功分支见 [协议记录](../../../protocol/game/client-to-server/0x04AE.md)。专窗的活动 ID、动作业务、入口开放条件和实机结果仍待采样。
- **70Reference**。参考独立领主塔的逐层推进、每人准入和终局结算语义。**UpstreamReference**。ServerS4A21 仅发现 `EVERYDAY_BOSS_TOWER` 枚举和旧选角 `0x021F` 塔占位，无可复用的活动处理逻辑。**CurrentImplementation**。主线已有 3505 的完整运行时和常规入口的实机通过记录。 [70 与上游调查](../../LordTower-Research-20261019.md) · [常规塔验收](../../LordTower-Acceptance-20261019.md) · [上游枚举](https://gitgud.io/rewio/ServerS4A21/-/blob/1870c85860375f7232a022b6b1b98e78cf840e4f/Server/DfoServer/Network/Core/PacketTypesA21.cs#L2429)

## 隔离演练

1. 用本分支构建 Host 和 GM 前端。隔离实例指定独立 `Database__Path`、GM HTTP、频道及 Game 端口，使用 dev PVF。GM 活动管理中确认「领主之塔」`2329` 位于开放期。配置并启用「每日首领塔」`20533`，保持测试时段覆盖一次游戏日切。
2. 使用当日尚未参加活动、能进入亡者峡谷和推荐普通地下城的角色。可用 68 级角色打普通夺回西部线（DGN87）。查看常规活动日历显示，再打 4 次并完成结果结算，邮箱没有本活动的票。第 5 次结算后在邮箱领取一张邀请函。同日第 10 次得到第二张。练习、放弃和重开结果页均不增加次数。
3. 从亡者峡谷选原有领主之塔，记录入场前后邀请函差值为一张。清空每层再走门，打完第八层。回城后在邮箱查看「每日首领塔」的首次通关邮件，并核对附件数量。同日再打完整塔或重登，首次通关邮件仍只有一封。中途失败也不追加该奖。
4. 日切后用同一角色重新通过第 5 次结算获得第一张票，并重新完整通关一次核对碎片邮件。关闭 `20533` 后复测日常领主塔和正常奖励。若日历或入口异常，记录活动时间、角色等级和客户端表现，并用 trace 测试端核对现有 `EVENT_INFO`、`0x033F` 和 `0x0010`。若客户端能唤起历史专窗，则另采两个按钮的 CMD `0x04AE` 及回执。

## 自动验证

- `dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --filter 'FullyQualifiedName~Daily_event_runs'` 通过。测试使用独立 SQLite，走普通通关结果 CMD `0x002E`、邮件附件领取 CMD `0x005F` 和实际八层塔运行时，并覆盖无效通关、重复请求、末层回滚和日切。设置 dev PVF 后，加跑 `BossTowerFoundationTests` 共 3 项通过。
- 服务端 `Category=Unit` 共 3003 项通过，GM Web 202 项通过并完成生产构建。托管活动基线和领主塔 TCP 帧级回归通过。扩展回归的 `Task44_ordinary_ready_is_direct_and_move_uses_real_sqlite_atomic_boundary` 两个普通准备分支在本分支和独立导出的 `6352d39b2` 均失败，分别涉及既有写事务和出错后异常包装的断言。
