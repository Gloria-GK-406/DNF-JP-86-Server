using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Sessions;

/// <summary>What the leaving session itself is told, on its own connection and as required.</summary>
/// <remarks>
/// Only a departure whose owner is still on that connection to hear it hands one over (a same-connection switch);
/// the connection is named because the session the notice is about is gone by the time it is registered.
/// </remarks>
public sealed record SessionDepartureOwnerNotice(NetworkConnectionId Connection, SelectedSessionCleanupNotice Notice)
    : ISessionDepartureNotice;

/// <summary>The visitors of a store that closed with its owner who are not among the owner's town peers.</summary>
/// <remarks>Town peers hear the close with the owner's town departure; these exact sessions hear it on their own.</remarks>
public sealed record ExpertStoreVisitorDepartureNotice(
    SelectedSessionCleanupNotice Notice, IReadOnlyList<SelectedSessionIdentity> Audience) : ISessionDepartureNotice;
