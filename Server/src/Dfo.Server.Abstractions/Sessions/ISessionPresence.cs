using System.Diagnostics.CodeAnalysis;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Sessions;

/// <summary>Generation-safe answers about which session each account currently has selected.</summary>
/// <remarks>
/// One record per account, held with the online users it belongs to: selecting, entering the
/// world, fencing and releasing are transitions of that record, and every question here is
/// answered from it in one moment.
/// </remarks>
public interface ISelectedSessionDomainService
{
    SelectedSessionIdentity? Select(SelectedSessionIdentity session);

    /// <summary>
    /// Publishes exactly this selection into the world, binding its character to the online user
    /// that selected it.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The session is not the current selection, or no online user with its account, connection
    /// and generation is registered.
    /// </exception>
    void EnterWorld(SelectedSessionIdentity session);

    /// <summary>
    /// Marks exactly this session as having an unknown settlement outcome. False when it is not
    /// the current selection.
    /// </summary>
    bool Fence(SelectedSessionIdentity session);

    /// <summary>
    /// Releases exactly this session, and answers whether it was still the current one.
    /// </summary>
    /// <remarks>
    /// Exact rather than by account: a session that has already been displaced must not take its
    /// replacement's registration down with it. A session that had entered the world unbinds its
    /// online user as it goes.
    /// </remarks>
    bool ReleaseExact(SelectedSessionIdentity session);

    SelectedSessionIdentity? Find(AccountId accountId);
    SelectedSessionIdentity? FindByCharacter(CharacterId characterId);
    SelectedSessionIdentity? FindByWireUserId(ushort wireUserId);
    SelectedSessionIdentity? FindByConnection(NetworkConnectionId connectionId);

    /// <summary>Where exactly this session stands, or null when it is not the current selection.</summary>
    /// <remarks>
    /// The record survives its connection being revoked until teardown releases it, so this is the
    /// question teardown asks; everyone else asks <see cref="IsSelected"/> or <see cref="IsInWorld"/>.
    /// </remarks>
    SelectedSessionStanding? StandingOf(SelectedSessionIdentity session);

    /// <summary>
    /// Whether exactly this session is still valid: the current selection, at any stage, and its
    /// connection still belongs to it.
    /// </summary>
    bool IsSelected(SelectedSessionIdentity session);

    /// <summary>
    /// Whether exactly this session is valid and has entered the world on its game connection.
    /// </summary>
    bool IsInWorld(SelectedSessionIdentity session);

    /// <summary>Checks exact world presence and reports whether the session has ceased to be the current selection.</summary>
    /// <remarks>The current selection can be absent from the world while it enters or departs.</remarks>
    bool IsInWorld(SelectedSessionIdentity session, out bool missing)
    {
        var inWorld = IsInWorld(session);
        missing = !inWorld && Find(session.AccountId) != session;
        return inWorld;
    }

    /// <summary>The session in the world as this character, if there is one.</summary>
    bool TryGetInWorld(CharacterId characterId, [NotNullWhen(true)] out SelectedSessionIdentity? session);

    /// <summary>The session in the world under this wire user id, if there is one.</summary>
    bool TryGetInWorld(ushort wireUserId, [NotNullWhen(true)] out SelectedSessionIdentity? session);

    /// <summary>The session in the world on this connection, if there is one.</summary>
    bool TryGetInWorld(NetworkConnectionId connectionId, [NotNullWhen(true)] out SelectedSessionIdentity? session);
}

public interface ISelectedSessionSnapshotQuery
{
    IReadOnlyList<SelectedSessionIdentity> Snapshot();
}

public interface IInWorldSessionSnapshotQuery
{
    /// <summary>Current unfenced game sessions published into the world at or before the cutoff.</summary>
    IReadOnlyList<SelectedSessionIdentity> EnteredBy(DateTimeOffset cutoff);
}

