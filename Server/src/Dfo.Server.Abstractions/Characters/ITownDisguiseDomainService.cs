using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

/// <summary>Temporary town appearance owned by the exact online character session.</summary>
public interface ITownDisguiseDomainService
{
    bool CanStart(SelectedSessionIdentity session);
    void StartTownDisguise(SelectedSessionIdentity session, TownDisguiseAppearance appearance, DateTimeOffset expiresAt);
    TownDisguiseAppearance? ActiveDisguiseOf(SelectedSessionIdentity session, DateTimeOffset at);
    bool ClearTownDisguise(SelectedSessionIdentity session);
    IReadOnlyList<SelectedSessionIdentity> ExpireTownDisguises(DateTimeOffset at);
}
