using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

// event/adventurermaker.evt in the supported A21 content declares these original box templates.
internal static class AdventurerTrainingRewards
{
    internal const int VacationBox = 10157967;
    internal const int GrowthBox = 10157972;
    private const int FirstEndingBox = 10158047;
    private static readonly int[] GrowthTiers = [1, 2, 2, 5, 5, 5, 5, 5, 7, 7, 7, 7, 7, 10, 10, 10, 10, 10];

    internal static int GrowthAmount(int age) => GrowthTiers[age - 2];

    internal static int EndingBox(byte ending) => FirstEndingBox + ending;

    internal static IEnumerable<int> RequiredItems =>
        new[] { IAdventurerTrainingDomainService.CoinItem, IAdventurerTrainingDomainService.LegacyCoinItem, VacationBox, GrowthBox }
            .Concat(Enumerable.Range(FirstEndingBox, 21));
}

internal sealed partial class AdventurerTrainingDomainService
{
    public async ValueTask RecordLoginAsync(SelectedSessionIdentity player, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is null) return;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not { } season) return;

        var state = await ReadNativeProgressAsync(player.AccountId, season, ct).ConfigureAwait(false);
        var day = days.PeriodDay(now).DayNumber;
        if (state.DailyRewardDay >= day) return;
        await SendTrainingMailAsync(player, [new(CoinItemId, 1)], "每日活动奖励",
            $"adventurer-training-daily:{season.SeasonId}:{player.AccountId.Value}:{day}", now, ct).ConfigureAwait(false);
        var pending = state.Name is null;
        await progress.SaveAsync(player.AccountId, season.SeasonId, state with
        {
            DailyRewardDay = day,
            DailyPointsPending = pending,
            Points = pending ? state.Points : AddPoints(state.Points, 3),
        }, ct).ConfigureAwait(false);
    }

    private async ValueTask<AdventurerTrainingProgress> AwardGrowthAsync(SelectedSessionIdentity player,
        EventConfiguration season, byte oldAge, byte age, AdventurerTrainingProgress state, DateTimeOffset now, CancellationToken ct)
    {
        var lastMilestone = Math.Min((int)age, 19);
        if (lastMilestone <= oldAge) return state;
        var quantity = Enumerable.Range(oldAge + 1, lastMilestone - oldAge).Sum(AdventurerTrainingRewards.GrowthAmount);
        await SendTrainingMailAsync(player, [new(AdventurerTrainingRewards.GrowthBox, quantity)], "成长奖励",
            $"adventurer-training-growth:{season.SeasonId}:{player.AccountId.Value}:{state.Completions}:{lastMilestone}",
            now, ct).ConfigureAwait(false);
        return state with { Points = AddPoints(state.Points, quantity) };
    }

    private ValueTask SendCompletionAsync(SelectedSessionIdentity player, EventConfiguration season,
        AdventurerTrainingProgress state, byte ending, DateTimeOffset now, CancellationToken ct)
    {
        List<ItemDeliveryGrant> items = [new(AdventurerTrainingRewards.EndingBox(ending), 1)];
        if (rules.CompletionItemId != 0)
            items.Add(new(rules.CompletionItemId, rules.CompletionItemCount));
        return SendTrainingMailAsync(player, items, "成年奖励",
            $"adventurer-training:{season.SeasonId}:{player.AccountId.Value}:{state.Completions}", now, ct,
            gold: rules.CompletionGold);
    }

    private async ValueTask SendTrainingMailAsync(SelectedSessionIdentity player, IReadOnlyList<ItemDeliveryGrant> items,
        string subject, string key, DateTimeOffset now, CancellationToken ct, int gold = 0)
    {
        var receipt = await delivery.GrantByMailAsync(player.AccountId, player.CharacterId, items, subject, ct,
            new(MailDeliveryKey: key) { MailExpiresAt = now.AddDays(15), MailGold = gold }).ConfigureAwait(false);
        if (receipt.MailIds.Count != 1 || receipt.MailedCount != items.Sum(item => item.Count))
            throw new InvalidOperationException("An adventurer training reward was not fully delivered.");
    }
}
