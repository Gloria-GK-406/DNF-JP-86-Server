using System.Numerics;
using System.Runtime.CompilerServices;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Activities;

/// <summary>Which kinds an entry is keyed by character, and which by its holding session.</summary>
/// <remarks>Each kind is keyed as its owner keys it; an expert store is both, one kind for each key.</remarks>
internal static class CharacterActivityKeys
{
    /// <summary>Kinds keyed by character; an entry records the session holding it, or none.</summary>
    internal const CharacterActivity ByCharacter =
        CharacterActivity.Dungeon
        | CharacterActivity.IllusionTowerSeat
        | CharacterActivity.BossTowerSeat
        | CharacterActivity.OrdinaryRun
        | CharacterActivity.DuelSeat
        | CharacterActivity.PracticeDuelSeat
        | CharacterActivity.PrivateStall
        | CharacterActivity.ExpertStoreOfCharacter;

    /// <summary>Kinds keyed by the exact session holding them.</summary>
    internal static readonly CharacterActivity BySession = CharacterActivityReading.All & ~ByCharacter;
}

/// <summary>How a write to <see cref="CharacterActivityStore"/> takes effect.</summary>
internal enum ActivityWrite
{
    /// <summary>With the caller's writable transaction: seen inside it at once, by everyone once it commits, never if it rolls back.</summary>
    Staged,

    /// <summary>Seen by everyone at once, whatever transaction is open.</summary>
    Immediate,
}

/// <summary>What each online session is doing, held as entries the owners of the activities write.</summary>
/// <remarks>
/// <para>
/// A kind keyed by character holds one entry per character and records the session holding it, which may be none;
/// a kind keyed by session holds the exact sessions that hold it. An owner writes in the way its own state moves: a
/// state that rolls back with its transaction is staged, one changed directly or on commit is immediate.
/// </para>
/// <para>
/// A staged write joins the writable transaction as one participant whose commit cannot fail; the transaction's
/// staged entries are found again through it, so a read never enlists. A read inside that transaction sees them over
/// what has taken effect.
/// </para>
/// <para>
/// An entry held by a session counts only while that precise selection is current. This also keeps a retained
/// room or run from putting an ended holder back when it updates its members. A private stall additionally
/// requires its holder to be in the world.
/// </para>
/// </remarks>
internal sealed class CharacterActivityStore(IDomainTransactionAccessor transactions, ISelectedSessionDomainService sessions)
{
    private static readonly int Width = 32 - BitOperations.LeadingZeroCount((uint)CharacterActivityReading.All);

    private readonly object gate = new();
    private readonly Dictionary<CharacterId, SelectedSessionIdentity?>[] characters = Slots<Dictionary<CharacterId, SelectedSessionIdentity?>>(CharacterActivityKeys.ByCharacter);
    private readonly HashSet<SelectedSessionIdentity>[] holders = Slots<HashSet<SelectedSessionIdentity>>(CharacterActivityKeys.BySession);
    private readonly ConditionalWeakTable<IDomainTransaction, Changes> staged = [];

    /// <summary>Records that <paramref name="character"/> holds <paramref name="kinds"/>, under <paramref name="holder"/>.</summary>
    /// <param name="holder">The session holding the entry; when null, the character's current selection, if any.</param>
    /// <exception cref="ArgumentException"><paramref name="kinds"/> is empty or names a kind keyed by session.</exception>
    /// <exception cref="InvalidOperationException">A staged write without a writable transaction.</exception>
    internal void Hold(CharacterActivity kinds, CharacterId character, SelectedSessionIdentity? holder, ActivityWrite write)
    {
        GameplayWriteAssertion.Writing(nameof(CharacterActivityStore) + "." + nameof(Hold));
        Demand(kinds, CharacterActivityKeys.ByCharacter);
        holder ??= sessions.FindByCharacter(character);
        if (IsCurrent(holder)) WriteCharacter(kinds, character, new(true, holder), write);
    }

    /// <summary>Removes <paramref name="character"/>'s entries of <paramref name="kinds"/>, whoever holds them.</summary>
    /// <exception cref="ArgumentException"><paramref name="kinds"/> is empty or names a kind keyed by session.</exception>
    /// <exception cref="InvalidOperationException">A staged write without a writable transaction.</exception>
    internal void Drop(CharacterActivity kinds, CharacterId character, ActivityWrite write)
    {
        GameplayWriteAssertion.Writing(nameof(CharacterActivityStore) + "." + nameof(Drop));
        Demand(kinds, CharacterActivityKeys.ByCharacter);
        WriteCharacter(kinds, character, CharacterEntry.Absent, write);
    }

    /// <summary>Records that exactly <paramref name="holder"/> holds <paramref name="kinds"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="kinds"/> is empty or names a kind keyed by character.</exception>
    /// <exception cref="InvalidOperationException">A staged write without a writable transaction.</exception>
    internal void Hold(CharacterActivity kinds, SelectedSessionIdentity holder, ActivityWrite write)
    {
        GameplayWriteAssertion.Writing(nameof(CharacterActivityStore) + "." + nameof(Hold));
        ArgumentNullException.ThrowIfNull(holder);
        Demand(kinds, CharacterActivityKeys.BySession);
        if (IsCurrent(holder)) WriteSession(kinds, holder, true, write);
    }

