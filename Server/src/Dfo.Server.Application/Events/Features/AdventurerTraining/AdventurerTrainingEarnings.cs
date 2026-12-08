using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Application.Events;

internal sealed class AdventurerTrainingWorldDrop(AdventurerTrainingRules rules, IEventManagementDomainService events,
    ICharacterDomainService characters, IDungeonDefinitionSource dungeons, TimeProvider clock) : IWorldDropContribution
{
    public async ValueTask<IReadOnlyList<RolledDrop>> DrawAsync(MonsterDropRequest request, CancellationToken ct)
    {
        var context = request.Context;
        if (rules.CoinDropPercent == 0 || context.RandomDropCount == 0 || context.MonsterRank is < 0 or > 3
            || !await events.IsOpenAsync<AdventurerTrainingEvent>(clock.GetUtcNow(), ct).ConfigureAwait(false)
            || await characters.Get(context.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } character
            || character.Level < rules.MinimumLevel
            || await dungeons.GetAsync(context.DungeonId, ct).ConfigureAwait(false) is not { } dungeon
            || !DungeonRecommendation.IsRecommended(dungeon, character.Level))
            return [];

        var seed = DropRandom.SeedFor(context.Seed, context.MapId, context.Cell.X, context.Cell.Y, context.ActorSequence)
            ^ 0x4144_5645_4E54_5552UL;
        var draw = new DropRandom(DropRandom.ForRound(seed, new(DropDrawEntry.World, 0)));
        return draw.Next(100) <= rules.CoinDropPercent
            ? [new(IAdventurerTrainingDomainService.CoinItem, 1, DropRarity.Rare, DropItemKind.Stackable)]
            : [];
    }
}

internal sealed class AdventurerTrainingOnlineTask(ISelectedSessionSnapshotQuery online, IOnlineUserQueryDomainService users,
    IOnlineCharacterRuntimeDomainService runtime, IEventManagementDomainService events, IAdventurerTrainingDomainService training,
    ICommandWorkUnits units, ICommandProjections projections, TimeProvider clock) : IScheduledGameplayTask
{
    internal const string TaskId = "adventurer-training.online";

    public async ValueTask<ScheduledTaskBusinessResult> RunAsync(CommandExecutionContext execution, ScheduledTaskContext scheduled,
        CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (!await events.IsOpenAsync<AdventurerTrainingEvent>(now, ct).ConfigureAwait(false))
            return ScheduledTaskBusinessResult.Success;
        foreach (var session in online.Snapshot())
        {
            var changed = await units.WriteAsync(execution, new(TaskId, [ScheduledSessionRecipient.Capture(session, users)]),
                (_, token) => training.RecordOnlineAsync(session, now, token), ct).ConfigureAwait(false);
            if (changed && runtime.StandingOf(session) is { Area.TownId: IAdventurerTrainingDomainService.ActivityTown })
                await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
                    new EventsChanged(new EventRefreshReason.EventSignal(AdventurerTrainingEvent.Definition.EventId, "online")), ct)
                    .ConfigureAwait(false);
        }
        return ScheduledTaskBusinessResult.Success;
    }
}
