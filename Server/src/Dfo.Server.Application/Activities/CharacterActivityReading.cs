using System.Collections.Immutable;
using System.Diagnostics;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Sessions;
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
/// </remarks>
internal sealed class CharacterActivityReading(ISelectedSessionDomainService sessions)
{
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
                held |= reader.Read(session);
        return held & wanted;
    }

    /// <summary>The first kind of <paramref name="action"/>'s row the session holds, read through <paramref name="readers"/>; null when none.</summary>
    /// <exception cref="InvalidOperationException">
    /// The row names a kind none of <paramref name="readers"/> answers, or two of them answer the same kind.
    /// </exception>
    internal CharacterActivity? Conflict(ActivityAdmission action, SelectedSessionIdentity session,
        params ReadOnlySpan<ICharacterActivityReader> readers)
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
        if (sessions.Find(session.AccountId) != session) return null;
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
                held |= reader.Read(session) & reader.Kinds;
                asked |= reader.Kinds;
            }
            if ((held & kind) != CharacterActivity.None) return kind;
        }
        return null;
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