/// <summary>
/// Narrow peripheral seam that stores where a character is standing, at the two moments a session
/// has that to store.
/// </summary>
/// <remarks>
/// Entry uses it once placement has resolved a spawn, and only on a channel that keeps a position;
/// teardown uses it for whatever <see cref="Characters.IOnlineCharacterRuntimeDomainService"/> answers
/// for the session being taken down. Neither reads the copy of the position the entry snapshot
/// carries: nothing has corrected that copy since entry, and nothing reads it (<c>AGENTS.md</c>,
/// "角色自己的数，问角色").
/// </remarks>
public interface ISelectedSessionPositionPersistence
{
    /// <summary>
    /// Saves it through the use case that is running, or on its own when none is.
    /// </summary>
    /// <remarks>
    /// A session can end while something else is under way -- selecting a character displaces the
    /// account's previous one, and that one's teardown happens inside the new selection. It joins
    /// that use case rather than settling beside it. Settling beside it would mean a second
    /// connection to the same database while the first is holding a view of it, and once the
    /// repositories on this path reach the database through the use case, the first one can no
    /// longer write: what it is looking at is no longer what is there.
    ///
    /// The cost is that a selection which fails takes the displaced character's last position with
    /// it, leaving the one stored before. That is a small and bounded loss, and the alternative is
    /// a selection that cannot happen at all.
    /// </remarks>
    ValueTask PersistAsync(
        AccountId accountId,
        CharacterId characterId,
        Dfo.Server.Data.Characters.CharacterPositionState position,
        CancellationToken cancellationToken);
}

/// <summary>
/// The server's record of which characters have an expert store standing open.
/// </summary>
/// <remarks>
/// Deliberately separate from presence. A store outlives the moment its owner is standing
/// somewhere, and the legacy runtime keeps it in its own registry keyed by owner; reading
/// it off a presence record would answer "no store" for anyone the presence service has
/// not yet admitted — including, at composition time, the character entering.
/// </remarks>
public interface IExpertStoreDomainService
{
    /// <summary>Whether this character has a store standing open.</summary>
    bool HasOpenStore(CharacterId ownerCharacterId);

    bool HasOpenStore(SelectedSessionIdentity exactOwner);

    ExpertStoreSnapshot? TryOpen(SelectedSessionIdentity owner, TownAreaKey area, ExpertStorePlacement placement);

    ExpertStoreSnapshot? FindOwned(SelectedSessionIdentity owner);

    IReadOnlyList<ExpertStoreSnapshot> In(TownAreaKey area);

    bool Enter(SelectedSessionIdentity visitor, ExpertStoreSnapshot store);

    ExpertStoreVisit? Visiting(SelectedSessionIdentity visitor);

    bool Leave(SelectedSessionIdentity visitor);

    /// <summary>Ends the exact session's visit and closes any store it owns, returning the closed instance and its visitors.</summary>
    ExpertStoreClosure? CloseOwned(SelectedSessionIdentity exactOwner);

    ExpertStoreClosure? StageClose(ExpertStoreSnapshot expected);

    ExpertStoreClosure? StageCloseOwned(SelectedSessionIdentity exactOwner);
}

/// <summary>A character who has signalled they are ready in the duelling lobby.</summary>
public sealed record PvpLobbyParticipant(
    CharacterId CharacterId,
    int ListenerPort,
    SelectedSessionIdentity? Session = null);

/// <summary>
/// The server's record of who is waiting to duel.
/// </summary>
/// <remarks>
/// Like the presence service, this exists for the server's lifetime and always answers.
/// Rooms are kept by <c>IPvpRoomDomainService</c>.
/// </remarks>
public interface IPvpLobbyDomainService
{
    /// <summary>Records a character as ready, replacing any earlier record of them.</summary>
    void MarkReady(PvpLobbyParticipant participant);

    /// <summary>Removes a character's readiness. Returns false when they were not recorded.</summary>
    bool ClearReady(CharacterId characterId);

    bool ClearReadyExact(SelectedSessionIdentity session);

    /// <summary>Everyone else ready on the same listener.</summary>
    IReadOnlyList<PvpLobbyParticipant> ReadyOn(int listenerPort, CharacterId excluding);
}

/// <summary>What the session-adjacent views are being asked about.</summary>
public sealed record SessionAdjacentSubject(
    CharacterId CharacterId,
    AccountId AccountId,
    ChannelEntryIdentity Channel,
    byte TownId,
    byte AreaId);

/// <summary>Projects runtime presence into the views a character's entry carries.</summary>
public interface ISessionAdjacentEntryDomainService
{
    ValueTask<SessionAdjacentEntryState> LoadAsync(
        SessionAdjacentSubject subject,
        CancellationToken cancellationToken);
}
