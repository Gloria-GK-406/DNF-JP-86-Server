using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed record ActivityTownNpcOptions(bool MoroLaboratoryEnabled, bool RoundTableEnabled);

internal sealed class ActivityTownNpcDomainService(ActivityTownNpcOptions options,
    IEventManagementDomainService events, ITownDefinitionSource towns, TimeProvider clock) : IActivityTownNpcDomainService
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
            && await CanPlaceMerlinAsync(merlin.Position.NpcId, ct).ConfigureAwait(false))
            displays.Add(new(merlin, await events.IsOpenAsync<RoundTableEntranceEvent>(now, ct).ConfigureAwait(false)));
        return displays;

        bool Matches<TEvent>(TownNpcPlacement npc) where TEvent : class, IManagedEventDeclaration =>
            townId == npc.TownId && areaId == npc.AreaId
            && (changedEventId is null || changedEventId == TEvent.Definition.EventId);
    }

    private async ValueTask<bool> CanPlaceMerlinAsync(int npcId, CancellationToken ct)
    {
        var seria = (await towns.GetAsync(2, ct).ConfigureAwait(false))?.AreaAt(0);
        if (seria is null || (await towns.GetNpcIdsAsync(seria.MapPath, ct).ConfigureAwait(false)).Contains(npcId))
            return false;

        // An unqualified map lookup only reports IDs shared by both regional variants.
        // A placement in either variant would still duplicate the dynamic NPC.
        return !(await towns.GetNpcIdsAsync("common/(r)gate_seria.map", ct).ConfigureAwait(false)).Contains(npcId)
            && !(await towns.GetNpcIdsAsync("common/(f)gate_seria.map", ct).ConfigureAwait(false)).Contains(npcId);
    }
}
