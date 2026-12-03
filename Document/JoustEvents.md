# 骑士马战大竞猜

`JoustEvent` 在比武领域登记活动 2365，声明可用性检查和 EVENT_INFO 入口
`joust event/0/0`（LinkKey 必须带两段斜杠，只写 `joust event` 时客户端无法打开详情）。名称、说明、有效期、启停和新建期次使用 [托管活动管理](ManagedEvents.md)。
玩法参数、只读每日赛程和当前场次管理见 [马战活动设置](JoustSettings.md)。
赔率根据状态和攻击克制概率、历史基准与投注计算，封盘后冻结，见 [马战赔率](JoustOdds.md)。

## 轮次与结算

启动同步恢复轮次与未完成结算，失败会阻止服务就绪。后台生命周期按赛程原定开始时间推进，
启用后可加入有效期内已经开始的轮次。已有骑士、赛果及赛程快照继续使用，停机期间从未生成的历史轮次不补造。
活动关闭时不再生成新轮次，已有未结算投注仍结算。已结算轮次不能因时钟回拨重新接受投注。

PVF 来源为 `event/chn_event/chn_joust.evt`。有效内容决定最低等级、每轮投注限额、骑士及奖励。
当前归档为最低 17 级，单人每轮最多投注 1000。每场七名普通骑士与一名特殊骑士参赛，赛果持久化后不重抽。
代币 490002916 与 490700609 可任选一种，优先扣除指定物理槽，同一笔投注只用一种币。
参与奖 490002925 按个人下注总量发放，中奖奖 490002916 按胜者下注乘冻结赔率向下取整。
结算标志和邮件在同一事务提交，已删除角色跳过派奖。邮件提醒遵循 [资产赋予](AssetGrantServices.md#行为) 的提交边界。

活动币测试应使用有效实例。选角过期物品清理仍按角色物品规则执行，可能清除归档有效期已过的活动币。

## 入场、查询与通知

`JoustClientParticipant` 为入场和托管活动刷新提供比武帧。入场按原生状态发送初始化，可触发一次对应公告。
通用活动刷新与下注资料刷新只发送 04BA → 04B9。04B8 会触发公告及自动查询，04BB 会切换比赛场景，
两者由生命周期变化触发。成功 04E6 查询返回 ACK → 04BA → 04B9，关闭时只回 ACK6。04E8 只返回历史 ACK。

`GetStateAsync`、`GetHistoryAsync` 和 GM 查询只读。生成、推进及结算由生命周期命令负责。
`JoustMaintenanceDomainService` 在提交后直接发布 `JoustLifecycleChanged`，由
`JoustLifecycleNotificationSubscriber` 向精确在线会话投影通知。启动恢复静默，
跨轮按旧轮结束、新轮开场顺序发送，结束帧使用已结算的结果快照，同轮不重复公告或补发。
具体帧布局和原生消费见 [04B8](../protocol/game/server-to-client/NOTI-0x04B8.md)、
[04B9](../protocol/game/server-to-client/NOTI-0x04B9.md)、[04BA](../protocol/game/server-to-client/NOTI-0x04BA.md)
和 [04BB](../protocol/game/server-to-client/NOTI-0x04BB.md)。

下注去重由物理连接的有界帧账本处理，业务键包含会话代次和帧序号对应的入站顺序。对同一已提交请求的重放只刷新当前快照。
正常序号回绕或新连接同内容请求仍可能是新下注。结果不确定时走 [会话安全处置](GameplayExecution.md#会话生命周期)，
发送失败不得据此判断扣款回滚。

## 验证边界

原生窗口使用固定赛程素材，服务端时间决定阶段。原生客户端的阶段、投注、决赛动画及场景切换按
[人工验收清单](tasks/event-joust/Human-Test-List.md) 确认。协议布局和自动验收另见
[协议证据](tasks/event-joust/protocol-result.md)。
