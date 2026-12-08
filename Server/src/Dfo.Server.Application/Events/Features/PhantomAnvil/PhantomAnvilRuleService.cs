using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Characters;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Events;

internal sealed record PhantomAnvilReinforcementDecision(PhantomAnvilOutcome Outcome, byte Level,
    ItemDeliveryGrant? Reward, bool RewardOncePerTier = false);

internal sealed class PhantomAnvilRuleService(IConfigurationSection configuration, IPhantomAnvilContentSource content,
    ITownDefinitionSource towns)
{
    public const int DailyBoxItemId = 490000659;
    public const int HammerItemId = 490000660;
    public const string RewardSource = "幻影强化铁砧";
    private const int OncePerTierFrom = 10;
    public const int RollScale = 100_000;

    public bool Enabled { get; } = configuration.GetValue("Enabled", false);
    public bool EnableTownNpc { get; } = configuration.GetValue("EnableTownNpc", false);

    public async ValueTask<bool> CanPlaceNpcAsync(CancellationToken ct)
    {
        var npc = PhantomAnvilEvent.Entrance;
        return Enabled && EnableTownNpc && content.Load().HasNpc
            && (await towns.GetAsync(npc.TownId, ct).ConfigureAwait(false))?.AreaAt(npc.AreaId) is { } area
            && !(await towns.GetNpcIdsAsync(area.MapPath, ct).ConfigureAwait(false)).Contains(npc.Position.NpcId);
    }

    public static CharacterPositionState? TeleportDestination(int itemId, int npcId, byte townId)
    {
        var npc = PhantomAnvilEvent.Entrance;
        if (itemId != PhantomAnvilClient.TeleportItemId || npcId != npc.Position.NpcId || townId != npc.TownId)
            return null;
        // The NPC potion places the player below the minimap marker (A21 RVA 0x011328EB).
        return new(townId, npc.AreaId, checked((short)npc.Position.X), checked((short)(npc.Position.Y + 30)), 0);
    }

    public int DailyHammers { get; } = configuration["DailyHammers"] switch
    {
        null => 5,
        var count when int.TryParse(count, out var value) && value is > 0 and <= 1000 => value,
        _ => throw new InvalidOperationException("PhantomAnvil:DailyHammers must be between 1 and 1000."),
    };

    public IReadOnlyList<int> Choices(byte job) =>
        content.Load().Weapons.GetValueOrDefault(CharacterJobFamilies.Resolve(job)) ?? [];

    public bool IsPhantomWeapon(int itemId) => content.Load().Weapons.Values.Any(choices => choices.Contains(itemId));

    public byte MaximumLevel => checked((byte)content.Load().Tiers.Count);

    public PhantomAnvilTier? Tier(byte currentLevel) => currentLevel < content.Load().Tiers.Count
        ? content.Load().Tiers[currentLevel] : null;

    public static PhantomAnvilReinforcementDecision ResolveReinforcement(byte currentLevel, PhantomAnvilTier tier, int roll)
    {
        if (!EquipmentReinforcementRules.Succeeds(tier.FailureWeight, roll))
            return new(PhantomAnvilOutcome.Failed, 0, tier.FailureRefund > 0 ? new(HammerItemId, tier.FailureRefund) : null);

        var level = checked((byte)(currentLevel + 1));
        return new(PhantomAnvilOutcome.Succeeded, level, tier.SuccessReward, level >= OncePerTierFrom);
    }
}
