using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class JewelryBattleWorldDrop(JewelryBattleOptions options, IEventManagementDomainService events,
    IDungeonDefinitionSource dungeons, ICharacterDomainService characters, TimeProvider clock) : IWorldDropContribution
{
    public async ValueTask<IReadOnlyList<RolledDrop>> DrawAsync(MonsterDropRequest request, CancellationToken ct)
    {
        var context = request.Context;
        if (options.FragmentDropPercent == 0 || context.RandomDropCount == 0 || context.MonsterRank is < 0 or > 3
            || !await events.IsOpenAsync<JewelryBattleEvent>(clock.GetUtcNow(), ct).ConfigureAwait(false)
            || await dungeons.GetAsync(context.DungeonId, ct).ConfigureAwait(false) is not { } dungeon
            || await characters.Get(context.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } leader
            || !DungeonRecommendation.IsRecommended(dungeon, leader.Level))
            return [];

        const ulong fragmentSeed = 0x4A45_5745_4C46_5247UL;
        var seed = DropRandom.SeedFor(context.Seed, context.MapId, context.Cell.X, context.Cell.Y, context.ActorSequence)
            ^ fragmentSeed;
        var drops = new List<RolledDrop>();
        for (var round = 0; round < context.DrawMultipliers.For(DropDrawEntry.World); round++)
        {
            var random = new DropRandom(DropRandom.ForRound(seed, new(DropDrawEntry.World, round)));
            if (random.Hits(options.FragmentDropPercent, 100))
                drops.Add(new(JewelryBattleView.FragmentItemId, 1, DropRarity.Rare, DropItemKind.Stackable));
        }
        return drops;
    }
}
