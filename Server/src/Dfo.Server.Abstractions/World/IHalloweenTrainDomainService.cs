using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World;

public interface IHalloweenTrainDomainService
{
    bool Supports(int dungeonId);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext entry, CancellationToken ct);
    ValueTask<bool> SettleAsync(CharacterId character, uint sections, uint candyCarts, DateTimeOffset at, CancellationToken ct);
}
