# Spec 基线验证记录（38c1810e8）

- 环境：macOS，.NET SDK 10，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，2026-12-02。
- 原始输出只保存在本地 `.local-evidence/spec003-baseline/`，不入库。
- 基线代码与 spec-002 完成提交 d0b573b12 相同（其后只有任务产物提交）。

| 检查 | 命令 | 结果 |
|---|---|---|
| 构建 | `dotnet build Server/86JP.Server.slnx -c Release --no-incremental` | 0 警告，0 错误 |
| Unit | `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` | 全部通过：Application 1427、Protocol 1144、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1 |
| 非 Unit 守护 | `--filter 'FullyQualifiedName~GameplayWriteEntryTableTests\|FullyQualifiedName~GameplayStateCensusTests\|FullyQualifiedName~ItemLifetimeSourceTests'` | 共 21 个，3 个失败，明细见下 |
| 全量（含 PVF） | `dotnet test Server/86JP.Server.slnx -c Release --no-build` | 78 个失败（Application 25、Protocol 27、Networking 18、Persistence 4、Host 3、Infrastructure 1），失败身份清单见 [baseline-failures.txt](baseline-failures.txt) |
| 项目引用 | `python3 -B Tool/ProjectReferences/check.py` | 通过（13 个生产项目，32 条直接引用） |

与 spec-002 基线清单相比，失败身份的差异只有两项，均为既有的时序不稳定：
- `OutboundRealSocketTests.A_slow_reader_with_a_small_window_gets_a_large_batch_in_full_before_the_fin` 本次失败；
- `EquipmentUpgradeWireTests.Lucky_tickets_...` 本次通过。

**与本 Spec 直接相关的基线事实**：以下线级入场表征在基线上已因 golden 与当前 PVF／代码不符而失败，不能直接作为帧序证据：
- `SelectCharacterSuccessCharacterizationTests.Login_create_and_select_produce_the_recorded_transcript`；
- `SelectCharacterCompensationCharacterizationTests` 全部 4 个用例。

线级帧序对照改用基线录制（见 TASK-01）。

## 守护失败身份

以下三项与 spec-002 基线（fb41285c0）完全相同。

1. **`GameplayWriteEntryTableTests.Every_member_of_the_listed_types_is_classified_and_exactly_the_writes_assert`**：8 个成员未分类，分别是：
   - `EntryService.StageGiantDragonCardExpiry`
   - `EntryService.WithGiantDragonCards`
   - `PartyService` 的 `IPartyAncientGateInterestDomainService.Add`、`Read`、`Reset`
   - `PartyService` 的 `IPartyHellInterestDomainService.Add`、`Read`、`Reset`
2. **`ItemLifetimeSourceTests.Only_the_listed_files_compare_a_raw_item_deadline`**：`Dfo.Server.Application/Inventory/CeraShopRuleService.cs:123` 不在允许清单中。
3. **`GameplayStateCensusTests.Every_singleton_holding_mutable_state_is_a_write_entry_or_a_listed_exemption`**：14 个违规持有者，分别是：
   - `GoldLimitRuleService`
   - `EquipmentCompoundDomainService`
   - `AuraPartyTeleportDomainService`
   - `StreetAssaultBattleDomainService`
   - `StreetAssaultInvitationDomainService`
   - `StoryBookDomainService`
   - `PlayerTradeDomainService`
   - `AncientGateRules`
   - `EpicLootDomainService`
   - `RandomHellRules`
   - `EquipmentUnlockTimer`
   - `EpicLootTimer`
   - `StreetAssaultResultNotices`
   - `StreetAssaultTownFlags`

## 判定口径

- **守护**：完成提交上这三项的失败身份必须是上列集合的子集。
- **全量**：完成提交上的失败身份必须是 `baseline-failures.txt` 的子集；已知时序不稳定用例单独复跑判定。
