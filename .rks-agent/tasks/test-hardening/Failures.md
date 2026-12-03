# 全量失败归因

同档基线和变更后均使用 `DF748896`。基线在 `41c853cbb` 上执行整套解决方案。变更后按九个项目汇总，无项目过滤。Host 的并行测试主机中止，采用后续完整项目结果。Application 在最后补齐定时源清单后独立执行整个项目。其余项目采用解决方案的完整项目结果。定向复跑保留在下文，原全量中的失败计数仍按实际观察记录。

## 已知守护缺口

写入口守护补齐八个成员，分别为读取巨龙入场卡、登记卡失效和两种组队兴致的六个显式接口。四个写断言别名具有各自的期望值，守护继续核对实际 IL 调用。

状态普查已登记四个静态常量表与两个定时来源。余下八个持有者含实际可变状态，其中若干写入沿调用者或私有方法进入，超出给守护补录过时条目的范围。测试继续报错，留给相关领域对齐写入口约束后处理。

| 持有者 | 需复核的写入或边界 |
| --- | --- |
| `AuraPartyTeleportDomainService` | `OpenAsync`、`StartCooldown` 写邀请和冷却字典，未见入口写断言。 |
| `StreetAssaultBattleDomainService` | 战斗状态与编号写入汇入共同私有断言，需核对各入口及事务登记。 |
| `StreetAssaultInvitationDomainService` | `InviteAsync`、`Close`、`RemoveInvalid` 已有断言，需完整登记各读写及参与者提交边界。 |
| `StoryBookDomainService` | `Arm`、`Disarm` 修改待用书籍表，未见入口写断言。 |
| `PlayerTradeDomainService` | 交易状态有入口断言与可变会话句柄，需一并检视持有者和句柄的归属。 |
| `EpicLootDomainService` | `TryOpen`、`Choose`、`Advance` 写待分配战利品及投票，未见入口写断言。 |
| `StreetAssaultResultNotices` | `Put`、`Take` 修改结果投影待发字典，需裁定出站状态的守护归属。 |
| `StreetAssaultTownFlags` | `ShowAsync` 和后续更新维护旗标、观察者及血量，需核对跨场景更新的写入口。 |

商城期限守护已恢复。负期限时装曾通过 `ExpireDate > 0` 的判断并获得赠礼报价，现由 `ItemLifetime` 的永久判定拒绝。定时来源清单另补三种真实 CMD 并验证出错后仍能继续下一轮。

## TCP 录制对照清单

沿用旧审计六类共 16 个用例的口径，旧档 2 通过，新档 1 通过。新档唯一通过的是同类中的每日挑战存储场景。15 项待验收中，两项在普通副本 144 准备阶段拒绝。临时诊断构建将原有域日志打开，三项原失败均确认 `MissingOrdinaryMapOpening`，成员槽 0，返回 `0x13`。独立的提交后故障测试已在真实准入前补任务并通过，两个录制用例留待上下游一起确认准备条件及录制。

其余 13 项到达帧序或字节断言。旧档也重现其中 12 项，新档特有的一项为 `j-session-entry.player` 在第 100 个有效行的物品更新长度和物品数变化。需用当前 A21 协议事实复核以下录制，再更新相应的基准。某些场景的第二路连接帧还未到达对比。

- `a-select-character.player`、`j-session-entry.player`
- `b-select-cleanup-failure`、`b-select-quest-failure` 的请求方与同场角色
- `c-party-dungeon-entry`、`d-leave-dungeon` 的队长与成员
- `e-party-tower-entry`、`f-leave-party`、`g-disconnect-cleanup` 的队长与成员
- `h-party-boss-tower-defeat`、`h-party-boss-tower-host`、`i-party-death-tower-defeat`、`i-party-death-tower-host` 的队长与成员

## 逐项结果

### DbMigrate.Tests

0 项失败。

### Dfo.Pvf.Tests

0 项失败。

### Dfo.Server.Application.Tests

