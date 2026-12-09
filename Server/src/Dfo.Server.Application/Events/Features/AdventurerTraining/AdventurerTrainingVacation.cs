using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed partial class AdventurerTrainingDomainService
{
    public async ValueTask<DungeonEntryAttempt> EnterVacationAsync(DungeonEntryContext entry, CancellationToken ct)
    {
        if (!AdventurerTrainingRuleService.AllowsVacationEntry(entry))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        var member = entry.Participants[0];
        var selected = sessions.Find(member.AccountId);
        if (selected is null || selected.CharacterId != member.CharacterId || !sessions.IsInWorld(selected)
            || await characters.Get(member.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } character
            || !rules.MeetsMinimumLevel(character.Level))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);

        var now = clock.GetUtcNow();
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not { } season)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.OutsideOpeningHours);
        var state = await ReadNativeProgressAsync(member.AccountId, season, ct).ConfigureAwait(false);
        if (!AdventurerTrainingRuleService.CanStartVacation(state))
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingPrerequisite);
        var coins = await CoinStacksAsync(selected, now, ct).ConfigureAwait(false);
        if (coins.Sum(coin => coin.Count) < AdventurerTrainingRuleService.VacationCoinCost)
            return DungeonEntryAttempt.Refused(DungeonEntryFailure.MissingRequiredItem);
        var legacy = Math.Min(AdventurerTrainingRuleService.VacationCoinCost, coins.Where(coin => coin.Snapshot.ItemId == LegacyCoinItemId).Sum(coin => coin.Count));
        List<DungeonRequiredItem> costs = [];
        if (legacy > 0) costs.Add(new(LegacyCoinItemId, legacy, Consume: true) { AllowSharedMaterial = false });
        if (legacy < AdventurerTrainingRuleService.VacationCoinCost)
            costs.Add(new(CoinItemId, AdventurerTrainingRuleService.VacationCoinCost - legacy, Consume: true) { AllowSharedMaterial = false });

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
                layout = await layouts.PrepareLayoutAsync(topology with { Mode = new DungeonRunMode.AdventurerVacation(season.SeasonId) }, token)
                    .ConfigureAwait(false);
            }
            catch (InvalidDataException error)
            {
                return DungeonEntryAttempt.Refused(DungeonEntryFailure.ConfigurationInvalid, error.Message);
            }

            var attempt = await visits.EnterGrantedPartyAsync(entry.Participants, layout, entry.Facts, payment, token)
                .ConfigureAwait(false);
            if (attempt.Entry?.Change is not null)
                await progress.SaveAsync(member.AccountId, season.SeasonId, AdventurerTrainingRuleService.PayVacationPoints(state), token)
                    .ConfigureAwait(false);
            return attempt;
        }, ct).ConfigureAwait(false);
    }

    public async ValueTask<AdventurerTrainingResult> ScoreVacationAsync(SelectedSessionIdentity player,
        AdventurerVacationReport report, CancellationToken ct)
    {
        if (!AdventurerTrainingRuleService.IsValidVacationReport(report))
            return new(null, false, false);

        var now = clock.GetUtcNow();
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not { } season
            || !sessions.IsInWorld(player)
            || runs.Find(player.CharacterId) is not { Layout.Mode: DungeonRunMode.AdventurerVacation mode,
                ModeState: DungeonRunModeState.AdventurerVacation { Settled: false } vacation } run
            || mode.SeasonId != season.SeasonId
            || !run.ReadyParticipants.Contains(player.CharacterId))
            return new(null, false, false);
        var state = await ReadNativeProgressAsync(player.AccountId, season, ct).ConfigureAwait(false);
        if (AdventurerTrainingRuleService.PlanVacationReport(state, vacation, report, run.StartedAt, now) is not { } plan
            || !vacationRuns.TryStageReport(player, run.RunId, vacation, plan.Run))
            return new(null, false, false);
        if (plan.Next is not { } next)
            return new(null, true, false);

        var receipt = plan.Coins > 0
            ? await delivery.GrantToInventoryAsync(player.AccountId, player.CharacterId, [new(CoinItemId, plan.Coins)],
                season.Title, ct, mailOverflow: true).ConfigureAwait(false)
            : null;
        await SendTrainingMailAsync(player, [new(AdventurerTrainingRewards.VacationBox, 1)],
            "度假奖励", $"adventurer-training-vacation:{season.SeasonId}:{run.RunId.Value:N}", now, ct).ConfigureAwait(false);
        return await SaveActionAsync(player, season, AdventurerTrainingRuleService.Age(state), next, now, ct, receipt: receipt).ConfigureAwait(false);
    }
}
