using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Parties;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

/// <summary>
/// The only holder of process-local dungeon run state: the run directory, its lock, the claim sequence and the
/// end of a run. Each run's own state, claims included, lives on its private <see cref="DungeonRunAggregate"/>.
/// </summary>
/// <remarks>
/// <para>
/// The run services are nested here so that only they reach the aggregates; each is its own class with its own
/// dependencies and registration, and none holds state (<c>DungeonRunServiceStructureTests</c>).
/// </para>
/// <para>
/// A character is in the run of their current party when they entered it, so the answer of <see cref="Find(CharacterId)"/>
/// moves when a run is published or removed and when the character changes party; at each of these the store writes
/// it to the activity store, immediately, as the directory and the party change. Leaving a run's room alone does not
/// move it: a released member still in the party is still in the run.
/// </para>
/// </remarks>
internal sealed partial class DungeonRunStore : IDungeonRunQueryDomainService, IPartyMembershipObserver
{
    private readonly IPartyService parties;
    private readonly IDungeonDeadlineWake deadlines;
    private readonly IDungeonParticipationDomainService participation;
    private readonly IWeaknessDomainService weakness;
    private readonly ICreatureRuntimeDomainService creatures;
    private readonly DungeonSecretShopRuleService secretShopRules;
    private readonly CharacterActivityStore activities;
    private readonly object gate = new();
    // A party holds at most one run. Who is in it is the party's answer, so there is no
    // character-to-run index to keep in step with party changes.
    private readonly Dictionary<PartyKey, DungeonRunAggregate> runsByParty = new();
    private readonly Dictionary<DungeonRunId, DungeonRunAggregate> runsById = new();
    private long nextClaim;
    private readonly Dictionary<CharacterId, int> pendingGiantDragonCards = [];
    private readonly IGiantDragonRuleService giantDragons;

    public DungeonRunStore(IPartyService parties, IPartyMembershipSource membership, IDungeonDeadlineWake deadlines,
        IDungeonParticipationDomainService participation, IWeaknessDomainService weakness, ICreatureRuntimeDomainService creatures,
        DungeonSecretShopRuleService secretShopRules, IGiantDragonRuleService giantDragonRules, CharacterActivityStore activities)
    {
        this.parties = parties;
        this.deadlines = deadlines;
        this.participation = participation;
        this.weakness = weakness;
        this.creatures = creatures;
        this.secretShopRules = secretShopRules;
        this.giantDragons = giantDragonRules;
        this.activities = activities;
        membership.Observe(this);
    }

    public DungeonRunState? Find(CharacterId characterId)
    {
        lock (this.gate)
        {
            return this.RunOf(characterId)?.ViewFor(characterId);
        }
    }

    public DungeonRunState? Find(DungeonRunId runId)
    {
        lock (this.gate)
        {
            if (!this.runsById.TryGetValue(runId, out var aggregate))
                return null;

            var active = aggregate.Participants
                .OrderBy(participant => participant.Slot)
                .FirstOrDefault();
            return active is null ? null : aggregate.ViewFor(active.CharacterId);
        }
    }

    private long NextClaim() => Interlocked.Increment(ref this.nextClaim);

    /// <summary>The run character lookups reach: the one bound to the character's current party.</summary>
    private DungeonRunAggregate? RunOf(CharacterId characterId) =>
        this.runsByParty.TryGetValue(parties.KeyOf(characterId), out var aggregate)
            && aggregate.IsMember(characterId)
                ? aggregate
                : null;

    /// <summary>The claims of a run still in the directory; a removed run honours none.</summary>
    private RunClaims? ClaimsOf(DungeonRunId runId) =>
        this.runsById.TryGetValue(runId, out var aggregate) ? aggregate.Claims : null;

    private void Publish(DungeonRunAggregate aggregate)
    {
        this.runsById.Add(aggregate.RunId, aggregate);
        this.runsByParty.Add(aggregate.PartyKey, aggregate);
        // The party's members who entered now find it, and nobody else does.
        foreach (var member in aggregate.Participants)
            this.activities.Hold(CharacterActivity.OrdinaryRun, member.CharacterId, null, ActivityWrite.Immediate);
    }

    private void Remove(DungeonRunAggregate aggregate)
    {
        this.runsById.Remove(aggregate.RunId);
        if (this.runsByParty.GetValueOrDefault(aggregate.PartyKey) == aggregate)
        {
            // Only those who found this run through the directory lose it; a run already replaced was answering no one.
            var members = aggregate.Participants;
            this.runsByParty.Remove(aggregate.PartyKey);
            foreach (var member in members)
                this.activities.Drop(CharacterActivity.OrdinaryRun, member.CharacterId, ActivityWrite.Immediate);
        }
        deadlines.Wake(DungeonDeadlineKind.RoomMechanism);
        aggregate.Claims.ReleaseOnRemoval();
    }

