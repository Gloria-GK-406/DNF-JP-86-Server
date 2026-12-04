namespace Dfo.Server.Abstractions.World;

public interface IBeanstalkDungeonDomainService
{
    bool Supports(int dungeonId);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
}
