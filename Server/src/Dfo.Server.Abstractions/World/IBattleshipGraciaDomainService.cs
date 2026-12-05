using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World;

public interface IBattleshipGraciaDomainService : IDungeonBossClearHook
{
    ValueTask<IReadOnlyList<(int DungeonId, int Remaining)>> RemainingAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
}
