using System.Collections.Immutable;
using System.Diagnostics;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Activities;

/// <summary>
/// Reads a session's activities through a set of readers, restricted to its account's current selection, and answers
/// an admission from them; the one place either is written.
/// </summary>
/// <remarks>
/// <para>
/// The full query and admission hold every reader. A judgement that cannot take them, because an owner the full set
/// reads depends on it and the full set would close a loop (spec-005 RQ-008), takes this and only the readers of the
/// kinds its rows name, and asks <see cref="Conflict"/> with them: the reading, the restriction and the table stay
/// the same ones.
/// </para>
/// <para>
/// Only readers whose kinds the caller wants are asked. Several owners enlist in a writable transaction when they are
/// read in one (the participation, both towers, the duel rooms), so an admission asks no owner its row does not name,
/// and none after the row's first conflict.
/// </para>
/// <para>
/// A judgement that holds a character and no session answers through <see cref="ConflictOfCharacter"/> instead, over the
/// same table, readers and order; it is the only admission without the restriction.
/// </para>
/// </remarks>
internal sealed class CharacterActivityReading(ISelectedSessionDomainService sessions, CharacterActivityStore store)
{
    /// <summary>The kinds whose owners already write the activity store; each reader's answer for them is checked against it.</summary>
    /// <remarks>
    /// A migration check, removed together with the readers once the store answers alone: it grows as each owner
    /// starts writing, and until then a disagreement fails the read that found it.
    /// </remarks>
    internal static readonly CharacterActivity Compared =
        CharacterActivity.Dungeon
        | CharacterActivity.IllusionTowerSeat
        | CharacterActivity.BossTowerSeat
        | CharacterActivity.OrdinaryRun
        | CharacterActivity.DuelSeat
        | CharacterActivity.PracticeDuelSeat
        | CharacterActivity.TradeUnaccepted
        | CharacterActivity.TradeAccepted
        | CharacterActivity.StreetAssaultInvitation
        | CharacterActivity.StreetAssaultBattle
        | CharacterActivity.PrivateStall
        | CharacterActivity.ExpertStoreOfSession
        | CharacterActivity.ExpertStoreOfCharacter
        | CharacterActivity.RaidRecruitment;

    /// <summary>Every single kind; a complete set of readers answers each exactly once.</summary>
    internal static readonly CharacterActivity All = Enum.GetValues<CharacterActivity>()
        .Where(kind => kind != CharacterActivity.None && ((int)kind & ((int)kind - 1)) == 0)
        .Aggregate(CharacterActivity.None, (all, kind) => all | kind);

    /// <summary>The readers, checked to answer every kind once and only once.</summary>
    internal static ImmutableArray<ICharacterActivityReader> Complete(IEnumerable<ICharacterActivityReader> readers)
    {
        var complete = readers.ToImmutableArray();
        var answered = CharacterActivity.None;
        foreach (var reader in complete)
        {
            if ((answered & reader.Kinds) != CharacterActivity.None)
                throw new InvalidOperationException($"{reader.GetType().Name} answers {answered & reader.Kinds}, which another reader answers too.");
            answered |= reader.Kinds;
        }
        if (answered != All) throw new InvalidOperationException($"No reader answers {All & ~answered}.");
        return complete;
    }

    /// <summary>The kinds among <paramref name="wanted"/> the session holds, read through <paramref name="readers"/>.</summary>
    internal CharacterActivity Read(SelectedSessionIdentity session, CharacterActivity wanted, ReadOnlySpan<ICharacterActivityReader> readers)
    {
        // Owners keyed by character cannot tell one generation of the character from the next; the session acting is
        // the account's current selection, and an older one holds nothing.
        if (sessions.Find(session.AccountId) != session) return CharacterActivity.None;
        var held = CharacterActivity.None;
        foreach (var reader in readers)
            if ((reader.Kinds & wanted) != CharacterActivity.None)
                held |= Checked(reader, session, reader.Read(session), static (store, session, kinds) => store.Read(session, kinds));
        return held & wanted;
    }

    /// <summary>The first kind of <paramref name="action"/>'s row the session holds, read through <paramref name="readers"/>; null when none.</summary>
    /// <exception cref="InvalidOperationException">
    /// The row names a kind none of <paramref name="readers"/> answers, or two of them answer the same kind.
    /// </exception>
    internal CharacterActivity? Conflict(ActivityAdmission action, SelectedSessionIdentity session,
        params ReadOnlySpan<ICharacterActivityReader> readers)
    {
        var row = RowFor(action, readers);
        if (sessions.Find(session.AccountId) != session) return null;
        return FirstConflict(row, readers, session, static (reader, session) => reader.Read(session),
            static (store, session, kinds) => store.Read(session, kinds));
    }

    /// <summary>
    /// The first kind of <paramref name="action"/>'s row the character holds, read by character through
    /// <paramref name="readers"/>; null when none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// For a judgement that names its members by character alone (spec-005 category d): a dungeon entry's members, an
    /// ordinary entry's reservation, an item use's place, a run kind engine's entry. It has no session to name, and the
    /// judgements this replaces asked their owners by character whether or not the character had a current selection,
    /// so nothing here restricts to one: a character whose session is gone while its occupancy stays is still refused.
    /// Restricting it would let that character through, and picking the account's current selection to ask about
    /// would add nothing, since every kind this can read is keyed by character already.
    /// </para>
    /// <para>
    /// Kept apart from <see cref="Conflict"/> so that the restriction stays the only answer wherever a session is the
    /// key, and so that a row naming a kind keyed by session cannot be answered without one.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// One of <paramref name="readers"/> does not read by character, the row names a kind none of them answers, or two of
    /// them answer the same kind.
    /// </exception>
    internal CharacterActivity? ConflictOfCharacter(ActivityAdmission action, CharacterId character,
        params ReadOnlySpan<ICharacterActivityReader> readers)
    {
        foreach (var reader in readers)
            if (reader is not ICharacterKeyedActivityReader)
                throw new InvalidOperationException($"{reader.GetType().Name} does not read by character, so {action} cannot be answered for a character alone.");
        var row = RowFor(action, readers);
        return FirstConflict(row, readers, character, static (reader, character) => ((ICharacterKeyedActivityReader)reader).Read(character),
            static (store, character, kinds) => store.ReadCharacter(character, kinds));
    }

