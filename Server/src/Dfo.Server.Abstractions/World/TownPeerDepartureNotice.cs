using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

/// <summary>Something the leaver's town peers see go with it: the leaver itself, or the store it had open there.</summary>
/// <remarks>
/// One type for both kinds, because the peers are told of them together, in one announcement per audience; the
/// audience is the exact peer sessions sampled before the leaver's presence was withdrawn, so a replacement of one of
/// them is not told.
/// </remarks>
public sealed record TownPeerDepartureNotice(
    IReadOnlyList<SelectedSessionIdentity> Audience, SelectedSessionCleanupNotice Notice) : ISessionDepartureNotice;
