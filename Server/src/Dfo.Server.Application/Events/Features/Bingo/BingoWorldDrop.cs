using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class BingoWorldDrop(BingoNativeSettings native, ManagedEventConfigurationDomainService configurations,
    ICharacterDomainService characters, BingoDungeonRuleService dungeons, TimeProvider clock) : IWorldDropContribution
{
    public async ValueTask<IReadOnlyList<RolledDrop>> DrawAsync(MonsterDropRequest request, CancellationToken ct)
    {
        var context = request.Context;
        if (!native.Enabled || context.RandomDropCount == 0 || context.MonsterRank is < 0 or > 3
            || configurations.Find(BingoEvent.Definition.EventId) is not { } activity)
            return [];

        var configuration = await configurations.ReadAsync(activity.Definition, ct).ConfigureAwait(false);
        if (!await configurations.IsOpenAsync(activity, configuration, clock.GetUtcNow(), ct).ConfigureAwait(false))
            return [];
        var chance = BingoRules.Read(configuration.Parameters).BoxDropPercent;
        if (chance == 0
            || await characters.Get(context.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } leader
            || !await dungeons.IsRecommendedAsync(context.DungeonId, leader.Level, ct).ConfigureAwait(false))
            return [];

        var seed = DropRandom.SeedFor(context.Seed, context.MapId, context.Cell.X, context.Cell.Y, context.ActorSequence)
            ^ 0x4249_4E47_4F42_4F58UL;
        var result = new List<RolledDrop>();
        for (var round = 0; round < context.DrawMultipliers.For(DropDrawEntry.World); round++)
        {
            var random = new DropRandom(DropRandom.ForRound(seed, new(DropDrawEntry.World, round)));
            if (!random.Hits(chance, 100)) continue;
            var item = BingoNativeContent.FirstBoxItemId + random.Next(BingoNativeContent.BoxBands) - 1;
            result.Add(new(item, 1, DropRarity.Rare, DropItemKind.Stackable));
        }
        return result;
    }
}