    /// <summary>The row of <paramref name="action"/>, once <paramref name="readers"/> are checked to answer it.</summary>
    private static ActivityAdmissionTable.Row RowFor(ActivityAdmission action, ReadOnlySpan<ICharacterActivityReader> readers)
    {
        var row = ActivityAdmissionTable.RowOf(action);
        var unread = row.Kinds;
        var answered = CharacterActivity.None;
        foreach (var reader in readers)
        {
            // A kind is asked of the first reader that answers it, so a second one would be ignored in silence, and
            // which one answers would depend on the order the caller hands them in.
            if ((answered & reader.Kinds) != CharacterActivity.None)
                throw new InvalidOperationException($"{reader.GetType().Name} answers {answered & reader.Kinds}, which another reader handed in answers too.");
            answered |= reader.Kinds;
            unread &= ~reader.Kinds;
        }
        // A narrow caller missing a reader would answer "no conflict" for the kind it cannot see.
        if (unread != CharacterActivity.None)
            throw new InvalidOperationException($"{action} conflicts with {unread}, which none of the readers handed in answers.");
        return row;
    }

    /// <summary>The row's first conflict, each reader read with <paramref name="key"/> through <paramref name="read"/>.</summary>
    private CharacterActivity? FirstConflict<TKey>(ActivityAdmissionTable.Row row, ReadOnlySpan<ICharacterActivityReader> readers,
        TKey key, Func<ICharacterActivityReader, TKey, CharacterActivity> read,
        Func<CharacterActivityStore, TKey, CharacterActivity, CharacterActivity> stored)
    {
        // In the row's order, each owner asked once and none after the first conflict: the judgements this replaces
        // stopped at their first hit, and an owner read inside a writable transaction may enlist in it. The answer is
        // the row's first conflict either way.
        var asked = CharacterActivity.None;
        var held = CharacterActivity.None;
        foreach (var kind in row.Conflicts)
        {
            if ((asked & kind) == CharacterActivity.None)
            {
                var reader = ReaderOf(kind, readers);
                held |= Checked(reader, key, read(reader, key), stored) & reader.Kinds;
                asked |= reader.Kinds;
            }
            if ((held & kind) != CharacterActivity.None) return kind;
        }
        return null;
    }

    /// <summary><paramref name="answered"/>, once its <see cref="Compared"/> kinds are checked against the store.</summary>
    private CharacterActivity Checked<TKey>(ICharacterActivityReader reader, TKey key, CharacterActivity answered,
        Func<CharacterActivityStore, TKey, CharacterActivity, CharacterActivity> stored)
    {
        var compared = reader.Kinds & Compared;
        if (compared != CharacterActivity.None) Agree(reader, key, compared, answered, stored(store, key, compared));
        return answered;
    }

    /// <summary>Fails when the reader and the store answer <paramref name="compared"/> differently for <paramref name="key"/>.</summary>
    /// <exception cref="InvalidOperationException">They disagree on some kind of <paramref name="compared"/>.</exception>
    internal static void Agree<TKey>(ICharacterActivityReader reader, TKey key, CharacterActivity compared,
        CharacterActivity answered, CharacterActivity stored)
    {
        if ((answered & compared) == (stored & compared)) return;
        throw new InvalidOperationException(
            $"Activity store disagrees with {reader.GetType().Name} on {compared} for {key}: the reader answers {answered & compared}, " +
            $"the store {stored & compared}.");
    }

    private static ICharacterActivityReader ReaderOf(CharacterActivity kind, ReadOnlySpan<ICharacterActivityReader> readers)
    {
        foreach (var reader in readers)
            if ((reader.Kinds & kind) != CharacterActivity.None)
                return reader;
        throw new UnreachableException($"No reader answers {kind}.");
    }
}

/// <summary>Every kind, through every reader.</summary>
internal sealed class CharacterActivityQuery(CharacterActivityReading reading, IEnumerable<ICharacterActivityReader> readers)
    : ICharacterActivityQuery
{
    private readonly ImmutableArray<ICharacterActivityReader> complete = CharacterActivityReading.Complete(readers);

    public CharacterActivity Of(SelectedSessionIdentity session) => reading.Read(session, CharacterActivityReading.All, complete.AsSpan());
}

/// <summary>The admission table over every reader.</summary>
/// <remarks>
/// Answers through the row's readers alone rather than the whole query: the table looks at nothing else, so the answer
/// is the same, and no owner the row does not name is asked (see <see cref="CharacterActivityReading"/>).
/// </remarks>
internal sealed class CharacterActivityAdmission(CharacterActivityReading reading, IEnumerable<ICharacterActivityReader> readers)
    : ICharacterActivityAdmission
{
    private readonly ImmutableArray<ICharacterActivityReader> complete = CharacterActivityReading.Complete(readers);

    public CharacterActivity? Conflict(ActivityAdmission action, SelectedSessionIdentity session) =>
        reading.Conflict(action, session, complete.AsSpan());
}
