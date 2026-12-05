using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World.BossTower;

namespace Dfo.Server.Application.World;

internal sealed record ActivityTownNpcOptions(bool MoroLaboratoryEnabled, bool RoundTableEnabled, bool DailyBossTowerEnabled);

internal sealed class ActivityTownNpcDomainService(ActivityTownNpcOptions options,
    IEventManagementDomainService events, RoundTableDungeonRuleService roundTable, ICardGameDomainService cardGame,
    DailyBossTowerRuleService bossTower, GothicPartyRuleService gothicParty, TimeProvider clock) : IActivityTownNpcDomainService
{
    public async ValueTask<IReadOnlyList<TownNpcDisplay>> ReadDisplaysAsync(byte townId, byte areaId,
        int? changedEventId, DateTimeOffset? at, CancellationToken ct)
    {
        var now = at ?? clock.GetUtcNow();
        List<TownNpcDisplay> displays = [];
        var monie = MoroLaboratoryRuleService.EntranceNpc;
        if (options.MoroLaboratoryEnabled && Matches<MoroLaboratoryEvent>(monie))
            displays.Add(new(monie, await events.IsOpenAsync<MoroLaboratoryEvent>(now, ct).ConfigureAwait(false)));
        var merlin = RoundTableDungeonRuleService.EntranceNpc;
        if (options.RoundTableEnabled && Matches<RoundTableEntranceEvent>(merlin)
            && await roundTable.CanPlaceEntranceNpcAsync(ct).ConfigureAwait(false))
            displays.Add(new(merlin, await events.IsOpenAsync<RoundTableEntranceEvent>(now, ct).ConfigureAwait(false)));
        if (await cardGame.ReadNpcDisplayAsync(townId, areaId, changedEventId, now, ct).ConfigureAwait(false) is { } kronos)
            displays.Add(kronos);
        var crea = DailyBossTowerRuleService.EventNpc;
        if (options.DailyBossTowerEnabled && Matches<DailyBossTowerEvent>(crea)
            && await bossTower.CanPlaceEventNpcAsync(ct).ConfigureAwait(false))
            displays.Add(new(crea, await events.IsOpenAsync<DailyBossTowerEvent>(now, ct).ConfigureAwait(false)));
        var cat = GothicPartyRuleService.EntranceNpc;
        if (Matches<GothicPartyEntranceEvent>(cat) && await gothicParty.IsCandidateAvailableAsync(ct).ConfigureAwait(false))
            displays.Add(new(cat, await events.IsOpenAsync<GothicPartyEntranceEvent>(now, ct).ConfigureAwait(false)));
        return displays;

        bool Matches<TEvent>(TownNpcPlacement npc) where TEvent : class, IManagedEventDeclaration =>
            townId == npc.TownId && areaId == npc.AreaId
            && (changedEventId is null || changedEventId == TEvent.Definition.EventId);
    }
}
