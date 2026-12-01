using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World;

public interface IAncientGateGuardianRewardDomainService
{
    ValueTask<IReadOnlyList<RolledDrop>> PrepareAsync(DungeonActorDeathClaim death,
        IReadOnlyDictionary<CharacterId, byte> levels, CancellationToken ct);
}
