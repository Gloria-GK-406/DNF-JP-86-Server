# TASK-05 盘点剩余扫描

## 工作契约

- 修订：1
- 结果：完成 T-003、RQ-005 的 6.3 盘点。只有幽灵帧能等价替代的纯运行态扫描可移除。
- 范围：交易、街决斗、光环、守护祭坛、两塔、摆摊和决斗补结算的触发与职责。
- 依赖：TASK-04。
- 验证：逐条核对扫描入口、届时状态和有无角色帧，核对实现差异没有删除仍被需要的触发点。
- 结果复审：not-required。结果由可复核的现有调用路径支持，一并进入完整独立评审。

## 实施细节

从任务登记与领域扫描回溯其定时、移动、状态快照及持久职责。比对幽灵发现触发必须具备可进入出站收口的角色定向条目。保留缺等价触发的分支。

## 结果

- 状态：done
- 没有确认可由幽灵发现取代的扫描或分支。逐项核对如下。

| 扫描 | 保留理由 | 实现入口 |
|---|---|---|
| 交易 | 未接受邀请有独立时限，跨区和离城会终止可用性。旧会话无人再投递时仍须关闭交易。 | `TradeExpiryTask`、`PlayerTradeDomainService.InvalidTrades` |
| 街决斗邀请 | 除邀请到期外，跨区及队伍、房间、交易变化均可令邀请失效。 | `StreetAssaultInvitationExpiryTask`、`StreetAssaultInvitationDomainService.RemoveInvalid` |
| 街决斗对局 | 加载及对局有时限，回城尚未完成时须继续尝试原运行态结束。没有可交接帧也能到达。 | `StreetAssaultBattleExpiryTask`、`StreetAssaultBattleDomainService.Due` |
| 光环组队传送 | 邀请到期、队伍和城镇访问变化、冷却回收都独立于发件箱。访问已失效时离开参与者不会采样原邀请。 | `AuraPartyTeleportDomainService` 和 `aura-party-teleport.expiry` |
| 守护祭坛 | 只进入选图、尚无 run 的会话没有可发现帧。活动推进和运行结束也由真实期限触发。 | `GuardianAltarDeadlineSource`、`GuardianAltarDomainService.PruneStaleSessions` |
| 领主之塔和幻影塔 | 已完成结算的运行持有返回期限，期限到达本身要驱动回城。 | `BossTowerReturnSweepService`、`IllusionTowerReturnSweepService` |
| 摆摊托管 | 查询 SQLite 托管并经现有邮件归还持久资产，服务重启后也要能处理。 | `PrivateStoreReturnTask`、`ReturnAbandonedAsync` |
| 决斗补结算 | 到期命令按唯一对局 ID 完成持久结算，结果不明后仍沿此独立入口保护资产。 | `PvpBattleDeadlineSource`、`SqlitePvpRecordDomainStore.SettleAsync` |

核对各扫描和生产者注册仍在。只有决斗离开即时结算依据结果不明标记停止重跑，原到期补结算在 TASK-02 的对局测试中仍可用。最终全量对照集中在完成验证。
