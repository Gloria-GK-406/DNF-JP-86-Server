using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Relations;

/// <summary>The characters keeping the leaver as a friend, in the world when it left, to be told it went offline.</summary>
/// <param name="Name">Read while the session was still held: it is gone by the time the notice is delivered.</param>
public sealed record FriendDepartureNotice(CharacterId Character, byte[] Name, IReadOnlyList<CharacterId> Observers)
    : ISessionDepartureNotice;

/// <summary>The characters keeping the leaver as a recent party partner, in the world when it left.</summary>
/// <param name="Name">Read while the session was still held, as for <see cref="FriendDepartureNotice"/>.</param>
public sealed record RecentPartnerDepartureNotice(CharacterId Character, byte[] Name, IReadOnlyList<CharacterId> Observers)
    : ISessionDepartureNotice;
