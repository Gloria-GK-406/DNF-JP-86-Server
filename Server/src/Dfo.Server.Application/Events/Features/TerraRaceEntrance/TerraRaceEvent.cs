using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Scheduling;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events;

internal sealed class TerraRaceEvent(TerraRaceTownRuleService town)
    : IManagedEventDeclaration, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(ITerraRaceDomainService.EventId, "terra-race",
        new(0, "initial", false, "泰拉遗迹竞速", "泰拉遗迹竞速",
            "单人限时击破遗迹目标，个人最佳成绩进入本期排行榜。", "", "", null, null), SupportsNewSeason: true)
    {
        ControlledContent = new() { Dungeons = [ITerraRaceDomainService.DungeonId] },
        Deployment = new("TerraRace") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
        Calendar = [new()],
    };

    public async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        await town.ReadPlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } gate ? [gate] : [];
}
