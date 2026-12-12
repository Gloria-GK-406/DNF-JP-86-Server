using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World.BossTower;

/// <summary>
/// Joins each member's tower settlement inside the settlement transaction, after the tower's own rewards. A failure
/// rolls the whole settlement back, so a participant only adds what must commit together with it.
/// </summary>
public interface IBossTowerCompletionParticipant
{
    ValueTask SettleAsync(AccountId account, CharacterId character, TowerCompletion completion, CancellationToken ct);
}
