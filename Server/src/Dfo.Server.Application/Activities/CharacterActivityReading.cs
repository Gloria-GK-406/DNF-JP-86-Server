using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Activities;

/// <summary>
/// Reads a session's activities from the activity store, restricted to its account's current selection, and answers
/// an admission from them; the one place either is written.
/// </summary>
/// <remarks>
/// <para>
/// The store is the only answer: the owners of the activities write it as their own state moves, and nothing here asks
/// an owner. A store read has no side effect, so an admission reads its row's kinds at once and picks the first held
/// in the row's order.
/// </para>
/// <para>
/// A judgement that holds a character and no session answers through <see cref="ConflictOfCharacter"/> instead, over
/// the same table and order; it is the only admission without the restriction.
/// </para>
/// </remarks>
internal sealed class CharacterActivityReading(ISelectedSessionDomainService sessions, CharacterActivityStore store)
{
    /// <summary>Every single kind.</summary>
    internal static readonly CharacterActivity All = Enum.GetValues<CharacterActivity>()
        .Where(kind => kind != CharacterActivity.None && ((int)kind & ((int)kind - 1)) == 0)
        .Aggregate(CharacterActivity.None, (all, kind) => all | kind);

    /// <summary>The kinds among <paramref name="wanted"/> the session holds.</summary>
    internal CharacterActivity Read(SelectedSessionIdentity session, CharacterActivity wanted)
    {
        // Entries keyed by character cannot tell one generation of the character from the next; the session acting is
        // the account's current selection, and an older one holds nothing.
        if (sessions.Find(session.AccountId) != session) return CharacterActivity.None;
        return store.Read(session, wanted) & wanted;
    }

    /// <summary>The first kind of <paramref name="action"/>'s row the session holds; null when none.</summary>
    internal CharacterActivity? Conflict(ActivityAdmission action, SelectedSessionIdentity session)
    {
        var row = ActivityAdmissionTable.RowOf(action);
        if (sessions.Find(session.AccountId) != session) return null;
        return row.FirstConflict(store.Read(session, row.Kinds));
    }

    /// <summary>The first kind of <paramref name="action"/>'s row the character holds, whoever holds it; null when none.</summary>
    /// <remarks>
    /// <para>
    /// For a judgement that names its members by character alone: a dungeon entry's members, an ordinary entry's
    /// reservation, an item use's place, a run kind engine's entry. It has no session to name, and the judgements this
    /// replaces asked their owners by character whether or not the character had a current selection, so nothing here
    /// restricts to one: an entry is matched by character whoever holds it. An entry ends with the session holding it,
    /// so after that session leaves only an entry no session holds still refuses the character.
    /// </para>
    /// <para>
    /// Kept apart from <see cref="Conflict"/> so that the restriction stays the only answer wherever a session is the
    /// key, and so that a row naming a kind keyed by session cannot be answered without one.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">The row names a kind keyed by session, which a character alone cannot ask.</exception>
    internal CharacterActivity? ConflictOfCharacter(ActivityAdmission action, CharacterId character)
    {
        var row = ActivityAdmissionTable.RowOf(action);
        if ((row.Kinds & CharacterActivityKeys.BySession) is var bySession and not CharacterActivity.None)
            throw new InvalidOperationException($"{action} conflicts with {bySession}, which is keyed by session, so it cannot be answered for a character alone.");
        return row.FirstConflict(store.ReadCharacter(character, row.Kinds));
    }
}

/// <summary>Every kind the session holds.</summary>
internal sealed class CharacterActivityQuery(CharacterActivityReading reading) : ICharacterActivityQuery
{
    public CharacterActivity Of(SelectedSessionIdentity session) => reading.Read(session, CharacterActivityReading.All);
}

/// <summary>The admission table over the session's activities.</summary>
internal sealed class CharacterActivityAdmission(CharacterActivityReading reading) : ICharacterActivityAdmission
{
    public CharacterActivity? Conflict(ActivityAdmission action, SelectedSessionIdentity session) => reading.Conflict(action, session);
}
