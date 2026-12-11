using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class SouthernDaleRuleService(ISouthernDaleContentSource content) : ISouthernDaleRuleService
{
    internal const int DungeonId = 100;
    /// <summary>The calendar entry the dungeon's PVF <c>[schedule]</c> names; the content source rejects any other.</summary>
    internal const int ScheduleEventId = 2330;
    public bool Supports(int dungeonId) => dungeonId == DungeonId;
    public int TicketItemId => 2680738;
    public ValueTask<SouthernDaleDefinition> DefinitionAsync(CancellationToken ct) => content.ReadAsync(ScheduleEventId, ct);
}
