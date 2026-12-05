using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

public interface IThreeKingdomsDungeonDomainService : IDungeonBossClearHook
{
    bool Supports(int dungeonId);
    ValueTask<DungeonEntryAttempt> EnterAsync(DungeonEntryContext context, CancellationToken ct);
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset at, CancellationToken ct);
    ValueTask<IReadOnlyList<ThreeKingdomsRemainingEntries>> ReadRemainingAsync(CharacterId character,
        DateTimeOffset at, CancellationToken ct);
    ValueTask<ThreeKingdomsProgress?> ReadProgressAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
}

public sealed record ThreeKingdomsRemainingEntries(int DungeonId, byte Remaining);
public sealed record ThreeKingdomsProgress(byte NormalProgress, uint ClearedMask)
{
    public const int SequenceKey = 108;
}
