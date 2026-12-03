using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.World;

internal sealed class HerasRuleService(IHerasContentSource source) : IHerasRuleService
{
    public const int Dungeon = 3900;
    public int DungeonId => Dungeon;
    public bool Supports(int dungeonId) => dungeonId == Dungeon;
    public int DailyEntries => 3;
    public ValueTask<HerasDefinition> DefinitionAsync(CancellationToken ct) => source.ReadAsync(HerasEntranceEvent.Definition.EventId, ct);
}
