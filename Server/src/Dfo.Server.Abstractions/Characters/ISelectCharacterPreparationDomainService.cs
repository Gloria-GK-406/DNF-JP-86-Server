using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

/// <summary>What a character selection asks of the character before it enters: whether it may, and what it is.</summary>
/// <remarks>
/// Reads only. What an entry writes before its snapshot -- dungeon effects, equipment locks, achievements, titles,
/// daily challenges, expert skills, skill groups -- belongs to the domain of each and is asked for by the selection's
/// entry participants, before <see cref="ReadSnapshotAsync"/> reads what they left.
/// </remarks>
public interface ISelectCharacterPreparationDomainService
{
    ValueTask<ActiveCharacterState> PreflightAsync(
        AccountId accountId, ushort rosterIndex, ChannelEntryIdentity channel,
        CancellationToken cancellationToken);

    /// <summary>Reads the entry snapshot of <paramref name="selected"/>, as it stands after the entry's writes.</summary>
    /// <param name="selected">The character to read from, as the writes before the snapshot left it.</param>
    ValueTask<SelectCharacterResult> ReadSnapshotAsync(
        ActiveCharacterState selected,
        AccountId accountId,
        ChannelEntryIdentity channel,
        CancellationToken cancellationToken);
}

/// <summary>Puts a selected character where its channel says it enters.</summary>
public interface ISelectCharacterSpawnDomainService
{
    /// <summary>
    /// Puts the prepared character at the channel's spawn, and records it where the channel says
    /// positions are kept.
    /// </summary>
    /// <remarks>
    /// Resolving the spawn, writing it onto the character, and storing it are one act, so they
    /// live behind one call. They used to be three steps in the caller, which meant the caller
    /// held the storage seam and could perform two of the three without the third.
    /// </remarks>
    ValueTask<SelectCharacterResult> PlaceAtSpawnAsync(
        SelectedSessionIdentity session,
        SelectCharacterResult prepared,
        CancellationToken cancellationToken);
}

/// <summary>Resolves the entry spawn, using the prepared channel spawn when no override applies.</summary>
public interface ISelectCharacterSpawnOverrideDomainService
{
    ValueTask<EntrySpawnState> ResolveAsync(SelectedSessionIdentity session, SelectCharacterResult prepared,
        CancellationToken cancellationToken);
}

/// <summary>Applies what dungeons left behind for a character, before the character enters.</summary>
public interface IDungeonEffectEntryRecoveryDomainService
{
    /// <summary>Recovers every persistent dungeon effect waiting for <paramref name="character"/>.</summary>
    /// <returns>The character read again when a recovered effect changed it; null when nothing did.</returns>
    /// <exception cref="InvalidDataException">An effect was neither carried out nor dead-lettered.</exception>
    ValueTask<ActiveCharacterState?> RecoverAsync(
        AccountId accountId, ActiveCharacterState character, CancellationToken cancellationToken);
}

/// <summary>Brings an entering character's skills back within what its expired contracts allow.</summary>
public interface IExpertSkillEntryReconciliationDomainService
{
    /// <summary>
    /// Reads the character's learned skills and the skill rules for its job, growth and level, and lowers or removes
    /// what an expired over-skill contract no longer covers.
    /// </summary>
    /// <returns>Whether a skill changed.</returns>
    ValueTask<bool> ReconcileAsync(
        AccountId accountId, ActiveCharacterState character, CancellationToken cancellationToken);
}

/// <summary>Seeds the skill pages of the skill group a character enters a channel with, the first time it does.</summary>
public interface ICharacterSkillGroupEntryDomainService
{
    /// <summary>
    /// For a channel whose skill group is not PvE, seeds that group's pages if they were never seeded; the entry
    /// snapshot then reads them for the same group.
    /// </summary>
    ValueTask InitializeAsync(
        AccountId accountId, ActiveCharacterState character, ChannelEntryIdentity channel,
        CancellationToken cancellationToken);
}