| 用例 | 归因 | 决定性证据 | 旧档审计 | 同档基线 |
| --- | --- | --- | --- | --- |
| `Execution.GameplayStateCensusTests.Every_singleton_holding_mutable_state_is_a_write_entry_or_a_listed_exemption` | 架构缺口 | 六项常量或生产者豁免登记后，仍有八个真实可变状态持有者缺少完整写入口守护，详见下节。 `Dfo.Server.Application.Parties.AuraPartyTeleportDomainService: holds mutable state (pending (Dictionary<PartyKey, AuraPartyTeleportInvitation>), cooldowns (Dictionary<CharacterId, ` | 失败 | 失败 |
| `Execution.GameplayWriteAssertionTests.OnlineCharacterLocationDomainService_refuses_a_write_off_the_executor_and_reads_anywhere` | 夹具 | 执行器外写入已按预期被拒，执行器内结果只有 VisitId 与旧期望不同（0→1）。 `Assert.Equal() Failure: Values differ` | 失败 | 失败 |
| `Inventory.DungeonSecretShopTests.Group_size_controls_level_weights_and_duplicate_candidates_do_not_duplicate_products` | 夹具 | 旧用例直接构造 Dimension 种类，缺少现在必需的融合异界入场计划，准备阶段抛 ArgumentException。 `System.ArgumentException : Dimension runs carry an entry plan. (Parameter 'kind')` | 失败 | 失败 |
| `Inventory.EquipmentOptionProtocolCommandFlowTests.Early_rejection_keeps_the_original_silence_or_ack_without_main(protocol: 2)` | 行为合同差异 | 参数 2 的锻造请求进入 Main 并以业务拒绝结算，操作账本为 Committed。旧夹具期待在 Main 前拒绝为 Rejected；资产变动未由该差异证实。 `Assert.Equal() Failure: Values differ` （Rejected → Committed） | 失败 | 失败 |
| `Quests.QuestMapClearTests.Actual_awakening_quest_975_targets_the_map_of_death_tower_floor_30` | 档案 | 任务 975 的目标地图解析为 null，固定预期是 30030。 `Assert.Equal() Failure: Values differ` （30030 → null） | 无此失败 | 失败 |
| `World.BossTowerDomainServiceTests.Task44_ordinary_ready_is_direct_and_move_uses_real_sqlite_atomic_boundary(move: False, fault: 0)` | 行为合同差异 | 旧用例要求普通加载确认零事务，实际开启一笔写单元。清理故障因此按提交后的 TransactionOutcomeUncertainException 交付，原始 IOException 作为 InnerException。 `Assert.Empty() Failure: Collection was not empty` | 失败 | 失败 |
| `World.BossTowerDomainServiceTests.Task44_ordinary_ready_is_direct_and_move_uses_real_sqlite_atomic_boundary(move: False, fault: 1)` | 行为合同差异 | 旧用例要求普通加载确认零事务，实际开启一笔写单元。清理故障因此按提交后的 TransactionOutcomeUncertainException 交付，原始 IOException 作为 InnerException。 `Assert.Same() Failure: Values are not the same instance` | 失败 | 失败 |
| `World.DarkElfRuinsTests.Entry_cost_and_daily_limit_are_atomic_persistent_and_reset_at_six` | 档案＋夹具 | PVF 入场材料由 3033×10 变为 490002384×1。旧材料的预置无法通过真实准入，后续配额断言到达不了。 `DungeonEntryAttempt { Entry = , Failure = MissingRequiredItem, BlockedSlot = 0, Detail =  }` | 无此失败 | 失败 |
| `World.DarkElfRuinsTests.Licensed_star_selects_effective_difficulty_even_when_client_keeps_another_ordinary_tier(license: 2, requested: 0, cost: 20)` | 档案＋夹具 | PVF 入场材料由 3033×10 变为 490002384×1。旧材料的预置无法通过真实准入，后续配额断言到达不了。 `DungeonEntryAttempt { Entry = , Failure = MissingRequiredItem, BlockedSlot = 0, Detail =  }` | 无此失败 | 失败 |
| `World.DarkElfRuinsTests.Licensed_star_selects_effective_difficulty_even_when_client_keeps_another_ordinary_tier(license: 2, requested: 4, cost: 20)` | 档案＋夹具 | PVF 入场材料由 3033×10 变为 490002384×1。旧材料的预置无法通过真实准入，后续配额断言到达不了。 `DungeonEntryAttempt { Entry = , Failure = MissingRequiredItem, BlockedSlot = 0, Detail =  }` | 无此失败 | 失败 |
| `World.DarkElfRuinsTests.Licensed_star_selects_effective_difficulty_even_when_client_keeps_another_ordinary_tier(license: 3, requested: 0, cost: 40)` | 档案＋夹具 | PVF 入场材料由 3033×10 变为 490002384×1。旧材料的预置无法通过真实准入，后续配额断言到达不了。 `DungeonEntryAttempt { Entry = , Failure = MissingRequiredItem, BlockedSlot = 0, Detail =  }` | 无此失败 | 失败 |
| `World.DarkElfRuinsTests.Licensed_star_selects_effective_difficulty_even_when_client_keeps_another_ordinary_tier(license: 4, requested: 0, cost: 80)` | 档案＋夹具 | PVF 入场材料由 3033×10 变为 490002384×1。旧材料的预置无法通过真实准入，后续配额断言到达不了。 `DungeonEntryAttempt { Entry = , Failure = MissingRequiredItem, BlockedSlot = 0, Detail =  }` | 无此失败 | 失败 |
| `World.DarkElfRuinsTests.Monthly_quota_resets_at_the_first_daily_boundary_without_resetting_license` | 档案＋夹具 | PVF 入场材料由 3033×10 变为 490002384×1。旧材料的预置无法通过真实准入，后续配额断言到达不了。 `Assert.NotNull() Failure: Value is null` | 无此失败 | 失败 |
| `World.DarkElfRuinsTests.Party_admission_refusal_does_not_charge_any_member_and_success_commits_both` | 档案＋夹具 | PVF 入场材料由 3033×10 变为 490002384×1。旧材料的预置无法通过真实准入，后续配额断言到达不了。 `Assert.NotNull() Failure: Value is null` | 无此失败 | 失败 |
| `World.GiantDragonDungeonTests.Entry_plan_owns_each_quest_mode_and_directed_maze_policy(dungeon: 3536, quest: 20720, requirement: Cleared, directed: False)` | 档案 | 副本 3536–3540 在列表中，城镇 100 与恢复任务缺失，原生入口校验失败。 `System.IO.InvalidDataException : Giant dragon dungeon or native entrance is missing/incompatible.` | 失败 | 失败 |
| `World.GiantDragonDungeonTests.Entry_plan_owns_each_quest_mode_and_directed_maze_policy(dungeon: 3537, quest: 20722, requirement: Cleared, directed: False)` | 档案 | 副本 3536–3540 在列表中，城镇 100 与恢复任务缺失，原生入口校验失败。 `System.IO.InvalidDataException : Giant dragon dungeon or native entrance is missing/incompatible.` | 失败 | 失败 |
| `World.GiantDragonDungeonTests.Entry_plan_owns_each_quest_mode_and_directed_maze_policy(dungeon: 3538, quest: 20728, requirement: ActiveOrCleared, directed: False)` | 档案 | 副本 3536–3540 在列表中，城镇 100 与恢复任务缺失，原生入口校验失败。 `System.IO.InvalidDataException : Giant dragon dungeon or native entrance is missing/incompatible.` | 失败 | 失败 |
| `World.GiantDragonDungeonTests.Entry_plan_owns_each_quest_mode_and_directed_maze_policy(dungeon: 3539, quest: 20728, requirement: Cleared, directed: False)` | 档案 | 副本 3536–3540 在列表中，城镇 100 与恢复任务缺失，原生入口校验失败。 `System.IO.InvalidDataException : Giant dragon dungeon or native entrance is missing/incompatible.` | 失败 | 失败 |
| `World.GiantDragonDungeonTests.Entry_plan_owns_each_quest_mode_and_directed_maze_policy(dungeon: 3540, quest: 20727, requirement: Active, directed: True)` | 档案 | 副本 3536–3540 在列表中，城镇 100 与恢复任务缺失，原生入口校验失败。 `System.IO.InvalidDataException : Giant dragon dungeon or native entrance is missing/incompatible.` | 失败 | 失败 |
| `World.GuardianAltarLifecycleTests.All_36_ordinary_stage_difficulties_finish_with_independent_unlocks_and_72_stars` | 档案 | 准备态从 PVF 读取的单位、票或阶段字段与固定预期发生变化。对应 Infrastructure 的守护祭坛内容探针也失败。 `Assert.Equal() Failure: Values differ` （67 → 73） | 无此失败 | 失败 |
| `World.GuardianAltarLifecycleTests.Center_death_is_failure_and_death_rollback_does_not_kill_or_reward` | 档案 | 准备态从 PVF 读取的单位、票或阶段字段与固定预期发生变化。对应 Infrastructure 的守护祭坛内容探针也失败。 `Assert.Equal() Failure: Values differ` （3 → 9） | 无此失败 | 失败 |
| `World.GuardianAltarLifecycleTests.Energy_upgrades_summon_cost_cooldown_and_abandon_obey_the_run_transaction` | 档案 | 准备态从 PVF 读取的单位、票或阶段字段与固定预期发生变化。对应 Infrastructure 的守护祭坛内容探针也失败。 `Assert.Equal() Failure: Values differ` （3 → 9） | 无此失败 | 失败 |
| `World.GuardianAltarLifecycleTests.Entry_and_progress_rollback_together_and_daily_refill_preserves_extra_tickets` | 档案 | 准备态从 PVF 读取的单位、票或阶段字段与固定预期发生变化。对应 Infrastructure 的守护祭坛内容探针也失败。 `Assert.Equal() Failure: Values differ` （3 → 9） | 无此失败 | 失败 |
| `World.GuardianAltarLifecycleTests.Loading_timeout_fails_without_reward_and_departure_cleans_pending_callbacks` | 档案 | 准备态从 PVF 读取的单位、票或阶段字段与固定预期发生变化。对应 Infrastructure 的守护祭坛内容探针也失败。 `Assert.Equal() Failure: Values differ` （3 → 9） | 无此失败 | 失败 |
| `World.GuardianAltarLifecycleTests.Managed_disable_blocks_admission_and_old_selected_session_cannot_continue_or_mutate_progress` | 档案 | 准备态从 PVF 读取的单位、票或阶段字段与固定预期发生变化。对应 Infrastructure 的守护祭坛内容探针也失败。 `Assert.Equal() Failure: Values differ` （3 → 9） | 无此失败 | 失败 |
| `World.GuardianAltarLifecycleTests.Real_stage_runs_all_phases_pause_fences_old_callbacks_and_clear_awards_once` | 档案 | 准备态从 PVF 读取的单位、票或阶段字段与固定预期发生变化。对应 Infrastructure 的守护祭坛内容探针也失败。 `Assert.Equal() Failure: Values differ` （2 → 8） | 无此失败 | 失败 |
| `World.GuardianAltarLifecycleTests.Survival_retains_the_center_without_loading_again_and_consumes_one_reward_ticket_per_clear(extraTickets: 0, expectedRounds: 3)` | 档案 | 准备态从 PVF 读取的单位、票或阶段字段与固定预期发生变化。对应 Infrastructure 的守护祭坛内容探针也失败。 `Assert.Equal() Failure: Values differ` （3 → 9） | 无此失败 | 失败 |
| `World.GuardianAltarLifecycleTests.Survival_retains_the_center_without_loading_again_and_consumes_one_reward_ticket_per_clear(extraTickets: 100, expectedRounds: 99)` | 档案 | 准备态从 PVF 读取的单位、票或阶段字段与固定预期发生变化。对应 Infrastructure 的守护祭坛内容探针也失败。 `Assert.Equal() Failure: Values differ` （4 → 10） | 无此失败 | 失败 |
| `World.IllusionTowerDomainServiceTests.Apc_kill_grants_real_quest_950_material_once_inside_the_tower_transaction` | 档案＋夹具 | 任务 950 的 APC 掉落/任务物品数量和上限断言基于旧档案。掉落变为 0 或原先预期的最终数量少 1，涉及清单与 APC 内容的基线差异。 `Assert.InRange() Failure: Value not in range` （0） | 无此失败 | 失败 |
| `World.IllusionTowerDomainServiceTests.Quest_950_drop_respects_active_task_cap_and_a_full_quest_page` | 档案＋夹具 | 任务 950 的 APC 掉落/任务物品数量和上限断言基于旧档案。掉落变为 0 或原先预期的最终数量少 1，涉及清单与 APC 内容的基线差异。 `Assert.Equal() Failure: Values differ` （10 → 9） | 无此失败 | 失败 |
| `World.IllusionTowerDomainServiceTests.Quest_material_kill_sql_failure_rolls_back_actor_experience_material_and_progress_then_retries` | 档案＋夹具 | 任务 950 的 APC 掉落/任务物品数量和上限断言基于旧档案。掉落变为 0 或原先预期的最终数量少 1，涉及清单与 APC 内容的基线差异。 `Assert.InRange() Failure: Value not in range` （0） | 无此失败 | 失败 |
| `World.IndependentDropRuleServiceTests.A21_entire_cache_prewarms_with_one_warning_and_preserves_all_rows` | 档案 | 档案独立掉落规则从 3,046 条变为 3,179 条，Infrastructure 对同一张表给出一致结果。 `Assert.Equal() Failure: Values differ` （3046 → 3179） | 无此失败 | 失败 |
| `World.WorldContentArchiveTests.Clearing_a_quest_removes_it_from_the_offered_set` | 档案/断言口径 | 验证清除单个任务前先断言整个可接列表为 42，实际 30。两个档案均在此前置计数断言退出。 `Assert.Equal() Failure: Values differ` （42 → 30） | 失败 | 失败 |

