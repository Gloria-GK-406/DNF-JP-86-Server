using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>The encounter and reward selected for one ordinary dungeon run.</summary>
public sealed record CaptureAntoniePlan(MazeCell Cell, int MonsterCode, byte RewardRow, int RewardItemId, int RewardCount,
    DateTimeOffset? Deadline);

public readonly record struct CaptureAntonieResult(bool Captured, bool Succeeded, byte RewardRow);

public interface ICaptureAntonieDomainService
{
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset at, CancellationToken ct);

    ValueTask<DungeonLayout> PrepareAsync(DungeonLayout layout, IReadOnlyList<DungeonRunParticipant> participants,
        DateTimeOffset startedAt, CancellationToken ct);

    ValueTask<CaptureAntonieResult?> SettleAsync(DungeonRunState run, CharacterId recipient, DateTimeOffset now,
        CancellationToken ct);
}
