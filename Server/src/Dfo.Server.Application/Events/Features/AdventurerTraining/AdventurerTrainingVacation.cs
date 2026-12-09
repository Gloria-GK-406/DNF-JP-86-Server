using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed partial class AdventurerTrainingDomainService
{
    private const int MaximumVacationScore = 1083;
    private static readonly (int Through, int Experience, int Mood, int Coins)[] VacationTiers =
        [(50, 1, 0, 0), (150, 5, 1, 1), (300, 10, 2, 1), (450, 15, 3, 1),
         (600, 20, 4, 2), (750, 25, 5, 2), (MaximumVacationScore, 30, 6, 2)];

    public async ValueTask<DungeonEntryAttempt> EnterVacationAsync(DungeonEntryContext entry, CancellationToken ct)
    {
        if (entry.IsRaidChannel || entry.Participants.Count != 1 || entry.RequestMode != 0 || entry.PracticeMode != 0
            || entry.MirrorQuestId is not null || entry.Facts.Intent.Kind != DungeonEntryIntentKind.Directed
            || entry.Facts.Intent.SelectionOrigin is not { TownId: IAdventurerTrainingDomainService.ActivityTown }
            || entry.Facts.Difficulty is not (DungeonDifficulty.Normal or DungeonDifficulty.Adventure))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        var member = entry.Participants[0];
        var selected = sessions.Find(member.AccountId);
        if (selected is null || selected.CharacterId != member.CharacterId || !sessions.IsInWorld(selected)
            || await characters.Get(member.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } character
            || character.Level < rules.MinimumLevel)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);

        var now = clock.GetUtcNow();
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not { } season)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);
        var state = await ReadNativeProgressAsync(member.AccountId, season, ct).ConfigureAwait(false);
        if (NativeAge(state) is not (> 0 and < 20) || state.Points < 5)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        var coins = await CoinStacksAsync(selected, now, ct).ConfigureAwait(false);
        if (coins.Sum(coin => coin.Count) < 2)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingRequiredItem);
        var legacy = Math.Min(2, coins.Where(coin => coin.Snapshot.ItemId == LegacyCoinItemId).Sum(coin => coin.Count));
        List<DungeonRequiredItem> costs = [];
        if (legacy > 0) costs.Add(new(LegacyCoinItemId, legacy, Consume: true) { AllowSharedMaterial = false });
        if (legacy < 2) costs.Add(new(CoinItemId, 2 - legacy, Consume: true) { AllowSharedMaterial = false });

        var facts = entry.Facts with { Difficulty = DungeonDifficulty.Adventure };
        entry = entry with { Facts = facts };
        var admissionOptions = new DungeonAdmissionOptions
        {
            RequireMinimumLevel = true,
            ConsumesFatigue = false,
            RequiredItemsOverride = costs,
        };
        return await dungeonAdmission.ExecuteAsync(entry, admissionOptions, async (payment, token) =>
        {
            DungeonLayout layout;
            try
            {
                if (await layouts.ResolveTopologyAsync(entry.DungeonId, entry.Facts, Random.Shared.Next(), token)
                    .ConfigureAwait(false) is not { } topology)
                    return DungeonEntryAttempt.Refused(DungeonEntryFailure.DungeonNotFound);
                layout = await layouts.PrepareLayoutAsync(topology with { Mode = new DungeonRunMode.Plain(DungeonRunKind.AdventurerVacation) }, token)
                    .ConfigureAwait(false);
            }
            catch (InvalidDataException error)
            {
                return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message);
            }

            var attempt = await visits.EnterGrantedPartyAsync(entry.Participants, layout, entry.Facts, payment, token)
                .ConfigureAwait(false);
            if (attempt.Entry?.Change is { } change)
                await progress.SaveAsync(member.AccountId, season.SeasonId,
                    state with { Points = state.Points - 5, Vacation = new(change.Run.RunId.Value, 0, 0) }, token)
                    .ConfigureAwait(false);
            return attempt;
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask<AdventurerTrainingResult> ScoreVacationAsync(SelectedSessionIdentity player,
        AdventurerVacationReport report, CancellationToken ct)
    {
        if (report.Phase is not (1 or 2) || report.Delta is < -MaximumVacationScore or > MaximumVacationScore
            || report.ReportedTotal is < 0 or > MaximumVacationScore || report.Phase == 1 && report.ReportedTotal != 0)
            return new(null, false, false);

        var now = clock.GetUtcNow();
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not { } season
            || !sessions.IsInWorld(player)
            || runs.Find(player.CharacterId) is not { Layout.Mode.Kind: DungeonRunKind.AdventurerVacation } run
            || !run.ReadyParticipants.Contains(player.CharacterId))
            return new(null, false, false);
        var state = await ReadNativeProgressAsync(player.AccountId, season, ct).ConfigureAwait(false);
        var elapsed = now - run.StartedAt;
        var stamp = now.ToUnixTimeMilliseconds();
        var age = NativeAge(state);
        if (state.Vacation is not { Settled: false } vacation || vacation.Run != run.RunId.Value
            || age is not (> 0 and < 20) || elapsed > TimeSpan.FromMinutes(10)
            || vacation.Score + report.Delta > MaximumVacationScore
            || report.Phase == 1 && stamp - vacation.LastReportAt < 2500
            || report.Phase == 2 && elapsed < TimeSpan.FromSeconds(11))
            return new(null, false, false);

        // The terminal HUD total is informational; rewards use the deltas accepted for this run.
        var score = Math.Max(0, vacation.Score + report.Delta);
        var round = vacation with { Score = score, LastReportAt = stamp, Settled = report.Phase == 2 };
        if (report.Phase == 1)
        {
            await progress.SaveAsync(player.AccountId, season.SeasonId, state with { Vacation = round }, ct).ConfigureAwait(false);
            return new(null, true, false);
        }

        var tier = VacationTiers.First(value => score <= value.Through);
        var next = AddExperience(state with
        {
            Vacation = round,
            Vacations = state.Vacations + 1,
            Mood = Math.Min(10, state.Mood + 5 + tier.Mood),
            Affinity = IncreasedAffinity(state, 0),
        }, 30 + tier.Experience);
        var receipt = tier.Coins > 0
            ? await delivery.GrantToInventoryAsync(player.AccountId, player.CharacterId, [new(CoinItemId, tier.Coins)],
                season.Title, ct, mailOverflow: true).ConfigureAwait(false)
            : null;
        await SendTrainingMailAsync(player, [new(AdventurerTrainingRewards.VacationBox, 1)],
            "度假奖励", $"adventurer-training-vacation:{season.SeasonId}:{run.RunId.Value:N}", now, ct).ConfigureAwait(false);
        return await SaveActionAsync(player, season, age, next, now, ct, receipt: receipt).ConfigureAwait(false);
    }
}