    /// <summary>Removes exactly <paramref name="holder"/>'s entries of <paramref name="kinds"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="kinds"/> is empty or names a kind keyed by character.</exception>
    /// <exception cref="InvalidOperationException">A staged write without a writable transaction.</exception>
    internal void Drop(CharacterActivity kinds, SelectedSessionIdentity holder, ActivityWrite write)
    {
        GameplayWriteAssertion.Writing(nameof(CharacterActivityStore) + "." + nameof(Drop));
        ArgumentNullException.ThrowIfNull(holder);
        Demand(kinds, CharacterActivityKeys.BySession);
        WriteSession(kinds, holder, false, write);
    }

    /// <summary>Removes, at once, every entry <paramref name="holder"/> holds, of every kind.</summary>
    /// <remarks>
    /// The end of a departure, which runs in no transaction, so staged entries are left to their own transactions.
    /// Entries held by other sessions and entries held by no session stay for their owners to remove.
    /// </remarks>
    internal void EndSession(SelectedSessionIdentity holder)
    {
        GameplayWriteAssertion.Writing(nameof(CharacterActivityStore) + "." + nameof(EndSession));
        ArgumentNullException.ThrowIfNull(holder);
        lock (gate)
        {
            foreach (var held in holders) held?.Remove(holder);
            foreach (var entries in characters)
            {
                if (entries is null) continue;
                foreach (var (character, entry) in entries)
                    if (entry == holder) entries.Remove(character);
            }
        }
    }

    /// <summary>Answers session-keyed entries for this selection and character-keyed entries for its character.</summary>
    internal CharacterActivity Read(SelectedSessionIdentity session, CharacterActivity wanted)
    {
        ArgumentNullException.ThrowIfNull(session);
        var changes = Staging();
        var exact = (wanted & CharacterActivityKeys.BySession) != CharacterActivity.None && IsCurrent(session);
        CharacterActivity held;
        SelectedSessionIdentity? stall;
        lock (gate)
        {
            (held, stall) = ReadCharacterEntries(session.CharacterId, wanted & CharacterActivityKeys.ByCharacter, changes);
            if (exact)
            {
                foreach (var kind in Kinds(wanted & CharacterActivityKeys.BySession))
                    if (changes?.FindSession(kind, session) ?? holders[Index(kind)].Contains(session))
                        held |= kind;
            }
        }
        return held | Stall(wanted, stall);
    }

    /// <summary>Answers character-keyed entries, including those with no session holder.</summary>
    /// <exception cref="ArgumentException"><paramref name="wanted"/> names a kind keyed by session, which a character cannot answer.</exception>
    internal CharacterActivity ReadCharacter(CharacterId character, CharacterActivity wanted)
    {
        if ((wanted & CharacterActivityKeys.BySession) != CharacterActivity.None)
            throw new ArgumentException($"{wanted & CharacterActivityKeys.BySession} is keyed by session and cannot be read for a character.", nameof(wanted));
        var changes = Staging();
        CharacterActivity held;
        SelectedSessionIdentity? stall;
        lock (gate)
            (held, stall) = ReadCharacterEntries(character, wanted, changes);
        return held | Stall(wanted, stall);
    }

    private (CharacterActivity Held, SelectedSessionIdentity? Stall) ReadCharacterEntries(
        CharacterId character, CharacterActivity wanted, Changes? changes)
    {
        var held = CharacterActivity.None;
        SelectedSessionIdentity? stall = null;
        foreach (var kind in Kinds(wanted))
        {
            if (FindCharacter(changes, kind, character) is not { Held: true } entry)
                continue;
            if (kind == CharacterActivity.PrivateStall) stall = entry.Holder;
            else held |= kind;
        }
        return (held, stall);
    }

    private bool IsCurrent(SelectedSessionIdentity? holder) =>
        holder is null || sessions.Find(holder.AccountId) == holder;

    /// <summary>A stall counts only while the session that holds it is in the world; asked outside the store's lock.</summary>
    private CharacterActivity Stall(CharacterActivity wanted, SelectedSessionIdentity? holder) =>
        (wanted & CharacterActivity.PrivateStall) != CharacterActivity.None && holder is not null && sessions.IsInWorld(holder)
            ? CharacterActivity.PrivateStall
            : CharacterActivity.None;

    private CharacterEntry? FindCharacter(Changes? changes, CharacterActivity kind, CharacterId character)
    {
        if (changes?.FindCharacter(kind, character) is { } change && IsCurrent(change.Holder))
            return change;
        return characters[Index(kind)].TryGetValue(character, out var holder) && IsCurrent(holder)
            ? new CharacterEntry(true, holder)
            : null;
    }

    /// <summary>This transaction's staged entries; never enlists.</summary>
    private Changes? Staging() =>
        transactions.Current is { IsReadOnly: false } transaction && staged.TryGetValue(transaction, out var changes) ? changes : null;

