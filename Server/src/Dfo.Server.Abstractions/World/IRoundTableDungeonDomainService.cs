using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World;

public interface IRoundTableDungeonDomainService : IDungeonBossClearHook
{
    bool QuestPathEnabled { get; }
    bool Supports(int dungeonId);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
    ValueTask<RoundTableDungeonState?> ReadStateAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
}

public sealed record RoundTableDungeonState(
    IReadOnlyList<RoundTableRemainingEntries> Entries, byte NormalProgress, byte GuildProgress)
{
    public const int NormalSequence = 106;
    public const int GuildSequence = 109;
}

public sealed record RoundTableRemainingEntries(int DungeonId, byte Remaining);
