using System.Text.Json;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using static Dfo.Server.Application.Events.PhoenixWeaponEvent;

namespace Dfo.Server.Application.Events;

public sealed class PhoenixWeaponRuleService(IPhoenixWeaponDefinitionSource definitions, IItemPlacementRuleService items,
    IPackageOpeningDefinitionSource packages, IDungeonDefinitionSource dungeons)
{
    private const int ClaimLevel = 20;
    private const int ReinforcementLevel = 30;
    private const byte ExchangeLevel = 15;
    private const int ReinforcementStep = 3;
    private const int ClearsPerReinforcement = 3;
    internal const int DailyLimit = 15;
    private const int MaxClears = 99;

    internal static JsonElement DefaultParameters => JsonSerializer.SerializeToElement(new { permanentClears = MaxClears });

    internal JsonElement ConfigureParameters(JsonElement? submitted)
    {
        if (submitted is null) return DefaultParameters;
        if (submitted is not { ValueKind: JsonValueKind.Object } value
            || value.EnumerateObject().ToArray() is not [{ Name: "permanentClears", Value: var clears }]
            || clears.ValueKind != JsonValueKind.Number || !clears.TryGetInt32(out var threshold)
            || threshold is < ClearsPerReinforcement or > MaxClears)
            throw new ArgumentException("永久化所需通关数必须为 3 到 99 之间的整数。");
        return JsonSerializer.SerializeToElement(new { permanentClears = threshold });
    }

    internal int PermanentClearThreshold(EventConfiguration configuration) =>
        configuration.Parameters?.GetProperty("permanentClears").GetInt32() ?? MaxClears;

    internal bool CanMakePermanent(EventConfiguration configuration, PhoenixWeaponProgress progress) =>
        !progress.Permanent && progress.Clears >= PermanentClearThreshold(configuration);

    internal bool CanExchange(PhoenixWeaponProgress progress, ItemSnapshot weapon) =>
        progress.Permanent && weapon.ReinforcementLevel == ExchangeLevel;

    internal bool CanProgress(int level) => level >= ClaimLevel;

    internal int ReinforcementsAvailable(PhoenixWeaponProgress progress) =>
        progress.Clears / ClearsPerReinforcement - progress.Reinforcements;

    internal byte? NextReinforcement(int level, PhoenixWeaponProgress progress, ItemSnapshot weapon) =>
        level >= ReinforcementLevel && ReinforcementsAvailable(progress) > 0 && weapon.ReinforcementLevel < ExchangeLevel
            ? (byte)Math.Min(ExchangeLevel, weapon.ReinforcementLevel + ReinforcementStep) : null;

    internal bool CountsTowardProgress(DungeonRunState run, int level) =>
        CanProgress(level) && run.RunId.Value != Guid.Empty && run.ClearOpen
        && run.Layout is { IsPractice: false, ConsumesFatigue: true, Mode.Kind: DungeonRunKind.Ordinary };

    internal bool CanRecordClear(int dailyClears) => dailyClears < DailyLimit;

    internal PhoenixWeaponProgress RecordClear(PhoenixWeaponProgress progress, int day, int dailyClears) =>
        progress with { Clears = Math.Min(progress.Clears + 1, MaxClears), Day = day, DailyClears = dailyClears + 1 };

    internal int PermanentTemplate(int temporaryTemplate) => temporaryTemplate + 1;

    internal bool IsRegistered(ItemSnapshot item, PhoenixWeaponProgress progress, DateTimeOffset now) =>
        item.ItemUid == progress.WeaponIdentity && !item.IsMirror
        && item.ItemId == (progress.Permanent ? PermanentTemplate(progress.TemporaryTemplate) : progress.TemporaryTemplate)
        && (progress.Permanent ? item.Lifetime.IsPermanent
            : !item.Lifetime.IsPermanent && item.Lifetime.Deadline > now.ToUnixTimeSeconds());

    internal bool ReachedUpgradeReward(PhoenixLevelReward reward, int reinforcement) => reinforcement >= reward.RequiredLevel;

    internal async ValueTask<PhoenixLevelReward?> FindLevelRewardAsync(int tier, byte level, CancellationToken ct)
    {
        var rewards = definitions.ReadLevels();
        if (tier < 0 || tier >= rewards.Count || level < rewards[tier].RequiredLevel) return null;
        var reward = rewards[tier];
        return await items.PlacementForAsync(reward.ItemId, ct).ConfigureAwait(false) is not null ? reward : null;
    }

    internal PhoenixLevelReward? UpgradeReward() => definitions.ReadUpgradeReward();
    internal int? PermanentVoucher() => definitions.ReadPermanentVoucher();

    internal async ValueTask<PhoenixClearReward?> FindClearRewardAsync(int tier, int clears, CancellationToken ct)
    {
        var rewards = definitions.ReadClearRewards();
        if (tier < 0 || tier >= rewards.Count || clears < rewards[tier].RequiredClears) return null;
        var reward = rewards[tier];
        return await items.PlacementForAsync(reward.ItemId, ct).ConfigureAwait(false) is not null ? reward : null;
    }

    internal async ValueTask<PhoenixLevelReward?> FindDeliverableUpgradeRewardAsync(CancellationToken ct) =>
        UpgradeReward() is { } reward && await items.PlacementForAsync(reward.ItemId, ct).ConfigureAwait(false) is not null
            ? reward : null;

    internal async ValueTask<bool> IsRecommendedAsync(int dungeonId, int level, CancellationToken ct) =>
        await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is { } dungeon
        && DungeonRecommendation.IsRecommended(dungeon, level);

    internal async ValueTask<bool> CanBindStarterWeaponAsync(int template, CancellationToken ct) =>
        definitions.HasWeaponPair(template)
        && await items.PlacementForAsync(PermanentTemplate(template), ct).ConfigureAwait(false) is
            { WorldClass: ItemWorldClass.Equipment, Lifetime.IsLimited: false };

    internal async ValueTask<ManagedEventAvailability> CheckWeaponContentAsync(CancellationToken ct)
    {
        try
        {
            if (await items.PlacementForAsync(PhoenixStarterOpening.BoxItemId, ct).ConfigureAwait(false) is not
                    { WorldClass: ItemWorldClass.Interchangeable }
                || await packages.GetAsync(PhoenixStarterOpening.BoxItemId, ct).ConfigureAwait(false) is not
                    { Kind: OpeningPackageKind.Selection, SelectionCount: 1, Diagnostics.IsEmpty: true })
                return new("当前内容缺少可开启的凤凰武器自选礼盒。");
            foreach (var template in new[] { ShortSword, ShortSword + 1, Katana, Katana + 1 })
            {
                if (await items.PlacementForAsync(template, ct).ConfigureAwait(false) is not
                    { WorldClass: ItemWorldClass.Equipment, Lifetime.IsLimited: false }
                    || await items.WornSlotForAsync(template, ct).ConfigureAwait(false) != EquipmentGrowthDomainService.WeaponSlot)
                    return new("当前内容缺少可用的凤凰武器模板。");
            }
            return await items.PlacementForAsync(RequiemBox, ct).ConfigureAwait(false) is
                    { WorldClass: ItemWorldClass.Interchangeable, Lifetime.IsLimited: false }
                && await packages.GetAsync(RequiemBox, ct).ConfigureAwait(false) is
                    { Kind: OpeningPackageKind.Selection, SelectionCount: 1, Diagnostics.IsEmpty: true } box
                && box.Categories.Any(category => category.Rewards.Any(reward => reward.Upgrade == 12))
                ? new(null) : new("当前内容缺少可开启的 +12 镇魂武器礼盒。");
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return new($"无法读取凤凰武器活动内容。{error.Message}");
        }
    }
}
