namespace Dfo.Server.Abstractions.Content;

public sealed record AvatarDisjointRewardPools(
    IReadOnlyList<int> Splendid, IReadOnlyList<int> Brilliant, IReadOnlyList<int> Platinum);

public sealed record AvatarDisjointTemplate(int Grade, bool Timed, bool ProhibitsDisjoint);

public interface IAvatarDisjointDefinitionSource
{
    ValueTask<AvatarDisjointTemplate?> GetAvatarAsync(int itemId, CancellationToken ct);
    AvatarDisjointRewardPools? RewardPools();
}
