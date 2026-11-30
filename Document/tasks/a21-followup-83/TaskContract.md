# #83 决斗赛季奖励与定级面板

## 范围与验收

基线为 `main@d51f0f5b367f137ff3db275be73098bd74918fa8`。沿 Issue 更新核对真实切季、上季奖励档位及唯一领取、重登同步、拒绝路径和定级窗口。实现以 A21 原生入口、线序和业务规则可复核为前提。若缺失，交付协议证据、明确阻塞和下一轮最小取样步骤。测试仅使用独立工作树与临时数据库。实机由用户另行安排。 [Issue #83 更新](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/83#issuecomment-7240509933)

## 已证行为

| 来源 | 结论 |
|---|---|
| CurrentImplementation | `Pvp:RatingSeasonId` 是启动配置。普通 RP 按角色和赛季读写，总力 GP 按账号和赛季读写，查不到对应赛季时从初始定级开始。基础经验、段位、胜负来自独立的角色战绩记录。已有对局防重和评级事务，当前没有关季操作、上一季奖励快照、正式资格投放或领取事务。 [赛季配置](../../../Server/src/Dfo.Server.Application/Pvp/PvpRegistration.cs#L33) · [评级及战绩存储](../../../Server/src/Dfo.Server.Persistence/Pvp/SqlitePvpRecordDomainStore.cs#L22) |
| ClientVerified | 主线合入点 `1b0c55c9396e566c435e26d1468ce257618ba772`（PR #387）。CH60 以 19/20 开始，第 20 场双方正式 RP 为 1020 / 980，第 21 场为 1029 / 971，场次保持 20。该轮验收覆盖基础转正。 [实机记录](../pvp-duel/verification/acceptance-review-20261126.md) |
| ClientStatic | 上季资格和档位预览、NPC 领取按钮、同号应答、普通 RP 与总力 GP 的定级窗口均有原生消费路径。`0x041D` 的固定提示与已领取奖励有关。 [CMD 0x02A4](../../../protocol/game/client-to-server/0x02A4.md#a21-上赛季奖励按钮与应答) · [NOTI 0x0260](../../../protocol/game/server-to-client/NOTI-0x0260.md#a21-静态复核s2c-noti-0x0260) · [NOTI 0x0261](../../../protocol/game/server-to-client/NOTI-0x0261.md#a21-静态复核s2c-noti-0x0261) · [NOTI 0x041D](../../../protocol/game/server-to-client/NOTI-0x041D.md#a21-静态复核) |
| ContentStatic | `PvfProbe dump etc/pvp_ref.etc 12000` 的 dev、release、upstream 输出一致。归档分别为 dev `a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`、release `e1f3a25c93502708d499283cf7a6b8840edb39c354ceb09ccb9e1133f3c123f2`、upstream-ref `8fa275a3fc91b482d66a2dcd744acf3d309ba95eadc23bbbb0c209e9c2defdf7`。季末 NPC 和奖励罐指向旧第二赛季资源。定级次数与道具声明见对应协议页。 |
| WireCaptured | 检查 `ClientEvidence/traces/20261123-20261123-pvp-ch50-skills` 和既有 PvP 工作树 `artifacts/pvp-skill-capture-20261123` 的决斗 JSONL。去除重复文件后，10 份包含方向、族和类型的文件共 2798 帧，包含 CH60、CH68、CH81 的 `0x0030` 与 `0x002F`。该批没有本任务的 `0x02A4` CMD、`0x0260/0261/041D` NOTI。覆盖范围限这些抓包。 |
| 70Reference / 参照 | 70 官方 `df_game_r` 的 `PvP_Room::pvp_reward`、`DisPatcher_ResPvpRank` 对应单场和排名统计上报，现有资料中的 70 段位刻度也与 A21 不同。ServerS4A21 `5ea893b` 只为上述四号列出了枚举，另有 RP/GP 战绩读取。第三方 S4A21 v3.3 有 `pvp_matches.season` 和按赛季的管理基线。上述对照均未给出现行日服季末资格和定级奖励线序。 [70 对照](../pvp-duel/research.md#11-70-官方服务端research1995chen-dnfother等级补丁70df_game_r按函数分块反汇编) |

## 实现阻塞

| 项目 | 缺失证据 |
|---|---|
| 换季 | 目标日服的结束触发、旧战绩快照源、新季重置或继承项目，以及切季时在途对局归属。调整现有启动配置只会切换 RP/GP 的读取范围。 |
| 资格与领取 | 当前日服 NPC 的正常位置或投放条件，`0x0260` 推送时点和资格粒度，档位快照取自哪个段位，领奖响应与资产更新或邮件的顺序，以及无资格、重复、背包满和错主体的实际结果。`0x041D` 目前只能作为提示候选。 |
| 定级面板与奖励 | `0x0261` 两种展示各自的触发和先后顺序，普通与总力差异，逐场与最终奖励的领取主体和交付时点。 |

本轮提交静态及内容证据。以上缺口仍影响生产规则，因此本轮无运行时代码变更。战绩、段位、排名、每日任务和惩罚仍按 #83 各自的验收证据判定。

## 本地验证

- 使用 dev PVF 运行 `dotnet test Server/86JP.Server.slnx -c Release --filter 'FullyQualifiedName~Pvp|FullyQualifiedName~SchemaVersion'`。405 项通过，0 失败、0 跳过，其中 25 项为 Networking 真实 TCP 用例。测试数据库和临时文件位于当前工作树 `artifacts/a21-followup-83/tmp`，监听端口由测试宿主从可用端口中择取。
- 四组 A21 指令断言、三份 PVF 档位对照、抓包去重计数、相对文件链接和生成区一致性检查通过。
- 协议对账脚本在基线与本轮输出完全相同，均有 786 条报项。现有解析器未识别 `ClientMessageType` 中的枚举值，导致大量注册无法解析。该对账未通过，本轮无新差异。

## 待安排的 A21 取样

1. 使用有正常赛季活动入口的 A21 参照或已经留存的正式线证。记录赛季结束前后的角色段位、RP/GP、定级进度，比较仍在线的角色和跨季才重登的角色，并标记一场横跨切换点的对局和归属。记录是否出现 `0x041D`，同时保留正文及实际提示。
2. 在正常场景找到 NPC 325。选取两个旧季奖励档、一个无资格角色及同账号另一角色，对照选角、进图、接近 NPC 和打开窗口时的 `0x0260`。对齐登录所分配的 UID 和 `0x02A4` 正文。首次点击同时记录应答、奖励实际入账渠道和数量。重开窗口、重登、换角及正常可达的重复操作后检查资产变化与提示。若入口无法再次发请求，记下客户端按钮行为，服务端的重放、错误 UID 和并发领取边界留给实现后的协议测试。
3. 普通和总力各取一组处于第 19 场的账号或角色，连续取得第 19、20、21 场对应的结果帧、`0x0030`、`0x0261`、画面打开时点及资产变化。记录两种展示是否都出现，在退出结果页、重新进入大厅和重登后检查窗口、评级与奖项。
4. 取证后按实际资格粒度设计赛季权益和领取事务。自动验证需覆盖同一权益并发或重放、事务回滚后重试、重登、跨角色会话和无资格路径。再安排对应 A21 实机验收。