### Dfo.Server.Host.Tests

| 用例 | 归因 | 决定性证据 | 旧档审计 | 同档基线 |
| --- | --- | --- | --- | --- |
| `ContentWarmupTests.W2_every_lazy_or_first_use_index_holder_is_warmed_or_exempt_with_a_reason` | 架构缺口 | 组合含多项首读索引，没有预热记录或具名豁免。需要核对各数据源的首次读取成本与可选内容规则。 `Dfo.Server.Infrastructure.Content.PvfAccountStrikerDefinitionSource (definition): neither warmed nor exempt` | 失败 | 失败 |
| `GmCeraHttpTests.RealShopPurchasesCompeteWithGrantsWithoutLostSpendingOrRoleMultiplication` | 会话夹具/时序 | 满载时三笔请求都在报价前返回 NoSession；同构建、同档案隔离复跑通过。 `Assert.All() Failure: 3 out of 3 items in the collection did not pass.` | 无此失败 | 无此失败 |
| `GmEventsHttpTests.Actual_A21_archive_uses_client_script_reward_order_and_delivers_declared_first_reward` | 档案 | 签到奖励的有序模板列表第一项与旧 PVF 固定预期不同，场景未到达领取。 `Assert.Equal() Failure: Collections differ` | 无此失败 | 失败 |
| `GmGameplayRouteTests.Startup_writes_and_the_gm_bootstrap_run_as_startup_jobs` | 夹具 | 启动作业列表新出现 dungeon-secret-shop 相关预热行，固定清单在第 26 项不同。 `Assert.Equal() Failure: Collections differ` | 失败 | 失败 |
| `GmPlayerSamplingHttpTests.SessionInvalidatedWhileReadingPositionIsExcludedBeforePagination` | 夹具 | 反射装饰器只读取 ImplementationType，当前 DI 注册为工厂，得到 null 后宿主还未启动即抛异常。 `System.NullReferenceException : Object reference not set to an instance of an object.` | 失败 | 失败 |

