using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Execution;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Application.Activities;
using Dfo.Server.Application.Transactions;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Application.World.BossTower;

internal sealed class BossTowerDomainService(
    IBossTowerRuleService rules, ISelectedSessionDomainService sessions,
    ICharacterDomainService characters, ICharacterBusinessInventoryDomainService inventory,
    IMaterialConsumptionRuleService materialRules,
    IDungeonAdmissionDomainService admission, IEventManagementDomainService activities,
    IMonsterDropDomainService monsterDrops, IDropDrawMultiplierDomainService drawMultipliers, IItemDeliveryDomainService delivery, IQuestProgressDomainService quests,
    IDungeonRunQueryDomainService ordinary, DomainTransactionScope scope, TimeProvider clock,
    IBossTowerRewardDomainService rewards,
    IEventService events, IDungeonParticipationDomainService participation,
    ILogger<BossTowerDomainService> logger, IDungeonRunEntryDomainService ordinaryEntries,
    ICharacterActivityAdmission activityAdmission, CharacterActivityStore activityStore)
    : IBossTowerDomainService
{
    private readonly object sync = new();
    private readonly CharacterActivityStore activityStore = activityStore;
    private readonly Dictionary<Guid, BossTowerRun> runs = [];
    private readonly Dictionary<CharacterId, Guid> membership = [];
    private readonly Dictionary<Guid, Changes> reservations = [];
    private bool ValidSession(SelectedSessionIdentity session) => sessions.IsInWorld(session);
    private bool InOrdinary(CharacterId id) => ordinary.Find(id) is not null;

    private Changes Pending => scope.Current!.Enlist(this, () => new Changes(this));
    private BossTowerRun? Lookup(CharacterId id)
    {
        if (scope.Current is { IsReadOnly: false }) return Pending.Find(id);
        lock (sync) return membership.TryGetValue(id, out var runId) ? runs[runId] : null;
    }
    public BossTowerSnapshot? Find(SelectedSessionIdentity session)
    {
        var run = Lookup(session.CharacterId);
        if (run is not null && scope.Current is { IsReadOnly: false })
        { Pending.AuthenticatedSessions.Add(session); Pending.Observe(run); }
        return run is not null && run.Members.Any(x => x.Session == session) ? run.Snapshot() : null;
    }
    public bool IsInTower(CharacterId characterId) => Lookup(characterId) is not null;

    public void QuarantineDeparture(BossTowerSnapshot sampled)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(QuarantineDeparture));
        lock (sync)
        {
            runs.Remove(sampled.RunId);
            reservations.Remove(sampled.RunId);
            var claim = new DungeonParticipationOwner(DungeonParticipationMode.BossTower, sampled.RunId);
            foreach (var member in sampled.Members)
            {
                var character = member.Session.CharacterId;
                if (membership.TryGetValue(character, out var current) && current != sampled.RunId)
                    continue;
                membership.Remove(character);
                participation.ReleaseCommitted(character, claim);
                activityStore.Drop(CharacterActivity.BossTowerSeat, character, ActivityWrite.Immediate);
            }
        }
    }

    // The caller's unit (or the session cleanup's own step) settles this; it is never opened here.
    private ValueTask<T> Execute<T>(Func<ValueTask<T>> action, CancellationToken token)
    {
        if (scope.Current is null) throw new InvalidOperationException("Boss tower changes require the caller's transaction.");
        return action();
    }

    public bool Supports(int dungeonId) => rules.Supports(dungeonId);
    public ValueTask<BossTowerEntryResult> EnterAsync(IReadOnlyList<TowerEntryMember> members,
        SelectedSessionIdentity leader, uint seed, CancellationToken token, byte requestMode = 0, byte difficulty = 0,
        byte practiceMode = 0)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(EnterAsync));
        return Execute(async () =>
    {
        BossTowerEntryResult Refuse(string reason, byte? slot = null, DungeonEntryFailure? failure = null) =>
            new(reason, null, []) { BlockedSlot = slot, Failure = failure };
        if (requestMode != 0 || difficulty != 0 || practiceMode != 0 || members.Count < 1 || members.Count > rules.PartyLimit
            || !members.Any(x => x.Session == leader)
            || members.Select(x => x.Session.AccountId).Distinct().Count() != members.Count
            || members.Select(x => x.Session.CharacterId).Distinct().Count() != members.Count
            || members.Select(x => x.Session.WireUserId).Distinct().Count() != members.Count || members.Any(x => x.Slot > 3)
            || members.Select(x => x.Slot).Distinct().Count() != members.Count) return Refuse("InvalidParty");
        if (!await activities.IsOpenAsync<BossTowerEntranceEvent>(clock.GetUtcNow(), token).ConfigureAwait(false)) return Refuse("ActivityClosed", failure: DungeonEntryFailure.OutsideOpeningHours);
        var definition = await rules.DefinitionAsync(token).ConfigureAwait(false);
        foreach (var candidate in members)
        {
            if (!ValidSession(candidate.Session)) return Refuse("NoSession", candidate.Slot);
            // The tower's own seat stays the tower's; the candidate is in the world, so its session is the one to ask
            // about.
            if (IsInTower(candidate.Session.CharacterId)
                || activityAdmission.Conflict(ActivityAdmission.BossTowerEntry, candidate.Session) is not null)
                return Refuse("AlreadyInDungeon", candidate.Slot);
        }
        var participants = members.Select(x => new DungeonRunParticipant(x.Session.AccountId, x.Session.CharacterId,
            x.Slot, x.Session == leader)).ToImmutableArray();
        var context = new DungeonEntryContext(definition.Admission.DungeonId, DungeonEntryFacts.None, 0, 0, participants);
        var options = new DungeonAdmissionOptions { RequireMinimumLevel = true, ConsumesFatigue = false };
        var decision = await admission.PrepareAsync(context, options, token).ConfigureAwait(false);
        if (decision.Batch is null) return Refuse(decision.Refusal?.Failure.ToString() ?? "AdmissionRefused",
            decision.Refusal?.BlockedSlot, decision.Refusal?.Failure);
        // Prepare the map before charging. Any later failure aborts the shared command transaction.
        var first = await rules.CreateRoomAsync(1, seed, token).ConfigureAwait(false);
        var run = new BossTowerRun
        {
            RunId = Guid.NewGuid(), DungeonId = definition.Admission.DungeonId, LevelCount = definition.Stages.Count,
            Seed = seed, StartedAt = clock.GetUtcNow(),
            Members = members.Select(x => new TowerMember(x.Session, x.Slot, x.Session == leader, false)).ToImmutableArray(),
            Room = null!, ReservedUids = members.Select(x => x.Session.WireUserId).ToImmutableHashSet()
        };
        run.SetRoom(first, 1, clock.GetUtcNow() + rules.LoadingTimeout);
        try
        {
            var consumed = await admission.ConsumeAsync(decision.Batch, token).ConfigureAwait(false);
            if (consumed.Receipt is null) { scope.Current!.RequireRollback(); return Refuse(consumed.Refusal?.Failure.ToString() ?? "PaymentRefused"); }
            if (admission.BeginEntry(consumed.Receipt, participants, context.DungeonId) is { } refused)
            { scope.Current!.RequireRollback(); return Refuse(refused.Failure?.ToString() ?? "EntryRefused"); }
            if (!participation.TryClaim(members.Select(x => x.Session.CharacterId).ToArray(),
                new(DungeonParticipationMode.BossTower, run.RunId))) throw new InvalidOperationException("Tower participation changed during admission.");
            foreach (var member in members) Pending.AuthenticatedSessions.Add(member.Session);
            Pending.Add(run);
            return new BossTowerEntryResult(null, run.Snapshot(), consumed.Receipt.InventoryChanges)
            {
                SpentDragonCards = ordinaryEntries.StageGiantDragonCardExpiry(members.Select(member => member.Session.CharacterId).ToArray()),
            };
        }
        catch { scope.Current!.RequireRollback(); throw; }
    }, token);
    }

    private BossTowerRun? Match(TowerActionContext context, bool leaving = false)
    {
        var run = Lookup(context.Session.CharacterId);
        if (run is null || run.RunId != context.RunId || run.Room.State.Version != context.RoomVersion
            || !run.Members.Any(x => x.Session == context.Session)
            || (!leaving && !sessions.IsInWorld(context.Session))) return null;
        if (!leaving && scope.Current is { IsReadOnly: false }) Pending.AuthenticatedSessions.Add(context.Session);
        return run;
    }
    private ValueTask<BossTowerActionResult> Mutate(TowerActionContext context,
        Func<BossTowerRun, BossTowerActionResult> action, CancellationToken token, bool leaving = false) => Execute(() =>
    {
        var current = Match(context, leaving);
        if (current is null) return ValueTask.FromResult(new BossTowerActionResult(false, null));
        var next = current.Clone();
        var result = action(next);
        if (result.Changed) Pending.Put(current, next);
        return ValueTask.FromResult(result);
    }, token);
    public ValueTask<BossTowerActionResult> LoadAsync(TowerActionContext context, CancellationToken token)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(LoadAsync));
        return Mutate(context, run => run.Load(context.Session), token);
    }
    public ValueTask<BossTowerActionResult> StartAsync(TowerActionContext context, CancellationToken token)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(StartAsync));
        return Mutate(context, run => run.Start(context.Session, clock.GetUtcNow()), token);
    }
    public ValueTask<BossTowerActionResult> KillAsync(TowerActionContext context, ushort actorUid, IEffectFootprintRecorder footprint, CancellationToken token)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(KillAsync));
        return RewardingMutation(context, run => run.Kill(context.Session, actorUid, clock.GetUtcNow()), footprint, token);
    }
    public ValueTask<BossTowerPickupResult> PickupAsync(TowerActionContext context, ushort groundUid, CancellationToken token)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(PickupAsync));
        return Execute(async () =>
    {
        var current = Match(context);
        BossTowerPickupResult Refuse(bool noRoom = false) => new(new(false, current?.Snapshot()), groundUid, noRoom);
        if (current is null || current.Members.Any(x => x.Session == context.Session && x.Dead)
            || current.Room.State.Phase is not (TowerRoomPhase.Fighting or TowerRoomPhase.Cleared)) return Refuse();
        var ground = current.GroundItems.FirstOrDefault(x => x.Uid == groundUid && !x.Claimed
            && (x.Rolled.OwnerCharacterId is null || x.Rolled.OwnerCharacterId == context.Session.CharacterId));
        if (ground is null) return Refuse();
        var next = current.Clone();
        var granted = await GrantDropAsync(context.Session, ground.Rolled, token).ConfigureAwait(false);
        if (!next.ClaimDrop(groundUid)) throw new InvalidOperationException("Tower ground claim changed during pickup.");
        Pending.Put(current, next);
        return new BossTowerPickupResult(next.Result(true) with { InventoryUpdates = granted.Updates, GoldBalance = granted.Gold, QuestProgress = granted.QuestProgress }, groundUid);
    }, token);
    }
    public ValueTask<BossTowerActionResult> NextLevelAsync(TowerActionContext context, byte targetX, byte targetY, CancellationToken token)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(NextLevelAsync));
        return Execute(async () =>
    {
        var current = Match(context);
        if (current is null)
        {
            logger.LogWarning("Boss tower move refused character={CharacterId} run={RunId} roomVersion={RoomVersion} target=({X},{Y}) reason=SessionOrRunMismatch",
                context.Session.CharacterId.Value, context.RunId, context.RoomVersion, targetX, targetY);
            return new BossTowerActionResult(false, null);
        }
        var targetAccepted = rules.IsNextStageTarget(current.Room.State.Level, targetX, targetY);
        if (!targetAccepted || !current.CanAdvance(context.Session))
        {
            var reason = !targetAccepted ? "TargetCoordinateMismatch"
                : current.Completion is not null ? "RunCompleted"
                : current.Room.State.Phase != TowerRoomPhase.Cleared ? "RoomNotCleared" : "NotLeader";
            logger.LogWarning("Boss tower move refused character={CharacterId} run={RunId} roomVersion={RoomVersion} stage={Stage} map={MapId} phase={Phase} target=({X},{Y}) remainingBlocking={RemainingBlocking} deadActors={DeadActors}/{ActorCount} reason={Reason}",
                context.Session.CharacterId.Value, current.RunId, current.Room.State.Version, current.Room.State.Level,
                current.Room.State.MapId, current.Room.State.Phase, targetX, targetY,
                current.Room.State.Actors.Count(x => x.Seed.BlocksClear && !x.Dead),
                current.Room.State.Actors.Count(x => x.Dead), current.Room.State.Actors.Length, reason);
            return current.Result(false);
        }
        var level = current.Room.State.Level + 1;
        var prepared = await rules.CreateRoomAsync(level, unchecked(current.Seed + (uint)level - 1), token).ConfigureAwait(false);
        var next = current.Clone();
        var result = next.NextLevel(prepared, clock.GetUtcNow() + rules.LoadingTimeout);
        Pending.Put(current, next);
        return result;
    }, token);
    }
    public ValueTask<BossTowerActionResult> DieAsync(TowerActionContext context, IEffectFootprintRecorder footprint, CancellationToken token)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(DieAsync));
        return RewardingMutation(context, run => run.Die(context.Session, clock.GetUtcNow()), footprint, token);
    }
    public ValueTask<BossTowerActionResult> LeaveAsync(TowerActionContext context, bool disconnected, IEffectFootprintRecorder footprint, CancellationToken token)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(LeaveAsync));
        return RewardingMutation(context, run => run.Leave(context.Session, disconnected, clock.GetUtcNow()), footprint, token, leaving: true);
    }
    public ValueTask<BossTowerActionResult> SynchronizeLeaderAsync(TowerActionContext context,
        SelectedSessionIdentity leader, CancellationToken token)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(SynchronizeLeaderAsync));
        return Mutate(context, run => run.SynchronizeLeader(leader), token);
    }
    public ValueTask<BossTowerActionResult> SelectResultAsync(TowerActionContext context, byte option, CancellationToken token)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(SelectResultAsync));
        return Execute(async () =>
    {
        if (option > 2 || option == 0 && !await CanRetryAsync(context, token).ConfigureAwait(false)) return new(false, Find(context.Session));
        return await Mutate(context, run => run.SelectReturn(context.Session, option, clock.GetUtcNow(),
            option == 2 ? TimeSpan.Zero : rules.ResultTimeout), token).ConfigureAwait(false);
    }, token);
    }
    public ValueTask<BossTowerActionResult> ReleaseForSelectionAsync(TowerActionContext context, int requestedDungeonId, CancellationToken token)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(ReleaseForSelectionAsync));
        return Execute(async () =>
    {
        var current = Match(context);
        if (current?.Completion is not { Settled: true }
            || !current.Members.Any(member => member.Session == context.Session && member.IsLeader)
            || current.PendingResultChoice is not (0 or 1)
            || current.PendingResultChoice == 0 && requestedDungeonId != current.DungeonId
            || current.PendingResultChoice == 1 && requestedDungeonId != 0) return new(false, current?.Snapshot());
        var next = current.Clone();
        foreach (var member in current.Members)
        {
            if (ValidSession(member.Session)) Pending.AuthenticatedSessions.Add(member.Session);
            participation.Release(member.Session.CharacterId, new(DungeonParticipationMode.BossTower, current.RunId));
            next.Leave(member.Session, false, clock.GetUtcNow());
        }
        Pending.Put(current, next);
        return next.Result(true);
    }, token);
    }
    public bool CanShop(SelectedSessionIdentity session, int npcId, int shopId)
    {
        if (!ValidSession(session) || !rules.CanTrade(npcId, shopId)) return false;
        var run = Lookup(session.CharacterId);
        if (run is not null && scope.Current is { IsReadOnly: false })
        { Pending.AuthenticatedSessions.Add(session); Pending.Observe(run); }
        return run is not null && run.Members.Any(x => x.Session == session && !x.Dead)
            && run.NpcIds.Contains(npcId) && run.Completion is null
            && run.Room.State.Phase is TowerRoomPhase.Fighting or TowerRoomPhase.Cleared;
    }

    public IReadOnlyList<TowerActionContext> FindReturnsDue(DateTimeOffset now)
    {
        lock (sync)
        {
            return runs.Values
                .Where(run => run.ReturnDueAt is { } due && due <= now && run.Completion is { Settled: true }
                    || run.Room.State.Phase == TowerRoomPhase.Loading && run.LoadDueAt <= now && run.Completion is null)
                .Select(run => run.Members.FirstOrDefault(member => member.IsLeader) is { } leader
                    ? new TowerActionContext(leader.Session, run.RunId, run.Room.State.Version)
                    : null)
                .Where(context => context is not null)
                .Cast<TowerActionContext>()
                .ToArray();
        }
    }

    // A read: the settlement projection asks it after the action's unit has committed, and a
    // result choice asks it inside its own unit. It opens nothing either way.
    public async ValueTask<bool> CanRetryAsync(TowerActionContext context, CancellationToken token)
    {
        GameplayWriteAssertion.Writing(nameof(BossTowerDomainService) + "." + nameof(CanRetryAsync));
        var run = Match(context);
        if (run?.Completion is not { Settled: true } || !run.Members.Any(x => x.Session == context.Session && x.IsLeader)) return false;
        if (!await activities.IsOpenAsync<BossTowerEntranceEvent>(clock.GetUtcNow(), token).ConfigureAwait(false)) return false;
        var definition = await rules.DefinitionAsync(token).ConfigureAwait(false);
        foreach (var member in run.Members)
        {
            if (!ValidSession(member.Session)) return false;
            var progress = await characters.Get(member.Session.CharacterId).ProgressAsync(token).ConfigureAwait(false);
            if (progress is null || progress.Level < definition.Admission.MinimumRequiredLevel) return false;
            long held = 0;
            var store = inventory.GetStore(member.Session.CharacterId, BusinessInventoryStoreKind.Item);
            foreach (var space in new[] { BusinessInventorySpace.QuickSlot, BusinessInventorySpace.Consumable,
                BusinessInventorySpace.Material, BusinessInventorySpace.Quest, BusinessInventorySpace.ExpertMaterial })
                if (store.FindContainer(space, isDefault: true) is { } container)
                    foreach (var item in await container.GetAllAsync(token).ConfigureAwait(false))
                        if (materialRules.IsConsumable(item, rules.TicketItemId)) held += item.Count;
            if (held < 1) return false;
        }
        return true;
    }

    private async ValueTask<(ImmutableArray<TowerInventoryUpdate> Updates, int? Gold, QuestProgressSnapshot? QuestProgress)> GrantDropAsync(
        SelectedSessionIdentity session, RolledDrop drop, CancellationToken token)
    {
        ImmutableArray<TowerInventoryUpdate> updates = [];
        int? gold = null;
        if (drop.IsGold) gold = await characters.Get(session.CharacterId).AddGoldAsync(drop.Count, token).ConfigureAwait(false);
        else
        {
            var receipt = await delivery.DeliverAsync(session.AccountId, session.CharacterId,
                [new(drop.ItemId, drop.Count) { Durability = drop.Durability }], "领主之塔掉落", token, ItemDeliveryMode.InventoryThenMail).ConfigureAwait(false);
            updates = receipt.Inventory.Select(x => new TowerInventoryUpdate(x.Slot, x.Snapshot)).ToImmutableArray();
        }
        var report = await quests.ReportAsync(session.AccountId, session.CharacterId, [new QuestHoldingsChanged()], token).ConfigureAwait(false);
        return (updates, gold, report.NotificationSnapshot);
    }

    private ValueTask<BossTowerActionResult> RewardingMutation(TowerActionContext context,
        Func<BossTowerRun, BossTowerActionResult> action, IEffectFootprintRecorder footprint, CancellationToken token, bool leaving = false) => Execute(async () =>
    {
        var current = Match(context, leaving);
        if (current is null) return new BossTowerActionResult(false, null);
        footprint.DemandEffects(new(context.Session.AccountId, context.Session.CharacterId, context.Session));
        var next = current.Clone();
        var result = action(next);
        if (!result.Changed) return result;
        if (current.Room.State.Phase != TowerRoomPhase.Cleared && next.Room.State.Phase == TowerRoomPhase.Cleared)
        {
            var participants = next.Members.Where(x => ValidSession(x.Session)).ToArray();
            foreach (var member in participants) Pending.AuthenticatedSessions.Add(member.Session);
            await events
                .EnqueueAsync(new DungeonMapCleared(new(next.RunId), next.DungeonId, DungeonDifficulty.Normal,
                    new(checked((byte)(next.Room.State.Level % 2)), 0), next.Room.State.MapId, next.Room.State.Version,
                    next.Room.State.ClearedAt!.Value, [.. participants.Select(member =>
                        new DungeonRunParticipant(member.Session.AccountId, member.Session.CharacterId, member.Slot, member.IsLeader))]),
                    token).ConfigureAwait(false);
        }
        var wasSettled = current.Completion is { Settled: true };
        var killRewards = ImmutableArray<TowerKillReward>.Empty;
        // Stale identities must not block cleanup, nor receive another session's awards.
        var eligible = next.Snapshot() with { Members = next.Members.Where(x => ValidSession(x.Session)).ToImmutableArray() };
        foreach (var member in eligible.Members) Pending.AuthenticatedSessions.Add(member.Session);
        if (result.KilledActor is { } actor)
            killRewards = await rewards.KillAsync(eligible, actor, footprint, token).ConfigureAwait(false);
        var produced = ImmutableArray<BossTowerGroundItem>.Empty;
        var autoUpdates = ImmutableArray.CreateBuilder<TowerInventoryUpdate>();
        if (result.KilledActor is { } killed)
        {
            var leader = next.Members.FirstOrDefault(x => x.IsLeader && ValidSession(x.Session));
            if (leader is not null)
            {
                var dropContext = new MonsterDropContext(new(next.RunId), next.DungeonId, unchecked((int)next.Seed),
                    new(checked((byte)(next.Room.State.Level % 2)), 0), next.Room.State.MapId, DungeonDifficulty.Normal,
                    killed.Uid, killed.Seed.Level, killed.Seed.ActorType, leader.Session.CharacterId,
                    next.Members.Select(x => new MonsterDropParticipant(x.Session.AccountId, x.Session.CharacterId)).ToImmutableArray(), await drawMultipliers.CurrentAsync(token).ConfigureAwait(false))
                    { SourceType = killed.Seed.ActorType is >= 5 and <= 8 ? IndependentDropSourceType.APC : IndependentDropSourceType.Monster };
                var drops = await monsterDrops.GenerateIndependentAsync(killed.Seed.TemplateId, dropContext, token).ConfigureAwait(false);
                var definition = await rules.DefinitionAsync(token).ConfigureAwait(false);
                foreach (var drop in drops)
                    if (definition.AutoRootItemIds.Contains(drop.ItemId))
                    {
                        var recipient = drop.OwnerCharacterId is { } owner ? next.Members.FirstOrDefault(x => x.Session.CharacterId == owner) : leader;
                        if (recipient is null || !ValidSession(recipient.Session)) continue;
                        Pending.AuthenticatedSessions.Add(recipient.Session);
                        footprint.DemandEffects(new(recipient.Session.AccountId, recipient.Session.CharacterId, recipient.Session));
                        var granted = await GrantDropAsync(recipient.Session, drop, token).ConfigureAwait(false);
                        var rewardIndex = -1;
                        for (var i = 0; i < killRewards.Length; i++) if (killRewards[i].Session == recipient.Session) { rewardIndex = i; break; }
                        if (rewardIndex >= 0)
                            killRewards = killRewards.SetItem(rewardIndex, killRewards[rewardIndex] with
                            { InventoryUpdates = killRewards[rewardIndex].InventoryUpdates.AddRange(granted.Updates), QuestProgress = granted.QuestProgress });
                    }
                    else next.AddDrops(killed.Uid, [drop]);
                produced = next.GroundItems.Where(x => x.ActorUid == killed.Uid && !x.Claimed).ToImmutableArray();
            }
        }
        if (next.Completion is { Settled: false, Reason: TowerEndReason.Completed or TowerEndReason.Defeated })
        {
            var settling = next.Snapshot() with { Members = next.Members.Where(x => ValidSession(x.Session)).ToImmutableArray() };
            next.Settle(await rewards.SettleAsync(settling, next.Seed, footprint, token).ConfigureAwait(false), clock.GetUtcNow(), rules.ResultTimeout);
        }
        footprint.DemandEffects(new(context.Session.AccountId, context.Session.CharacterId, context.Session));
        foreach (var departed in current.Members.Where(member => !next.Members.Any(x => x.Session == member.Session)))
            participation.Release(departed.Session.CharacterId, new(DungeonParticipationMode.BossTower, current.RunId));
        footprint.DemandEffects(new(context.Session.AccountId, context.Session.CharacterId, context.Session));
        Pending.Put(current, next);
        return next.Result(true, result.KilledActor) with
        {
            KillRewards = killRewards,
            Drops = produced,
            InventoryUpdates = autoUpdates.ToImmutable(),
            SettlementCreated = !wasSettled && next.Completion is { Settled: true },
        };
    }, token);

    private sealed class Changes(BossTowerDomainService owner) : ITransactionParticipant
    {
        private readonly Dictionary<Guid, (BossTowerRun? Before, BossTowerRun After)> changes = [];
        private Dictionary<Guid, BossTowerRun?> ObservedRuns { get; } = [];
        private IEnumerable<Guid> ReservedKeys => changes.Keys.Union(ObservedRuns.Keys);
        public void Observe(BossTowerRun run) => ObservedRuns.TryAdd(run.RunId,
            changes.TryGetValue(run.RunId, out var own) ? own.Before : run);
        public HashSet<SelectedSessionIdentity> AuthenticatedSessions { get; } = [];
        public bool CommitCanFail => false;
        public BossTowerRun? Find(CharacterId id)
        {
            var staged = changes.Values.FirstOrDefault(x => x.After.Members.Any(m => m.Session.CharacterId == id)).After;
            if (staged is not null) return staged;
            lock (owner.sync)
            {
                if (!owner.membership.TryGetValue(id, out var runId)) return null;
                return changes.ContainsKey(runId) ? null : owner.runs[runId];
            }
        }
        public void Add(BossTowerRun next)
        {
            changes.Add(next.RunId, (null, next));
            Seat(next.Members);
        }
        public void Put(BossTowerRun previous, BossTowerRun next)
        {
            var staged = changes.TryGetValue(next.RunId, out var existing);
            changes[next.RunId] = (staged ? existing.Before : previous, next);
            // Whoever the run showed before this change, and whoever it shows now.
            Seat([.. staged ? existing.After.Members : previous.Members, .. previous.Members, .. next.Members]);
        }

        /// <summary>Stages each touched character's seat activity as <see cref="Find"/> now answers it, held by its member's session.</summary>
        /// <remarks>Staged with the change, so a seat the transaction rolls back is never seen by anyone else.</remarks>
        private void Seat(IEnumerable<TowerMember> touched)
        {
            foreach (var character in touched.Select(member => member.Session.CharacterId).Distinct())
            {
                if (Find(character) is { } run)
                    owner.activityStore.Hold(CharacterActivity.BossTowerSeat, character,
                        run.Members.FirstOrDefault(member => member.Session.CharacterId == character)?.Session, ActivityWrite.Staged);
                else owner.activityStore.Drop(CharacterActivity.BossTowerSeat, character, ActivityWrite.Staged);
            }
        }
        public ValueTask PrepareAsync(CancellationToken token)
        {
            lock (owner.sync)
            {
                if (ObservedRuns.Any(x => owner.runs.GetValueOrDefault(x.Key) != x.Value
                    || owner.reservations.TryGetValue(x.Key, out var reserved) && !ReferenceEquals(reserved, this)))
                    throw new InvalidOperationException("Boss tower shop room changed before commit.");
                if (AuthenticatedSessions.Any(x => !owner.ValidSession(x)))
                    throw new InvalidOperationException("Tower session changed before commit.");
                foreach (var (runId, (before, after)) in changes)
                {
                    if (owner.runs.GetValueOrDefault(runId) != before
                        || owner.reservations.TryGetValue(runId, out var reserved) && !ReferenceEquals(reserved, this)) throw new InvalidOperationException("Tower changed before commit.");
                    foreach (var member in after.Members)
                    {
                        if (owner.membership.TryGetValue(member.Session.CharacterId, out var owned) && owned != runId
                            && (!changes.TryGetValue(owned, out var releasing) || releasing.After.Members.Any(x => x.Session.CharacterId == member.Session.CharacterId)))
                            throw new InvalidOperationException("Tower member changed before commit.");
                        if (before is null && owner.InOrdinary(member.Session.CharacterId))
                            throw new InvalidOperationException("Tower admission/session changed before commit.");
                    }
                }
                foreach (var id in ReservedKeys) owner.reservations[id] = this;
            }
            return ValueTask.CompletedTask;
        }
        public ValueTask CommitAsync(CancellationToken token)
        {
            lock (owner.sync)
            {
                foreach (var id in ReservedKeys)
                    if (owner.reservations.GetValueOrDefault(id) == this) owner.reservations.Remove(id);
                foreach (var (before, _) in changes.Values)
                    if (before is not null)
                        foreach (var member in before.Members) owner.membership.Remove(member.Session.CharacterId);
                foreach (var (runId, (_, after)) in changes)
                {
                    if (after.Members.IsEmpty) owner.runs.Remove(runId);
                    else
                    {
                        owner.runs[runId] = after;
                        foreach (var member in after.Members) owner.membership[member.Session.CharacterId] = runId;
                    }
                }
            }
            return ValueTask.CompletedTask;
        }
        public ValueTask RollbackAsync(CancellationToken token)
        {
            lock (owner.sync) foreach (var id in ReservedKeys)
                if (owner.reservations.GetValueOrDefault(id) == this) owner.reservations.Remove(id);
            return ValueTask.CompletedTask;
        }
    }
}
