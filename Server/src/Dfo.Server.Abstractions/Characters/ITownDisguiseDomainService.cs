using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

/// <summary>Temporary NPC appearance owned by the exact online character session.</summary>
public interface ITownDisguiseDomainService
{
    bool CanStart(SelectedSessionIdentity session);
    void StartTownDisguise(SelectedSessionIdentity session, int npcId, DateTimeOffset expiresAt);
    int? ActiveNpcOf(SelectedSessionIdentity session, DateTimeOffset at);
    bool ClearTownDisguise(SelectedSessionIdentity session);
    IReadOnlyList<SelectedSessionIdentity> ExpireTownDisguises(DateTimeOffset at);
}
