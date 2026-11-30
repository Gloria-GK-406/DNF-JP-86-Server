using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Inventory;

internal sealed class AvatarDisjointRuleService(IAvatarDisjointDefinitionSource definitions)
{
    public async ValueTask<IReadOnlyList<ItemDeliveryGrant>> RollAsync(int itemId, int seed, CancellationToken ct)
    {
        if (await definitions.GetAvatarAsync(itemId, ct).ConfigureAwait(false) is not
            { Timed: false, ProhibitsDisjoint: false, Grade: >= 1 and <= 3 } template)
            return [];
        var grade = template.Grade;
        if (definitions.RewardPools() is not { } pools
            || pools.Splendid.Count == 0 || (grade >= 2 && pools.Brilliant.Count == 0)
            || (grade == 3 && pools.Platinum.Count == 0))
            return [];

        var random = new Random(seed);
        var count = grade == 1 ? 2 : 3;
        var draws = new int[count];
        for (var i = 0; i < count; i++)
        {
            var roll = random.Next(100);
            var pool = grade switch
            {
                2 when roll >= 95 => pools.Brilliant,
                3 when roll >= 85 => pools.Platinum,
                3 when roll >= 55 => pools.Brilliant,
                _ => pools.Splendid,
            };
            draws[i] = pool[random.Next(pool.Count)];
        }
        return draws.GroupBy(id => id).Select(group => new ItemDeliveryGrant(group.Key, group.Count())).ToArray();
    }
}
