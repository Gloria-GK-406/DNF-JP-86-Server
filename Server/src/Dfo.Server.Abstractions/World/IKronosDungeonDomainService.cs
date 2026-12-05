namespace Dfo.Server.Abstractions.World;

public interface IKronosDungeonDomainService : IDungeonBossClearHook
{
    bool Supports(int dungeonId);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
}
