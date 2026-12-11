using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class GothicPartyEntranceEvent(GothicPartyRuleService rules)
    : IManagedEventDeclaration, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(2256, "gothic-party-entrance",
        new(0, "permanent", false, "哥特萝莉派对", "哥特萝莉派对",
            "前往暗黑城活动大厅挑战，通关获得少女心。", "", "", DateTimeOffset.UnixEpoch,
            new DateTimeOffset(2037, 12, 31, 23, 59, 59, TimeSpan.FromHours(8))), SupportsNewSeason: false)
    {
        ControlledContent = new() { Dungeons = [GothicPartyRuleService.DungeonId] },
        ScheduledTargets = new() { DungeonOrder = 80 },
        TownNpcs = [new(GothicPartyRuleService.EntranceNpc)],
        Calendar = [new()],
    };

    public ValueTask<bool> CanPlaceTownNpcsAsync(CancellationToken ct) => rules.IsCandidateAvailableAsync(ct);
}
