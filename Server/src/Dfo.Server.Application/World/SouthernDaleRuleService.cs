using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class SouthernDaleRuleService(ISouthernDaleContentSource content) : ISouthernDaleRuleService
{
    internal const int DungeonId = 100;
    public bool Supports(int dungeonId) => dungeonId == DungeonId;
    public int TicketItemId => 2680738;
    // Server activity identity follows the DGN schedule; no native link syntax is asserted.
    public string ActivityLink => "";
    public ValueTask<SouthernDaleDefinition> DefinitionAsync(CancellationToken ct) => content.ReadAsync(SouthernDaleEntranceEvent.Definition.EventId, ct);
}
