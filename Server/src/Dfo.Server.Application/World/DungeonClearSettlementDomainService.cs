using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Achievements;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Quests;
using Dfo.Server.Abstractions.Rental;
using Dfo.Server.Abstractions.Relations;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class DungeonClearSettlementDomainService(
    IDungeonRunSettlementDomainService runs,
    ISelectedSessionDomainService sessions,
    ICharacterDomainService characters,
    ICardRewardDomainService cardRewards,
    ICharacterExperienceAwardDomainService experience,
    ICharacterDungeonDifficultyDomainService difficulties,
    IWeeklyAttendanceDomainService attendance,
    IPairPuzzleDomainService pairPuzzle,
    IFourDayChallengeDomainService fourDayChallenge,
    ILuckyBalloonDomainService luckyBalloon,
    IHugePumpkinDomainService hugePumpkin,
    IPhoenixWeaponDomainService phoenixWeapon,
    IMahjongDomainService mahjong,
    IDailyAttendanceDomainService dailyAttendance,
    IBingoDomainService bingo,
    IQuestProgressDomainService quests,
    IDespairTowerDomainService despair,
    IAccountLuckyStarDomainService luckyStars,
    TimeProvider clock, IGuildDungeonDomainService guildDungeons, IGuildContributionDomainService guildContributions,
    IGuildMonthlyContributionDomainService monthlyContributions, IEventService events,
    ICharacterRelationDomainService relations, ICharacterGameplayFactDomainService gameplay, IBeanstalkDomainService beanstalk,
    IDailyBossTowerDomainService dailyBossTower, IHellDungeonEntryRuleService hellRules,
    IItemDeliveryDomainService itemDelivery, ICaptureAntonieDomainService captureAntonie, IGrowthEquipmentDomainService growthEquipment,
    ISnorkelingDomainService snorkeling, ITerraRaceDomainService terraRace, ISlotMachineDomainService slotMachine, IAdventurerTrainingDomainService training,
    IRecommendedClearDomainService recommendedClear, ILuckyPickDomainService luckyPick, IFarmDomainService farm,
    ISeriaCommissionDomainService seriaCommission, ITreasureCityDomainService treasureCity,
    IEnumerable<IDungeonClearRewardContribution> rewardContributions) : IDungeonClearSettlementDomainService
{
    public async ValueTask<ClearSettlementStart> BeginAsync(SelectedSessionIdentity session, DungeonRunState run, CancellationToken cancellationToken)
    {
        // Both story and ordinary runs settle from the run's verified clear fact. A party
        // member's personal quest progress is not a second completion gate.
        var rules = await runs.SettlementRulesForAsync(session.AccountId, session.CharacterId, run, cancellationToken).ConfigureAwait(false);
        if (!rules.CanComplete) return new(ClearSettlementStartKind.NotReady, rules);

        // Claimed, not merely looked up. The client says when a run is over, and since 2026-08-29
        // saying so pays experience -- so a repeated report would be a repeated payment. The same
        // guard a kill has, for the same reason, and the run is left in progress either way: what
        // ends it is the character walking out.
        if (!sessions.IsInWorld(session)) return new(ClearSettlementStartKind.NotInWorld, rules);
        var claim = runs.TryClaimSettlement(session.CharacterId, run.RunId);
        if (claim is null) return new(ClearSettlementStartKind.AlreadySettled, rules);
        try
        {
            return await FixAsync(session, claim, rules, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure) when (!TransactionOutcomeUncertainException.Contains(failure))
        {
            runs.ReleaseSettlement(claim);
            throw;
        }
    }

    private async ValueTask<ClearSettlementStart> FixAsync(SelectedSessionIdentity session, DungeonSettlementClaim claim,
        DungeonSettlementRules rules, CancellationToken cancellationToken)
    {
        var run = claim.Run;
        // The cards are fixed here, and here is the only place they can be fixed. Above is the
        // claim: a repeated result report is turned back before it reaches this line, so one run
        // draws one pair of faces however many times its result is reported. Below is every frame
        // this settlement sends, and the reward breakdown is one of them -- so a face fixed after
        // them would be reported as the zeroes it was before it existed.
        //
        // The level handed in is the one the character cleared at, taken before the award below
        // can move it: what band a clear's cards are drawn from is a fact about the run that was
        // just fought, not about the level the last of its experience happened to buy.
        var clearProgress = await characters.Get(session.CharacterId).ProgressAsync(cancellationToken).ConfigureAwait(false);
        if (clearProgress is null)
        {
            runs.ReleaseSettlement(claim);
            return new(ClearSettlementStartKind.Abandoned, rules);
        }
        var settled = !run.Layout.Mode.Capabilities.PresentsClearCards
            ? new ClearRewardSettlementResult(new(new(ClearRewardCardKind.Free, [], 0),
                new(ClearRewardCardKind.Paid, [], 0), System.Collections.Immutable.ImmutableHashSet<ClearRewardCardId>.Empty, null), null)
            : await cardRewards.SettleAsync(
            new ClearRewardSettlement(
                session.CharacterId,
                clearProgress.Level,
                run.PartyMemberCount,
                run.RunId),
            cancellationToken).ConfigureAwait(false);
        if (settled is null)
        {
            runs.ReleaseSettlement(claim);
            return new(ClearSettlementStartKind.Abandoned, rules);
        }
        // Every client needs the same reward row indexed by party seat. Fixing the
        // other faces is idempotent and does not grant their experience or inventory.
        List<ClearSettlementMemberCards>? memberCards = null;
        if (run.Participants.Count > 1 && run.Layout.Mode.Capabilities.PresentsClearCards)
        {
            memberCards = [];
            foreach (var participant in run.Participants.OrderBy(value => value.Slot))
            {
                if (runs.Find(participant.CharacterId)?.RunId != run.RunId) continue;
                var participantProgress = await characters.Get(participant.CharacterId)
                    .ProgressAsync(cancellationToken).ConfigureAwait(false);
                if (participantProgress is null) continue;
                var cards = participant.CharacterId == session.CharacterId ? settled
                    : await cardRewards.SettleAsync(new ClearRewardSettlement(
                        participant.CharacterId, participantProgress.Level, run.PartyMemberCount,
                        run.RunId), cancellationToken).ConfigureAwait(false);
                if (cards is not null) memberCards.Add(new(participant.Slot, cards));
            }
        }

        // Asked before anything is paid, and the same refusal a kill makes. The experience frame
        // carries the character's remaining skill points as well as the total, so without them
        // there is no frame to report the new standing on -- and paying anyway would leave the
        // character credited, the run spent, and the client still drawing the total it entered
        // with.
        //
        // Asked of the character rather than read off the session, for the reason a kill asks:
        // the session's copy is entry's projection and nothing recomputes it, so a character who
        // levelled during the run would be told the figure they walked in with.
        //
        // The settlement claim remains retryable until the award commits. Missing this mirror
        // therefore leaves the run unpaid rather than spending its one settlement attempt.
        var mirror = await characters.Get(session.CharacterId).RemainingSkillPointsAsync(cancellationToken).ConfigureAwait(false);
        var attempt = new ClearSettlementAttempt(claim, clearProgress.Level, settled, memberCards, mirror);
        if (mirror is null)
        {
            runs.ReleaseSettlement(claim);
            return new(ClearSettlementStartKind.Unpayable, rules, attempt);
        }
        return new(ClearSettlementStartKind.Claimed, rules, attempt);
    }

    public void Finish(ClearSettlementAttempt attempt)
    {
        if (runs.CommitSettlement(attempt.Claim) is null)
        {
            throw new InvalidOperationException(
                "The dungeon settlement claim was no longer current after its durable award.");
        }
    }

    public void Abandon(ClearSettlementAttempt attempt) => runs.ReleaseSettlement(attempt.Claim);

    public async ValueTask<ClearExperienceResult> GrantAsync(AccountId accountId, CharacterId characterId, int dungeonId, ClearCircumstances clear,
        SelectedSessionIdentity? session, Guid runId, int settlementLevel, DateTimeOffset? settledAt, IEffectFootprintRecorder footprint, CancellationToken cancellationToken)
    {
        var now = settledAt ?? clock.GetUtcNow();
        DespairTowerSettlement? tower = null;
        if (runs.Find(characterId) is { Layout.Mode: DungeonRunMode.Despair } towerRun)
        {
            tower = await (despair ?? throw new InvalidOperationException("Despair settlement is unavailable."))
                .SettleAsync(accountId, characterId, new(runId), cancellationToken).ConfigureAwait(false);
            if (tower is null) return new(null, 0, 0);
        }
        if (runs.Find(characterId) is { } settling && settling.RunId.Value == runId && settling.ClearOpen)
        {
            // The trial's midway commander is a champion in its MAP. Its room clear, like a
            // condition clear, reports completion once at settlement instead of at actor death.
            var trialMidBoss = settling.Layout.Mode is DungeonRunMode.HerasTrial trial
                && settling.CurrentCell == trial.Plan.MidBossCell;
            if (trialMidBoss || settling.Layout.Mode is DungeonRunMode.Mirror || settling.Layout.ClearsOnConditions)
                await quests.ReportAsync(accountId, characterId,
                    [new QuestDungeonCleared(dungeonId, settling.Difficulty, settling.RunId, settling.ClearedAt ?? now)], cancellationToken).ConfigureAwait(false);
            if (trialMidBoss)
                await gameplay.RecordDungeonCompletedAsync(new(characterId, dungeonId, (int)settling.Difficulty), cancellationToken).ConfigureAwait(false);
        }
        if (runId != Guid.Empty)
            await luckyStars.GrantForClearAsync(accountId, characterId, new(runId), cancellationToken).ConfigureAwait(false);
        var award = await experience.AwardAsync(new ClearExperienceContext(
                new ExperienceOccasion(ExperienceEvent.DungeonClear, accountId,
                    characterId, dungeonId, RunId: runId == Guid.Empty ? null : new(runId)), clear), now, session,
            footprint, cancellationToken).ConfigureAwait(false);
        if (runId != Guid.Empty && runs.Find(characterId) is { } settledRun && settledRun.RunId.Value == runId)
            await events.EnqueueAsync(ClearSettled(accountId, characterId, settledRun, clear, award is not null,
                settlementLevel, now), cancellationToken).ConfigureAwait(false);
        var changed = award is not null && runId != Guid.Empty
            && await attendance.RecordClearAsync(accountId,runId,dungeonId,settlementLevel,now,cancellationToken);
        var fourDayChanged = false;
        var pairPuzzleChanged = false;
        ItemDeliveryReceipt? contribution = null;
        ItemDeliveryReceipt? pumpkinAxe = null;
        ItemDeliveryReceipt? farmCotton = null;
        List<ItemDeliveryReceipt?> contributedRewards = [];
        var growthEquipmentChanged = false;
        var dailyAttendanceChanged = false;
        TerraRaceResult? raceResult = null;
        if (runs.Find(characterId) is { Layout.Mode: DungeonRunMode.TerraRace } race && race.RunId.Value == runId)
            raceResult = await terraRace.SettleAsync(characterId, race, cancellationToken).ConfigureAwait(false);
        if (award is not null && runs.Find(characterId) is { } completed && completed.RunId.Value == runId)
        {
            await recommendedClear.RecordAsync(accountId, characterId, completed, settlementLevel, now, cancellationToken).ConfigureAwait(false);
            growthEquipmentChanged = await growthEquipment.RecordClearAsync(accountId, characterId,
                completed, settlementLevel, now, cancellationToken).ConfigureAwait(false);
            if (hellRules.FriendshipClearReward(completed, accountId, characterId) is { } grant)
                await itemDelivery.GrantByMailAsync(accountId, characterId, [grant], "友情深渊通关", cancellationToken,
                    new(null, $"friendship-hell:{completed.RunId.Value:N}:{characterId.Value}"))
                    .ConfigureAwait(false);
            if (completed.Layout.DungeonId == dungeonId && completed.ClearOpen && !completed.Layout.IsPractice && completed.Layout.Mode.Kind == DungeonRunKind.Ordinary
                && completed.ClearParticipants.Any(member => member.CharacterId == characterId && member.AccountId == accountId))
                dailyAttendanceChanged = await dailyAttendance.RecordClearAsync(accountId, characterId, runId, dungeonId, settlementLevel, now, cancellationToken).ConfigureAwait(false);
            if (completed is { ClearOpen: true, Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary } })
            {
                    fourDayChanged = await fourDayChallenge.RecordClearAsync(accountId, runId, dungeonId, settlementLevel, now, cancellationToken);
                    pairPuzzleChanged = await pairPuzzle.RecordClearAsync(accountId, runId, dungeonId, settlementLevel, now, cancellationToken)
                        .ConfigureAwait(false);
                    await luckyBalloon.RecordClearAsync(accountId, runId, dungeonId, settlementLevel, now, cancellationToken)
                        .ConfigureAwait(false);
                    await snorkeling.RecordClearAsync(accountId, runId, dungeonId, settlementLevel, now, cancellationToken)
                        .ConfigureAwait(false);
                    await slotMachine.RecordClearAsync(accountId, runId, dungeonId, settlementLevel, now, cancellationToken)
                        .ConfigureAwait(false);
                    await training.RecordClearAsync(accountId, runId, dungeonId, settlementLevel, now, cancellationToken)
                        .ConfigureAwait(false);
                    await luckyPick.RecordClearAsync(accountId, runId, dungeonId, settlementLevel, now, cancellationToken)
                        .ConfigureAwait(false);
            }
            if (completed is { ClearOpen: true, Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary } })
                await mahjong.RecordClearAsync(accountId, runId, dungeonId, settlementLevel, now, cancellationToken).ConfigureAwait(false);

            await bingo.RecordClearAsync(accountId, characterId, completed, settlementLevel, now, cancellationToken)
                .ConfigureAwait(false);
            await seriaCommission.RecordClearAsync(accountId, characterId, completed, now, cancellationToken).ConfigureAwait(false);
            if (completed is { ClearOpen: true, ClearedAt: { } partyClearedAt,
                    Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary or DungeonRunKind.SeaChase } }
                && completed.ClearParticipants.Length > 1
                && completed.ClearParticipants.Any(member => member.CharacterId == characterId && member.AccountId == accountId))
                await relations.RecordRecentPartnersAsync([.. completed.ClearParticipants.Select(member => member.CharacterId)],
                    completed.Layout.DungeonId, partyClearedAt, cancellationToken).ConfigureAwait(false);

            if (session is not null)
            {
                pumpkinAxe = await hugePumpkin.AwardClearAsync(completed, session, settlementLevel, now, cancellationToken).ConfigureAwait(false);
                farmCotton = await farm.AwardClearAsync(completed, session, settlementLevel, now, cancellationToken).ConfigureAwait(false);
                foreach (var reward in rewardContributions.OrderBy(reward => reward.Order))
                    contributedRewards.Add(await reward.AwardAsync(completed, session, settlementLevel, now, cancellationToken)
                        .ConfigureAwait(false));
            }
            await phoenixWeapon.RecordClearAsync(accountId, characterId, completed, settlementLevel, now, cancellationToken)
                .ConfigureAwait(false);
            await monthlyContributions.RecordClearAsync(characterId, completed, settlementLevel, cancellationToken).ConfigureAwait(false);
            await dailyBossTower.RecordRecommendedClearAsync(accountId, characterId, completed, settlementLevel, now, cancellationToken)
                .ConfigureAwait(false);
            if (completed.Layout.Mode is not DungeonRunMode.GuildDungeon
                || await guildDungeons.SettleAsync(accountId, characterId, completed, now, cancellationToken).ConfigureAwait(false))
                contribution = await guildContributions.AwardClearAsync(accountId, characterId, completed, now, cancellationToken)
                    .ConfigureAwait(false);
        }
        var unlocked = runs.Find(characterId)?.Layout.Mode.Capabilities.UnlocksDifficulty is false ? null
            : await difficulties.UnlockAfterClearAsync(characterId, dungeonId,
            (DungeonDifficulty)clear.Difficulty, cancellationToken).ConfigureAwait(false);
        CaptureAntonieResult? capture = null;
        if (runId != Guid.Empty && runs.Find(characterId) is { Layout.IsPractice: false, ClearedAt: { } clearedAt } run
            && run.RunId.Value == runId && run.ClearOpen && run.Layout.DungeonId == dungeonId)
        {
            if (run.ClearParticipants.FirstOrDefault(member => member.CharacterId == characterId
                && member.AccountId == accountId) is { } participant)
                await treasureCity.RecordRecommendedClearAsync(run, participant, settlementLevel, clearedAt, cancellationToken)
                    .ConfigureAwait(false);
            if (run.Layout.Mode.Kind == DungeonRunKind.Ordinary)
                await beanstalk.AwardLeavesAsync(accountId, characterId, run, settlementLevel, now, cancellationToken)
                    .ConfigureAwait(false);
            var allRoomsCleared = run.Layout.Cells.Where(x => x.Value.MapCandidates.Count > 0)
                .All(x => run.ClearedCells.Contains(x.Key));
            var elapsed = (int)Math.Clamp(Math.Ceiling((clearedAt - run.StartedAt).TotalSeconds), 0, int.MaxValue);
            await events.EnqueueAsync(new DailyChallengeDungeonSettled(characterId, runId, dungeonId, (int)run.Difficulty,
                clearedAt, elapsed, Math.Max(1, run.ClearParticipants.Length), clear.ClientRankPoint,
                run.RevivalCoinPayments.ContainsKey(characterId), allRoomsCleared)
                { HellPartyDefeated = run.HellPartyDefeated }, cancellationToken).ConfigureAwait(false);
            if (run.Layout.CaptureAntonie is not null)
                capture = await captureAntonie.SettleAsync(run, characterId, now, cancellationToken).ConfigureAwait(false);
        }
        return new(award, award?.Breakdown.Base ?? 0, award?.Breakdown.ClearRank ?? 0,changed || dailyAttendanceChanged,unlocked)
        {
            Despair = tower,
            TerraRace = raceResult,
            ItemRewards = [.. new[] { contribution, pumpkinAxe, farmCotton }.Concat(contributedRewards).OfType<ItemDeliveryReceipt>()],
            FourDayChallengeChanged = fourDayChanged,
            CaptureAntonie = capture,
            GrowthEquipmentChanged = growthEquipmentChanged,
            PairPuzzleChanged = pairPuzzleChanged,
        };
    }

    private static DungeonClearSettled ClearSettled(AccountId account, CharacterId character, DungeonRunState run,
        ClearCircumstances clear, bool awarded, int settlementLevel, DateTimeOffset settledAt) =>
        new(account, character, run.RunId, run.Layout.DungeonId, run.Difficulty, run.Layout.Mode.Kind, settlementLevel, settledAt)
        {
            ClearOpen = run.ClearOpen,
            ClearedAt = run.ClearedAt,
            IsPractice = run.Layout.IsPractice,
            ConsumesFatigue = run.Layout.ConsumesFatigue,
            Participated = run.ClearParticipants.Any(member => member.CharacterId == character && member.AccountId == account),
            Awarded = awarded,
            PartySize = Math.Max(1, run.ClearParticipants.Length),
            ElapsedSeconds = run.ClearedAt is { } clearedAt
                ? (int)Math.Clamp(Math.Ceiling((clearedAt - run.StartedAt).TotalSeconds), 0, int.MaxValue) : 0,
            ClientRankPoint = clear.ClientRankPoint,
            UsedReviveCoin = run.RevivalCoinPayments.ContainsKey(character),
            AllRoomsCleared = run.Layout.Cells.Where(x => x.Value.MapCandidates.Count > 0).All(x => run.ClearedCells.Contains(x.Key)),
            HellPartyDefeated = run.HellPartyDefeated,
        };
}