### Dfo.Server.HttpApi.Tests

0 项失败。

### Dfo.Server.Infrastructure.Tests

| 用例 | 归因 | 决定性证据 | 旧档审计 | 同档基线 |
| --- | --- | --- | --- | --- |
| `Content.PvfClearRewardRateSourceTests.The_closing_invariant_holds_here_and_in_the_monster_table_but_in_no_abyss_group` | 档案 | 翻牌率累计阈值由 993000/993000 变为 962000/975000。 `Assert.Equal() Failure: Collections differ` | 无此失败 | 失败 |
| `Content.PvfDarkElfRuinsContentSourceTests.Every_ruins_tier_has_enterable_ordinary_and_declared_guardian_topologies` | 档案 | 遗迹声明的准入材料由 3033×10 变为 490002384×1。 `Assert.Equal() Failure: Values differ` | 无此失败 | 失败 |
| `Content.PvfDropItemPoolSourceTests.A_dropped_piece_carries_the_durability_its_own_file_declares` | 档案 | 装备掉落池条数 6062→5266，耐久断言也被前置计数挡住。 `Assert.Equal() Failure: Values differ` （6062 → 5266） | 无此失败 | 失败 |
| `Content.PvfDropItemPoolSourceTests.The_equipment_pool_comes_from_the_equipment_files` | 档案 | 装备掉落池条数 6062→5266，耐久断言也被前置计数挡住。 `Assert.Equal() Failure: Values differ` （6062 → 5266） | 无此失败 | 失败 |
| `Content.PvfEntryLifecycleContentSourceTests.DailyRefill_RealArchiveProducesAuthoritativeRulesWithStackLimits` | 档案 | 新增补货规则 490002948 的期限及堆叠限制与统一断言不同。 `Assert.All() Failure: 1 out of 12 items in the collection did not pass.` | 无此失败 | 失败 |
| `Content.PvfExtraDropContentSourceTests.A21_extra_table_and_empty_tagged_pool_initialize_and_are_cached` | 档案 | 扩展掉落行数 1047→1051。 `Assert.Equal() Failure: Values differ` （1047 → 1051） | 无此失败 | 失败 |
| `Content.PvfGuardianAltarContentTests.Units_skills_towers_gage_and_achievements_come_from_their_own_tables` | 档案 | 守护祭坛数据项实际 9，固定预期 3。 `Assert.Equal() Failure: Values differ` （3 → 9） | 无此失败 | 失败 |
| `Content.PvfGuildEconomySourceTests.Reads_A21_guild_benefits_and_warehouse_expansions` | 档案 | 公会仓库扩容的固定购买限制与当前档案读取结果不同。 `Assert.False() Failure` （False → True） | 失败 | 失败 |
| `Content.PvfIndependentDropTableSourceTests.A21_complete_table_is_retained_including_unresolved_types` | 档案 | 独立掉落规则行数 3046→3179。 `Assert.Equal() Failure: Values differ` （3046 → 3179） | 无此失败 | 失败 |
| `Content.PvfItemLifetimeTests.Actual_item_placement_exposes_the_declared_lifetime(id: 490002925, days: 0, daily: False)` | 档案 | 物品 490002925 的原期限实际 0，固定预期 1479333600。 `Assert.Equal() Failure: Values differ` （1479333600 → 0） | 无此失败 | 失败 |
| `Content.PvfNpcShopDefinitionSourceTests.The_two_sampled_npcs_resolve_their_actual_shop_pages` | 档案 | 固定样本 NPC 商店页未匹配预期商品。 `Assert.Contains() Failure: Filter not matched in collection` | 无此失败 | 失败 |
| `Content.PvfPremiumDurationTests.A21_contract_levels_and_short_term_products_are_read_from_the_archive` | 档案 | 契约或短期商品字段 0.2→2。 `Assert.Equal() Failure: Values differ` （0.20000000000000001 → 2） | 无此失败 | 失败 |
| `Content.PvfQuestDefinitionSourceTests.Projects_every_neutral_eligibility_input_from_the_real_archive` | 档案 | 中立任务条件输入数 3295→3255。 `Assert.Equal() Failure: Values differ` （3295 → 3255） | 无此失败 | 失败 |
| `Content.PvfQuestEnemyRewardTests.A21_APC_object_and_repeated_candidate_declarations_are_preserved` | 档案 | 带 APC 任务掉落的内容清单计数与旧预期不同（3295→3255）。 `Assert.Equal() Failure: Values differ` （3295 → 3255） | 无此失败 | 失败 |
| `Content.PvfQuestHelperTests.A21_helper_values_and_mixed_quest_requirements_keep_materials_separate` | 档案 | 固定任务助手样本未从当前任务材料定义读到。 `Assert.NotNull() Failure: Value is null` | 无此失败 | 失败 |
| `Content.PvfStackableActionDefinitionSourceTests.Batch_coupon_has_action_and_level_ceiling_independent_of_item_id` | 档案 | 批量卷轴等级上限 84→86。 `Assert.Equal() Failure: Values differ` （84 → 86） | 无此失败 | 失败 |
| `Content.PvfTeleportConsumableDefinitionSourceTests.Real_potion_selection_destinations_and_Shonan_gate_are_typed` | 档案 | 瞬移药剂场景的固定门槛字段预期 60，实际 0。 `Assert.Equal() Failure: Values differ` （60 → 0） | 无此失败 | 失败 |
| `Content.PvfWorldDropTableSourceTests.A21_archive_resolves_all_active_references_and_preserves_level_values` | 档案 | 世界掉落表条数 8947→37447。 `Assert.Equal() Failure: Values differ` （8947 → 37447） | 无此失败 | 失败 |

