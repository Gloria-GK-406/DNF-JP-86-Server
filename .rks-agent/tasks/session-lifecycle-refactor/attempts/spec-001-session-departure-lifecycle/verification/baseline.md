# Spec 基线验证记录（5b9820af8）

macOS，.NET SDK 10，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，2026-12-02。

| 检查 | 命令 | 结果 |
|---|---|---|
| 构建 | `dotnet build Server/86JP.Server.slnx -c Release` | 0 警告 0 错误 |
| Unit | `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` | 全部通过（Application 1264、Protocol 1067、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1） |
| 非 Unit 守护 | `--filter 'FullyQualifiedName~GameplayWriteEntryTableTests\|FullyQualifiedName~GameplayStateCensusTests\|FullyQualifiedName~ItemLifetimeSourceTests'` | 21 个中 3 个失败（见下） |

## 基线失败身份

1. `GameplayWriteEntryTableTests.Every_member_of_the_listed_types_is_classified_and_exactly_the_writes_assert`：未分类成员 8 个——`EntryService.StageGiantDragonCardExpiry`、`EntryService.WithGiantDragonCards`、`PartyService` 的 `IPartyAncientGateInterestDomainService.Add/Read/Reset`、`IPartyHellInterestDomainService.Add/Read/Reset`。
2. `ItemLifetimeSourceTests.Only_the_listed_files_compare_a_raw_item_deadline`：`Dfo.Server.Application/Inventory/CeraShopRuleService.cs:123` 未列入。
3. `GameplayStateCensusTests.Every_singleton_holding_mutable_state_is_a_write_entry_or_a_listed_exemption`：14 个违规持有者——`GoldLimitRuleService`、`EquipmentCompoundDomainService`、`AuraPartyTeleportDomainService`、`StreetAssaultBattleDomainService`、`StreetAssaultInvitationDomainService`、`StoryBookDomainService`、`PlayerTradeDomainService`、`AncientGateRules`、`EpicLootDomainService`、`RandomHellRules`、`EquipmentUnlockTimer`、`EpicLootTimer`、`StreetAssaultResultNotices`、`StreetAssaultTownFlags`。

判定口径：完成提交上这三项的失败身份必须是上列集合的子集（违规持有者、未分类成员、未列文件均不得新增）。
