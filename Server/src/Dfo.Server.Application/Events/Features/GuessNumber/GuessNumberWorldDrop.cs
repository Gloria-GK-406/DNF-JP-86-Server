using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class GuessNumberWorldDrop(ManagedEventConfigurationDomainService configurations,
    ICharacterDomainService characters, IDungeonDefinitionSource dungeons, TimeProvider clock) : IWorldDropContribution
{
    public async ValueTask<IReadOnlyList<RolledDrop>> DrawAsync(MonsterDropRequest request, CancellationToken ct)
    {
        var context = request.Context;
        if (context.RandomDropCount == 0 || context.MonsterRank is < 0 or > 3
            || configurations.Find(GuessNumberEvent.Definition.EventId) is not { } activity)
            return [];

        var configuration = await configurations.ReadAsync(activity.Definition, ct).ConfigureAwait(false);
        var chance = GuessNumberSettings.Read(configuration).BoxDropPercent;
        if (chance == 0
            || !await configurations.IsOpenAsync(activity, configuration, clock.GetUtcNow(), ct).ConfigureAwait(false)
            || await characters.Get(context.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { Level: >= GuessNumberEvent.MinimumLevel } leader
            || await dungeons.GetAsync(context.DungeonId, ct).ConfigureAwait(false) is not { } dungeon
            || !DungeonRecommendation.IsRecommended(dungeon, leader.Level))
            return [];

        var seed = DropRandom.SeedFor(context.Seed, context.MapId, context.Cell.X, context.Cell.Y, context.ActorSequence)
            ^ 0x4755_4553_5342_4F58UL;
        var drops = new List<RolledDrop>();
        for (var round = 0; round < context.DrawMultipliers.For(DropDrawEntry.World); round++)
        {
            var random = new DropRandom(DropRandom.ForRound(seed, new(DropDrawEntry.World, round)));
            if (random.Next(100) <= chance)
                drops.Add(new(GuessNumberEvent.DigitalBox, 1, DropRarity.Rare, DropItemKind.Stackable));
        }
        return drops;
    }
}