### Dfo.Server.Networking.Tests

| 用例 | 归因 | 决定性证据 | 旧档审计 | 同档基线 |
| --- | --- | --- | --- | --- |
| `Characterization.PartyCharacterizationTests.A_disconnect_in_town_announces_the_departure_to_the_other_player` | 旧录制/字节 | 两份档案都在入场或后续线级录制的固定位置出现差异。首处及帧数见下列断言。 `g-disconnect-cleanup.member: transcript differs at significant line 17 (expected 231 lines, observed 237).` | 失败 | 失败 |
| `Characterization.PartyCharacterizationTests.A_party_entering_a_dungeon_produces_the_recorded_transcripts` | 夹具/录制准备 | 真实准入返回 MissingOrdinaryMapOpening，未到达待录制帧。 `SELECT_DUNGEON 144 was refused: 001300` | 失败 | 失败 |
| `Characterization.PartyCharacterizationTests.Leaving_a_dungeon_produces_the_recorded_transcripts` | 夹具/录制准备 | 真实准入返回 MissingOrdinaryMapOpening，未到达待录制帧。 `SELECT_DUNGEON 144 was refused: 001300` | 失败 | 失败 |
| `Characterization.PartyCharacterizationTests.Leaving_a_party_projects_to_both_players` | 旧录制/字节 | 两份档案都在入场或后续线级录制的固定位置出现差异。首处及帧数见下列断言。 `f-leave-party.leader: transcript differs at significant line 17 (expected 245 lines, observed 251).` | 失败 | 失败 |
| `Characterization.PartyTowerCharacterizationTests.A_party_entering_the_tower_of_death_receives_the_recorded_transcripts` | 旧录制/字节 | 两份档案都在入场或后续线级录制的固定位置出现差异。首处及帧数见下列断言。 `e-party-tower-entry.leader: transcript differs at significant line 17 (expected 366 lines, observed 373).` | 失败 | 失败 |
| `Characterization.PartyTowerRunCharacterizationTests.A_defeated_party_run_settles_and_departs_with_the_recorded_transcripts(name: "Boss")` | 旧录制/字节 | 两份档案都在入场或后续线级录制的固定位置出现差异。首处及帧数见下列断言。 `h-party-boss-tower-defeat.leader: transcript differs at significant line 17 (expected 391 lines, observed 398).` | 失败 | 失败 |
| `Characterization.PartyTowerRunCharacterizationTests.A_defeated_party_run_settles_and_departs_with_the_recorded_transcripts(name: "Death")` | 旧录制/字节 | 两份档案都在入场或后续线级录制的固定位置出现差异。首处及帧数见下列断言。 `i-party-death-tower-defeat.leader: transcript differs at significant line 17 (expected 384 lines, observed 391).` | 失败 | 失败 |
| `Characterization.PartyTowerRunCharacterizationTests.A_leader_leaving_mid_run_hands_the_host_over_with_the_recorded_transcripts(name: "Boss")` | 旧录制/字节 | 两份档案都在入场或后续线级录制的固定位置出现差异。首处及帧数见下列断言。 `h-party-boss-tower-host.leader: transcript differs at significant line 17 (expected 377 lines, observed 384).` | 失败 | 失败 |
| `Characterization.PartyTowerRunCharacterizationTests.A_leader_leaving_mid_run_hands_the_host_over_with_the_recorded_transcripts(name: "Death")` | 旧录制/字节 | 两份档案都在入场或后续线级录制的固定位置出现差异。首处及帧数见下列断言。 `i-party-death-tower-host.leader: transcript differs at significant line 17 (expected 379 lines, observed 386).` | 失败 | 失败 |
| `Characterization.SelectCharacterCompensationCharacterizationTests.A_failed_expired_item_cleanup_delivers_the_whole_refusal_pair_before_the_close` | 旧录制/字节 | 两份档案都在入场或后续线级录制的固定位置出现差异。首处及帧数见下列断言。 `b-select-cleanup-failure.peer: transcript differs at significant line 17 (expected 227 lines, observed 232).` | 失败 | 失败 |
| `Characterization.SelectCharacterCompensationCharacterizationTests.A_failed_expired_item_cleanup_refuses_the_entry_and_closes_the_connection` | 旧录制/字节 | 两份档案都在入场或后续线级录制的固定位置出现差异。首处及帧数见下列断言。 `b-select-cleanup-failure.peer: transcript differs at significant line 17 (expected 227 lines, observed 232).` | 失败 | 失败 |
| `Characterization.SelectCharacterCompensationCharacterizationTests.A_failed_quest_synchronization_after_publication_compensates_and_closes_the_connection` | 旧录制/字节 | 两份档案都在入场或后续线级录制的固定位置出现差异。首处及帧数见下列断言。 `b-select-quest-failure.requester: transcript differs at significant line 17 (expected 106 lines, observed 110).` | 失败 | 失败 |
| `Characterization.SelectCharacterCompensationCharacterizationTests.A_failed_quest_synchronization_delivers_the_whole_entry_batch_before_the_close` | 旧录制/字节 | 两份档案都在入场或后续线级录制的固定位置出现差异。首处及帧数见下列断言。 `b-select-quest-failure.requester: transcript differs at significant line 17 (expected 106 lines, observed 110).` | 失败 | 失败 |
| `Characterization.SelectCharacterSuccessCharacterizationTests.Login_create_and_select_produce_the_recorded_transcript` | 旧录制/帧序 | 首个额外帧是公会成员 0x007F 及角色管理 0x0466，断言在对比文件前失败。 `Assert.Equal() Failure: Collections differ` | 失败 | 失败 |
| `Characterization.SessionEntryWireCharacterizationTests.Login_create_and_select_send_the_recorded_entry_transcript` | 档案/录制 | 首次差异为 NOTI 0x000E，长度 624→1230 字节且物品条数 6→12。旧档通过，新档在基线提交已失败。 `j-session-entry.player: transcript differs at significant line 100 (expected 226 lines, observed 226).` | 无此失败 | 失败 |
| `Integration.IllusionTowerStageFrameIntegrationTests.Raw_tower_start_and_death_pickup_frames_reach_registered_decoders_and_real_run(dungeonId: 11000)` | 时序 | 重叠运行中等待怪物进入死亡状态耗尽测试预算，隔离复跑该理论 2 个参数均通过。 `System.Threading.Tasks.TaskCanceledException : A task was canceled.` | 无此失败 | 无此失败 |
| `Integration.PackageOpeningIntegrationTests.Opening_without_selection_and_truncated_requests_are_answered_without_disconnect(opcode: 1104, captured: "00420048B398007A0047B398003C00", failure: "0002")` | 时序 | 重叠运行中读 socket 帧超过测试的 8 秒总预算，隔离复跑该理论 4 个参数均通过。 `System.OperationCanceledException : The operation was canceled.` | 无此失败 | 无此失败 |
| `Integration.PackageOpeningIntegrationTests.Opening_without_selection_and_truncated_requests_are_answered_without_disconnect(opcode: 208, captured: "0042007A00", failure: "0002")` | 时序 | 重叠运行中读 socket 帧超过测试的 8 秒总预算，隔离复跑该理论 4 个参数均通过。 `System.OperationCanceledException : The operation was canceled.` | 无此失败 | 无此失败 |
| `Outbound.OutboundSenderTests.A_slow_entry_before_an_early_finished_middle_one_is_still_cut_at_the_limit(shape: ConnectionAlreadyFailed)` | 时序 | 重叠运行观察到 3.41 秒，超出测试的墙钟允许值，隔离复跑该理论 3 个参数均通过。 `00:00:03.4066751` | 无此失败 | 无此失败 |