    private void WriteCharacter(CharacterActivity kinds, CharacterId character, CharacterEntry entry, ActivityWrite write)
    {
        if (Writable(write) is { } changes)
        {
            foreach (var kind in Kinds(kinds)) changes.SetCharacter(kind, character, entry);
            return;
        }
        lock (gate) ApplyCharacter(kinds, character, entry);
    }

    private void WriteSession(CharacterActivity kinds, SelectedSessionIdentity holder, bool held, ActivityWrite write)
    {
        if (Writable(write) is { } changes)
        {
            foreach (var kind in Kinds(kinds)) changes.SetSession(kind, holder, held);
            return;
        }
        lock (gate) ApplySession(kinds, holder, held);
    }

    /// <summary>The transaction's staged entries for a staged write, enlisting on the first; null for an immediate one.</summary>
    private Changes? Writable(ActivityWrite write)
    {
        switch (write)
        {
            case ActivityWrite.Immediate:
                return null;
            case ActivityWrite.Staged:
                var transaction = transactions.Current is { IsReadOnly: false } open
                    ? open
                    : throw new InvalidOperationException("A staged activity write requires a writable transaction.");
                var changes = transaction.Enlist(this, () => new Changes(this));
                staged.AddOrUpdate(transaction, changes);
                return changes;
            default:
                throw new ArgumentOutOfRangeException(nameof(write), write, null);
        }
    }

    private void ApplyCharacter(CharacterActivity kinds, CharacterId character, CharacterEntry entry)
    {
        foreach (var kind in Kinds(kinds))
        {
            if (entry.Held) characters[Index(kind)][character] = entry.Holder;
            else characters[Index(kind)].Remove(character);
        }
    }

    private void ApplySession(CharacterActivity kinds, SelectedSessionIdentity holder, bool held)
    {
        foreach (var kind in Kinds(kinds))
        {
            if (held) holders[Index(kind)].Add(holder);
            else holders[Index(kind)].Remove(holder);
        }
    }

    /// <summary>Refuses kinds that are empty, unknown or not all keyed alike.</summary>
    private static void Demand(CharacterActivity kinds, CharacterActivity keying)
    {
        if (kinds == CharacterActivity.None)
            throw new ArgumentException("An activity write names at least one kind.", nameof(kinds));
        if ((kinds & ~keying) != CharacterActivity.None)
            throw new ArgumentException($"{kinds & ~keying} is not keyed like {kinds & keying}; one write takes kinds of one key.", nameof(kinds));
    }

    private static IEnumerable<CharacterActivity> Kinds(CharacterActivity kinds)
    {
        for (var rest = (uint)kinds; rest != 0; rest &= rest - 1)
            yield return (CharacterActivity)(1u << BitOperations.TrailingZeroCount(rest));
    }

    private static int Index(CharacterActivity kind) => BitOperations.TrailingZeroCount((uint)kind);

    private static T[] Slots<T>(CharacterActivity kinds) where T : class, new()
    {
        var slots = new T[Width];
        foreach (var kind in Kinds(kinds)) slots[Index(kind)] = new();
        return slots;
    }

    /// <summary>Whether a character's entry is held, and by which session.</summary>
    private readonly record struct CharacterEntry(bool Held, SelectedSessionIdentity? Holder)
    {
        public static CharacterEntry Absent => new(false, null);
    }

    /// <summary>One transaction's staged entries: the last value written for each kind and key.</summary>
    private sealed class Changes(CharacterActivityStore owner) : ITransactionParticipant
    {
        private readonly Dictionary<(CharacterActivity Kind, CharacterId Character), CharacterEntry> characters = [];
        private readonly Dictionary<(CharacterActivity Kind, SelectedSessionIdentity Holder), bool> holders = [];

        public bool CommitCanFail => false;

        public CharacterEntry? FindCharacter(CharacterActivity kind, CharacterId character) =>
            characters.TryGetValue((kind, character), out var entry) ? entry : null;

        public bool? FindSession(CharacterActivity kind, SelectedSessionIdentity holder) =>
            holders.TryGetValue((kind, holder), out var held) ? held : null;

        public void SetCharacter(CharacterActivity kind, CharacterId character, CharacterEntry entry) => characters[(kind, character)] = entry;

        public void SetSession(CharacterActivity kind, SelectedSessionIdentity holder, bool held) => holders[(kind, holder)] = held;

        public ValueTask PrepareAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask CommitAsync(CancellationToken cancellationToken)
        {
            lock (owner.gate)
            {
                foreach (var ((kind, character), entry) in characters)
                    if (owner.IsCurrent(entry.Holder))
                        owner.ApplyCharacter(kind, character, entry);
                foreach (var ((kind, holder), held) in holders)
                    if (!held || owner.IsCurrent(holder))
                        owner.ApplySession(kind, holder, held);
            }
            return ValueTask.CompletedTask;
        }

        public ValueTask RollbackAsync(CancellationToken cancellationToken)
        {
            characters.Clear();
            holders.Clear();
            return ValueTask.CompletedTask;
        }
    }
}
