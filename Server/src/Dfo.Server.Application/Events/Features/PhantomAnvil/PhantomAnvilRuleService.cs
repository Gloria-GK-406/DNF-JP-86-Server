using Dfo.Server.Abstractions.Events;
using Dfo.Server.Application.Characters;
using Dfo.Server.Application.Inventory;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Events;

internal sealed class PhantomAnvilRuleService(IConfigurationSection configuration, IPhantomAnvilContentSource content)
{
    public const int HammerItemId = 490000660;
    public const string RewardSource = "幻影强化铁砧";
    public const int OncePerTierFrom = 10;
    public const int RollScale = 100_000;

    public string? Season { get; } = configuration["Enabled"]?.Equals("true", StringComparison.OrdinalIgnoreCase) == true
        && configuration["Season"]?.Trim() is { Length: > 0 and <= 64 } season ? season : null;

    public int DailyHammers { get; } = configuration["DailyHammers"] switch
    {
        null => 5,
        var count when int.TryParse(count, out var value) && value is > 0 and <= 1000 => value,
        _ => throw new InvalidOperationException("PhantomAnvil:DailyHammers must be between 1 and 1000."),
    };

    public IReadOnlyList<int> Choices(byte job) =>
        content.Load().Weapons.GetValueOrDefault(CharacterJobFamilies.Resolve(job)) ?? [];

    public bool IsPhantomWeapon(int itemId) => content.Load().Weapons.Values.Any(choices => choices.Contains(itemId));

    public PhantomAnvilTier? Tier(byte currentLevel) => currentLevel < content.Load().Tiers.Count
        ? content.Load().Tiers[currentLevel] : null;

    public static bool Succeeds(PhantomAnvilTier tier, int roll) =>
        EquipmentReinforcementRules.Succeeds(tier.FailureWeight, roll);
}