    /// <summary>Writes the run each moved character now finds through their new party, or that they find none.</summary>
    /// <remarks>
    /// A character's answer depends on their own party alone: the run bound to it, if they entered that run. Moving
    /// party is therefore the only party change that moves it, and only for whoever moved.
    /// </remarks>
    public void Moved(IReadOnlyList<CharacterId> characters)
    {
        GameplayWriteAssertion.Writing(nameof(DungeonRunStore) + "." + nameof(Moved));
        ArgumentNullException.ThrowIfNull(characters);
        lock (this.gate)
        {
            foreach (var characterId in characters)
            {
                if (this.RunOf(characterId) is null)
                    this.activities.Drop(CharacterActivity.OrdinaryRun, characterId, ActivityWrite.Immediate);
                else
                    this.activities.Hold(CharacterActivity.OrdinaryRun, characterId, null, ActivityWrite.Immediate);
            }
        }
    }

    /// <summary>
    /// What leaving does to one character on every path (Spec RQ-008): the occupancy, recovery,
    /// pet-combat and room marks the run holds for them, and their pending settlement and card
    /// reservations. Lifecycle and failure weakness belong to the paths that record them.
    /// </summary>
    /// <remarks>
    /// The character's progress stays: a clear-card commit prepared before they left still
    /// completes against it. It is only marked released, so the departure happens once.
    /// </remarks>
    private CharacterId Release(DungeonRunAggregate aggregate, CharacterId characterId)
    {
        aggregate.ProgressFor(characterId).Released = true;
        participation.ReleaseCommitted(characterId, new(DungeonParticipationMode.Ordinary, aggregate.RunId.Value));
        weakness.For(characterId).ResumeRecovery();
        creatures.ChangeCombat(characterId, false);
        aggregate.ReadyParticipants.Remove(characterId);
        aggregate.DeadParticipants.Remove(characterId);
        aggregate.EntryRevision++;
        aggregate.Claims.Settlements.Remove(characterId);
        foreach (var key in aggregate.Claims.Cards
                     .Where(entry => entry.Value.CharacterId == characterId
                         && !aggregate.Claims.PreparedCards.Contains(entry.Key))
                     .Select(entry => entry.Key)
                     .ToArray())
        {
            aggregate.Claims.Cards.Remove(key);
        }
        return characterId;
    }

    /// <summary>Releases everyone still holding state in the run, then removes it.</summary>
    private IReadOnlyList<CharacterId> EndRun(DungeonRunAggregate aggregate)
    {
        var departing = aggregate.Unreleased();
        foreach (var characterId in departing)
            _ = this.Release(aggregate, characterId);
        this.Remove(aggregate);
        return departing;
    }

    /// <summary>Opens the clear of the current room, for settlement and for an altar boss room emptied by a dynamic batch.</summary>
    private DungeonClearChange? TryOpenClear(CharacterId characterId, DungeonRunId expectedRunId, long expectedRoomVersion,
        DateTimeOffset at, IReadOnlyDictionary<CharacterId, long>? membershipsAtClear = null)
    {
        lock (this.gate)
        {
            if (this.RunOf(characterId) is not { } aggregate
                || aggregate.RunId != expectedRunId
                || aggregate.RoomVersion != expectedRoomVersion
                || !aggregate.IsMember(characterId)
                || aggregate.Layout.Mode.Kind is DungeonRunKind.LostLand or DungeonRunKind.HalloweenTrain
                || aggregate.Layout.Mode is DungeonRunMode.MoroLaboratory
                    && aggregate.ModeState is not DungeonRunModeState.MoroLaboratory { Won: true }
                || aggregate.Cells[aggregate.CurrentCell].ClearOpen)
            {
                return null;
            }

            var members = aggregate.Participants;
            if (aggregate.SecretShopNpcId is null && aggregate.Layout.Mode is not DungeonRunMode.MoroLaboratory)
            {
                var (npc, pool) = secretShopRules.Choose(aggregate.Layout, aggregate.EntryParticipantCount, Random.Shared.Next);
                if (pool is not null)
                    foreach (var member in members)
                        aggregate.ProgressFor(member.CharacterId).SecretShopItems =
                            DungeonSecretShopRuleService.DrawOffer(npc, pool, Random.Shared.Next).Items;
                aggregate.SecretShopNpcId = npc;
            }

            var cell = aggregate.Cells[aggregate.CurrentCell];
            cell.ClearOpen = true;
            aggregate.ClearedAt = at;
            if (aggregate.Layout.Mode is DungeonRunMode.GiantDragon { ClearCards.Count: > 0 } dragon
                && aggregate.ModeState is null && !aggregate.Layout.IsPractice
                && giantDragons.DrawClearCard(aggregate.Layout.DungeonId, dragon.ClearCards, Random.Shared.Next) is { } card)
            {
                aggregate.ModeState = new DungeonRunModeState.GiantDragon(card);
                foreach (var member in members)
                    pendingGiantDragonCards[member.CharacterId] = card;
            }
            aggregate.ClearParticipants = [.. members.Select(member =>
                new DungeonClearParticipant(member.AccountId, member.CharacterId,
                    membershipsAtClear?.TryGetValue(member.CharacterId, out var membershipId) == true ? membershipId : null))];
            cell.Revision++;
            aggregate.RuntimeRevision++;
            return new DungeonClearChange(
                aggregate.RunId,
                aggregate.RuntimeRevision,
                [.. members
                    .OrderBy(participant => participant.Slot)
                    .Select(participant => participant.CharacterId)]);
        }
    }
}
