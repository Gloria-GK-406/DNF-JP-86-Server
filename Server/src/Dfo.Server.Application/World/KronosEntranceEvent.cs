using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class KronosEntranceEvent(KronosDungeonRuleService rules)
    : IManagedEventDeclaration, IManagedEventDynamicSurface
{
    // Three Kingdoms already owns managed ID 2285. Hermes still reads that ID on the client.
    internal const int ClientVisibilityEventId = 2285;

    public static ManagedEventDefinition Definition { get; } = new(10002, "kronos-entrance",
        new(0, "initial", false, "众神之墓", "众神之墓", "带上邀请函，经赫尔墨斯前往众神议会厅。",
            "", "", null, null), SupportsNewSeason: false)
    {
        ControlledContent = new()
        {
            Dungeons = [KronosDungeonRuleService.NormalDungeonId, KronosDungeonRuleService.GuildDungeonId],
            Towns = [KronosDungeonRuleService.TownId],
        },
        ScheduledTargets = new()
        {
            Dungeons = new(85, [KronosDungeonRuleService.NormalDungeonId, KronosDungeonRuleService.GuildDungeonId]),
        },
        TownNpcs = [new(KronosDungeonRuleService.EntranceNpc)],
        Deployment = new("Kronos") { SwitchedSurfaces = [ManagedEventSurface.TownNpc] },
        Calendar = [new() { ClientEventId = ClientVisibilityEventId }, SharedEntranceEventInfo.Marker],
    };

    // Hermes leads into the council hall, so he stays away while content has no entrance for him.
    public ValueTask<bool> CanPlaceTownNpcsAsync(CancellationToken ct) => rules.HasEntranceAsync(ct);
}
