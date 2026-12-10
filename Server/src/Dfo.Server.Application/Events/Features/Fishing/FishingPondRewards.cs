using System.Security.Cryptography;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class FishingPondRewards(IPackageOpeningDefinitionSource content, IPackageOpeningRuleService rolls)
{
    internal const int CanItem = 490003474;
    internal const int RareBag = 490003466;
    private const int NoCatch = 10002589;
    private const int MusicBox = 10002928;
    private const int FirstPool = 490003475;

    internal async ValueTask<OpeningPackageDefinition?> ReadAsync(int tier, CancellationToken ct)
    {
        var pool = await content.GetAsync(FirstPool + tier, ct).ConfigureAwait(false);
        if (pool is not { Kind: OpeningPackageKind.Package, Diagnostics.IsEmpty: true, FixedRewards.IsEmpty: true }
            || pool.Pools.Length != (tier < 2 ? 2 : 3)
            || !Valid(pool.Pools[0], item => item == CanItem || item == MusicBox)
            || !Valid(pool.Pools[1], item => item == NoCatch || FishingRules.Catches.Skip(1).Contains(item))
            || (pool.Pools.Length == 3 && !Valid(pool.Pools[2], item => item == NoCatch || item == RareBag)))
            return null;
        return pool;
    }

    internal IReadOnlyList<ItemDeliveryGrant> Draw(OpeningPackageDefinition pool)
    {
        // The same-period announcement promises a can; the first PVF group also references
        // a client-side music-box effect, not an inventory item. Leave that effect disabled.
        var items = rolls.Roll(pool with { Pools = pool.Pools.RemoveAt(0) }, OpeningDraw.Plain,
            RandomNumberGenerator.GetInt32(int.MaxValue));
        return [new(CanItem, 1), .. items.Where(reward => reward.ItemId != NoCatch)
            .Select(reward => new ItemDeliveryGrant(reward.ItemId, reward.Count))];
    }

    private static bool Valid(OpeningRewardPool pool, Func<int, bool> known) =>
        pool is { Draws: 1, Job: null } && !pool.Choices.IsEmpty
        && pool.Choices.All(choice => choice.Weight > 0 && choice.Reward.Count == 1 && known(choice.Reward.ItemId));
}