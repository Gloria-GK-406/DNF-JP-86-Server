# Spec 基线验证记录（fb41285c0）

- 环境：macOS，.NET SDK 10，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，2026-12-02。
- 原始输出只保存在本地 `.local-evidence/baseline/`，不入库。

| 检查 | 命令 | 结果 |
|---|---|---|
| 构建 | `dotnet build Server/86JP.Server.slnx -c Release` | 0 警告，0 错误 |
| Unit | `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` | 全部通过：Application 1374、Protocol 1089、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1 |
| 非 Unit 守护 | `--filter 'FullyQualifiedName~GameplayWriteEntryTableTests\|FullyQualifiedName~GameplayStateCensusTests\|FullyQualifiedName~ItemLifetimeSourceTests'` | 共 21 个，3 个失败，明细见下 |
| 全量（含 PVF） | `dotnet test Server/86JP.Server.slnx -c Release --no-build` | 78 个失败，失败身份清单见 [baseline-failures.txt](baseline-failures.txt)：Application 25、Protocol 27、Networking 18、Persistence 4、Host 3、Infrastructure 1 |

## 守护失败身份

以下三项与 spec-001 基线（5b9820af8）完全相同。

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

- **守护**：完成提交上这三项的失败身份必须是上列集合的子集。违规持有者、未分类成员、未列入清单的文件都不得新增。
- **全量**：完成提交上的失败身份必须是 `baseline-failures.txt` 的子集。