### Dfo.Server.Persistence.Tests

0 项失败。

### Dfo.Server.Protocol.Tests

| 用例 | 归因 | 决定性证据 | 旧档审计 | 同档基线 |
| --- | --- | --- | --- | --- |
| `Game.SelectCharacter.SelectCharacterAcceptedTranscriptTests.AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline` | 旧录制 | 选角静态基准第 13 帧摘要或帧数 73→74 偏离，需对齐当前线级协议 oracle。 `Frame 13: expected=3160D61D534CABED25EBCD39701C3D14AF7D550F68076181591C11186198DC1E, actual=60A8FB32270AE887B3D83D7C26A29A58F9C9E3CAF6D37D0DDA7491A3FF2EDAC3` | 失败 | 失败 |
| `Game.SelectCharacter.SelectCharacterProductionStateTests.ApplicationProducedResult_EncodesTheCompleteStaticStream` | 旧录制 | 选角静态基准第 13 帧摘要或帧数 73→74 偏离，需对齐当前线级协议 oracle。 `Assert.Equal() Failure: Values differ` （73 → 74） | 失败 | 失败 |

## 并行失败复跑

本轮 77 项全量失败中，72 项的用例身份在同档基线已失败。其余 5 项在同档基线已通过，这轮隔离复跑也通过。两项拆包用例耗尽读帧预算，一项等待怪物死亡状态，一项超过 3 秒发送时限，一项报价前收到 `NoSession`。最后一项失去会话的调用链尚未复现。该批次的异常、超时栈和完整用例身份保留在本机 `verified/` 与 `host-final/` 的 TRX，复跑证据分别为 `package-retry/`、`net-retry/`、`cera-retry/`。
