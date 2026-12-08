using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>A room departure and the host's exact town audience sampled before the session left.</summary>
public sealed record PublicUpgradeSessionDepartureNotice(PublicUpgradeDeparture Departure,
    IReadOnlyList<SelectedSessionIdentity> TownAudience) : ISessionDepartureNotice;
