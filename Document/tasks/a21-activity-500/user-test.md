# #500 抓住安图妮候选及实机步骤

[GitHub Issue #500](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/500) 是 #547 第 49 项。候选基于 `origin/main@6352d39b2`，待 A21 实机。

## 候选玩法

活动默认关闭。开启后，队内每位角色均须达到 Lv20 且满足本服推荐等级规则。玩家从常规选图进入消耗疲劳的普通地下城，每局默认有 35% 的概率接到抓捕卡。练习、任务迷宫、地狱、团队攻坚等路径没有抓捕。开局房须有通往普通房的门。

命中后，全队共用一张颜色卡。服务端从开局房可直接到达的普通房中选一间，加放同色安图妮。绿色 `120121` 和红色 `120120` 各占 40%，蓝色 `120122` 和金色 `120123` 各占 10%。活动目标死亡记录提交后更新卡片。服务端允许跳过目标继续刷图，此时通关只显示抓捕失败。通关时仍在队内的角色各自完成普通结算，成功后各收一封保留三天的邮件。绿、红发一枚 `10004568`，蓝、金发两枚。弃图无奖。默认只要求同局完成。若设定秒数上限，以服务端放行通关的时间为准，超时只影响抓捕结果。

| 配置键 | 默认值与验收设定 |
| --- | --- |
| `CaptureAntonie:Enabled` | 默认 `false`，验收设为 `true` |
| `CaptureAntonie:ChancePercent` | 默认 `35`，验收设为 `100` |
| `CaptureAntonie:DungeonIds:0` | 默认无名单限制，验收填 `17` |
| `CaptureAntonie:LimitSeconds` | 默认 `0`，超时复测可设 `10` |
| `CaptureAntonie:RewardItemId` | 默认 `10004568`，可配置为档案中可入包的堆叠物 |

dev 和上游 A21 的 `event/missioncaptureobject/missioncaptureobject.evt` 均声明单卡、四色权重和奖品。HUD 正文来自 A21 静态证据。ServerS4A21 `5ea893b` 的 `PacketTypesA21.cs` 只有两条通知的枚举。用旧档案探针检查台服 70 `Script.20130620.pvf` 文件表，未找到对应 EVT、怪物目录或蛋。 [开始通知](../../../protocol/game/server-to-client/NOTI-0x0266.md) · [结果通知](../../../protocol/game/server-to-client/NOTI-0x0267.md)

2014 年末国服同期资料记载了推荐图、击杀指定颜色与发蛋。玩家实录提到首图和首领房不会遇到目标，以及击杀后可退出。另一份同期说明把通关列为领蛋条件。候选采用普通房抓捕、通关结算及统一邮件。原生刷怪位置、发奖时机和 HUD 进入条件仍待样本。 [2015 年玩家实录](https://dnf.17173.com/content/2015-01-06/20150106102202069.shtml?_platform=PC) · [2014 年同期玩法说明](https://www.962.net/wz/114071.html)

现行 dev PVF 的黄金蛋罐子是 NPC `3018`、商店 `104`，商品表为空。首版验收到领蛋入包。兑换商品、彩色怪物的其他掉落和增益待后续确认。

目标房、颜色、奖品和截止时间随入场布局冻结。副本运行状态保存活动目标的普通击杀记录。发奖使用各角色的既有通关事务和结算领取保护，并以本局和角色作为邮件投递键。无需新增数据库表或改动 PVF。

## 隔离服实机

1. 从本工作树构建 Host，使用独立测试 SQLite 库与 Gate、Channel、Game 端口。按[隔离服启动与就绪检查](../a21-issue-102/manual-verification.md#启动与就绪检查)配置，使用与客户端相同的 dev PVF。Host 参数追加 `--CaptureAntonie:Enabled=true --CaptureAntonie:ChancePercent=100 --CaptureAntonie:DungeonIds:0=17`。用 ClientStore 新建 trace 客户端并指向本次 Gate。
2. 用有疲劳、已开图且装备可用的 55 级角色，从普通频道进入天空之城「悬空城」`17`，选冒险档。首房加载后预期出现一张颜色卡。进入相邻普通房，确认同色目标可见、可受击、可击杀。击杀后检查卡片，然后打 Boss 并完成通关结算。回城开邮件，核对附件数量，领取后确认背包增量。
3. 重进，击杀目标后立即回城，邮箱不应增加本局奖励。另开一局，尝试只清普通怪后走门，检查客户端是否允许留下目标继续通关。用 `--CaptureAntonie:LimitSeconds=10` 启动新一轮隔离验收，等十秒后再通关，确认普通结算正常、抓捕失败且无活动邮件。关闭活动后再进一局，检查没有新卡、目标或活动邮件。
4. 两个符合推荐等级的不同账号组队，检查两端同一颜色、同一目标及击杀进度。两端各自完成通关结算，应各收一封邮件。另开一局，确认结算前退出的一方没有奖励。
5. 保存 `0x0266 → 目标房 0x001D → 0x0267`、普通结算和邮件领取回执。若显示卡片却看不到怪物，保留目标房的 `0x001D`，检查 A21 是否把追加的怪物放在可到达的位置。离场后检查卡片是否消失，并观察下一局能否显示新卡。

## 自动演练

以下用例使用真实 dev PVF、每例独立临时 SQLite 和公开协议编解码路径，覆盖成功领蛋、捕获后弃图、跳过目标、超时及重复请求。另以全新临时 SQLite 和四个回环 TCP 端口验证 Host 启动。

Host 的内容边界检查通过。`ContentWarmupTests.W2_every_lazy_or_first_use_index_holder_is_warmed_or_exempt_with_a_reason` 在候选与基线 `6352d39b2` 都报告同一组 15 个预热登记缺项。抓捕活动没有新增预热登记缺项。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/tests/Dfo.Server.Application.Tests/Dfo.Server.Application.Tests.csproj --filter FullyQualifiedName~CaptureAntonieProtocolFlowTests
```
