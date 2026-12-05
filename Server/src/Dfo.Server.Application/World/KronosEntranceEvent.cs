using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal sealed class KronosEntranceEvent : IManagedEventDeclaration, IManagedEventInfoContribution
{
    // Three Kingdoms already owns managed ID 2285. Hermes still reads that ID on the client.
    internal const int ClientVisibilityEventId = 2285;

    public static ManagedEventDefinition Definition { get; } = new(10002, "kronos-entrance",
        new(0, "initial", false, "众神之墓", "众神之墓", "带上邀请函，经赫尔墨斯前往众神议会厅。",
            "", "", null, null), SupportsNewSeason: false)
    {
        ScheduledTargets = new()
        {
            Dungeons = new(80, [KronosDungeonRuleService.NormalDungeonId, KronosDungeonRuleService.GuildDungeonId]),
        },
    };

    public EventInfo[] ProjectInfo(EventConfiguration configuration) =>
    [
        Definition.DetailedInfo(configuration, "") with { EventId = ClientVisibilityEventId },
        SharedEntranceEventInfo.Project(configuration),
    ];
}
