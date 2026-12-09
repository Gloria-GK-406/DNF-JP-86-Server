using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed partial class AdventurerTrainingDomainService(AdventurerTrainingRules rules,
    IEventManagementDomainService events, IEventPersistence configurations, IAdventurerTrainingPersistence progress,
    IOnlineCharacterRuntimeDomainService runtime, ICharacterDomainService characters,
    ICharacterActivityAdmission admission, IItemDeliveryDomainService delivery, TimeProvider clock,
    ICharacterBusinessInventoryDomainService carried, IMaterialConsumptionDomainService materials,
    IDungeonDefinitionSource dungeons, ISelectedSessionDomainService sessions,
    IDungeonAdmissionDomainService dungeonAdmission, IDungeonVisitDomainService visits,
    IDungeonStructureRuleService layouts, IDungeonRunQueryDomainService runs, IDailyResetRuleService days,
    IEntryPlacementRuleService entryPlacement)
    : IAdventurerTrainingDomainService
{
    private const int MaximumCompletions = 5;
    private const int MaximumPoints = 200;
    private const int CoinItemId = IAdventurerTrainingDomainService.CoinItem;
    private const int LegacyCoinItemId = IAdventurerTrainingDomainService.LegacyCoinItem;
    private const int VisitInterval = 600;
    private static readonly int[] AgeThresholds =
        [0, 15, 30, 60, 90, 150, 210, 270, 330, 483, 637, 790, 943, 1097, 1250, 1469, 1688, 1907, 2127, 2412];

    public async ValueTask<AdventurerTrainingState?> ReadAsync(SelectedSessionIdentity player, DateTimeOffset at,
        CancellationToken ct)
    {
        if (await TrainingSeasonAsync(at, ct).ConfigureAwait(false) is not { } season) return null;
        return await ViewAsync(player, await ReadNativeProgressAsync(player.AccountId, season, ct).ConfigureAwait(false), at, ct)
            .ConfigureAwait(false);
    }

    public async ValueTask<AdventurerTrainingResult> PlayNativeAsync(SelectedSessionIdentity player,
        AdventurerTrainingInput input, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (runtime.StandingOf(player) is not { Area: var area }
            || (area.TownId != AdventurerTrainingEvent.ActivityTown && (input.Action != AdventurerTrainingAction.Restart
                || !await entryPlacement.IsSeriaRoomAsync(area.TownId, area.AreaId, ct).ConfigureAwait(false)))
            || admission.Conflict(ActivityAdmission.AdventurerTraining, player) is not null
            || await characters.Get(player.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } character
            || character.Level < rules.MinimumLevel)
            return new(null, false, false);
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not { } season)
            return new(null, false, false);

        var state = await ReadNativeProgressAsync(player.AccountId, season, ct).ConfigureAwait(false);
        var before = await ViewAsync(player, state, now, ct).ConfigureAwait(false);
        var next = state;
        MaterialConsumptionResult? debit = null;
        ItemDeliveryReceipt? receipt = null;

        if (input.Action == AdventurerTrainingAction.Name && state.Name is null && state.Completions < MaximumCompletions
            && input.Name is { Length: >= 1 and <= 8 } name && name.All(char.IsLetterOrDigit))
            next = state with
            {
                Name = name,
                VisitOnlineSeconds = 0,
                Points = state.DailyPointsPending ? AddPoints(state.Points, 3) : state.Points,
                DailyPointsPending = false,
            };
        else if (input.Action == AdventurerTrainingAction.Restart && before.Age == 20 && state.Completions < MaximumCompletions)
            next = state with { Name = null, Experience = 0, Mood = 10, Work = 0, Hobbies = 0, Vacations = 0,
                VisitOnlineSeconds = 0, Vacation = null, Affinity = new ushort[11] };
        else if (before.Age is > 0 and < 20)
        {
            switch (input.Action)
            {
                case AdventurerTrainingAction.Work when before.Age >= 5 && state.Points >= 3 && state.Mood >= 1
                    && input.Lane is >= 1 and <= 10:
                    next = AddExperience(state with { Work = state.Work + 1, Points = state.Points - 3,
                        Mood = Math.Max(0, state.Mood - 2), Affinity = IncreasedAffinity(state, input.Lane) }, 10);
                    receipt = await delivery.GrantToInventoryAsync(player.AccountId, player.CharacterId, [new(CoinItemId, 1)],
                        season.Title, ct, mailOverflow: true).ConfigureAwait(false);
                    break;
                case AdventurerTrainingAction.Hobby when state.Points >= 1 && before.CarriedCoins >= 1:
                    var coin = (await CoinStacksAsync(player, now, ct).ConfigureAwait(false)).First();
                    debit = await materials.ConsumeAsync(player, [new(coin.BusinessSlot!.Value, coin.Snapshot.ItemId, 1)], ct)
                        .ConfigureAwait(false);
                    if (debit.Success)
                        next = AddExperience(state with { Hobbies = state.Hobbies + 1, Points = state.Points - 1,
                            Mood = Math.Min(10, state.Mood + 3), Affinity = IncreasedAffinity(state, 0) }, 3);
                    break;
                case AdventurerTrainingAction.Visit when state.VisitOnlineSeconds >= VisitInterval:
                    next = AddExperience(state with { VisitOnlineSeconds = 0 }, 1);
                    break;
            }
        }

        if (ReferenceEquals(state, next)) return new(before, false, false);
        return await SaveActionAsync(player, season, before.Age, next, now, ct, debit?.Debits, receipt).ConfigureAwait(false);
    }

    private async ValueTask<AdventurerTrainingResult> SaveActionAsync(SelectedSessionIdentity player, EventConfiguration season,
        byte oldAge, AdventurerTrainingProgress next, DateTimeOffset now, CancellationToken ct,
        IReadOnlyList<MaterialDebit>? debits = null, ItemDeliveryReceipt? receipt = null)
    {
        var age = NativeAge(next);
        if (oldAge > 0 && age > oldAge)
            next = await AwardGrowthAsync(player, season, oldAge, age, next, now, ct).ConfigureAwait(false);
        if (oldAge < 20 && age == 20)
        {
            var highest = Enumerable.Range(0, next.Affinity.Length).MaxBy(i => next.Affinity[i]);
            var ending = highest == 0 ? 0 : (highest - 1) * 2 + (next.Mood >= 7 ? 1 : 2);
            var endings = new Dictionary<byte, string>(next.Endings);
            endings.TryAdd((byte)ending, next.Name!);
            next = next with { Completions = next.Completions + 1, Endings = endings };
            await SendCompletionAsync(player, season, next, (byte)ending, now, ct).ConfigureAwait(false);
        }

        await progress.SaveAsync(player.AccountId, season.SeasonId, next, ct).ConfigureAwait(false);
        return new(await ViewAsync(player, next, now, ct).ConfigureAwait(false), true, age > oldAge, debits, receipt);
    }

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npc, DateTimeOffset now,
        CancellationToken ct) =>
        npc != IAdventurerTrainingDomainService.ShopNpc
        || runtime.StandingOf(player) is { Area.TownId: AdventurerTrainingEvent.ActivityTown, Area.AreaId: 1 }
            && await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not null;

    public async ValueTask RecordClearAsync(AccountId account, Guid run, int dungeonId, int level,
        DateTimeOffset now, CancellationToken ct)
    {
        if (level < rules.MinimumLevel || await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is null
            || await dungeons.GetAsync(dungeonId, ct).ConfigureAwait(false) is not { } dungeon
            || !DungeonRecommendation.IsRecommended(dungeon, level))
            return;

        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not { } season) return;
        var current = await ReadNativeProgressAsync(account, season, ct).ConfigureAwait(false);
        if (current.Points >= MaximumPoints
            || !await configurations.TryRecordConsumedRunAsync(AdventurerTrainingEvent.Definition.EventId,
                season.SeasonId, account, run, ct).ConfigureAwait(false)) return;
        await progress.SaveAsync(account, season.SeasonId, current with { Points = AddPoints(current.Points, 2) }, ct)
            .ConfigureAwait(false);
    }

    public async ValueTask<bool> RecordOnlineAsync(SelectedSessionIdentity player, DateTimeOffset now, CancellationToken ct)
    {
        if (!sessions.IsInWorld(player) || await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is null
            || await characters.Get(player.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is not { } character
            || character.Level < rules.MinimumLevel)
            return false;

        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (!sessions.IsInWorld(player) || await TrainingSeasonAsync(now, ct).ConfigureAwait(false) is not { } season)
            return false;
        var current = await ReadNativeProgressAsync(player.AccountId, season, ct).ConfigureAwait(false);
        var seconds = now.ToUnixTimeSeconds();
        if (seconds <= current.OnlineSampleAt) return false;
        var session = $"{player.ConnectionId.Value}:{player.ConnectionGeneration}";
        var delta = seconds - current.OnlineSampleAt;
        var creditedSeconds = current.OnlineSession == session && delta <= 45 ? (int)delta : 0;
        var elapsed = current.OnlineSeconds + creditedSeconds;
        var earned = elapsed >= 1200 && current.Points < MaximumPoints;
        await progress.SaveAsync(player.AccountId, season.SeasonId, current with
        {
            OnlineSession = session,
            OnlineSampleAt = seconds,
            OnlineSeconds = elapsed % 1200,
            Points = current.Points + (earned ? 1 : 0),
            VisitOnlineSeconds = current.Name is not null && current.Experience < AgeThresholds[^1]
                ? Math.Min(VisitInterval, current.VisitOnlineSeconds + creditedSeconds) : 0,
        }, ct).ConfigureAwait(false);
        return earned;
    }

    private async ValueTask<EventConfiguration?> TrainingSeasonAsync(DateTimeOffset at, CancellationToken ct) =>
        await events.IsOpenAsync<AdventurerTrainingEvent>(at, ct).ConfigureAwait(false)
            ? await configurations.ConfigurationAsync(AdventurerTrainingEvent.Definition.EventId, ct).ConfigureAwait(false) : null;

    private async ValueTask<AdventurerTrainingProgress> ReadNativeProgressAsync(AccountId account,
        EventConfiguration season, CancellationToken ct)
    {
        var saved = await progress.ReadAsync(account, season.SeasonId, ct).ConfigureAwait(false);
        return saved switch
        {
            null => new() { NativeRules = true },
            { NativeRules: true } => saved,
            _ => saved with { NativeRules = true, Experience = AgeThresholds[Math.Clamp(saved.Experience / 4, 0, 19)],
                Points = 0 },
        };
    }

    private async ValueTask<AdventurerTrainingState> ViewAsync(SelectedSessionIdentity player,
        AdventurerTrainingProgress state, DateTimeOffset now, CancellationToken ct) =>
        new(state, NativeAge(state), (await CoinStacksAsync(player, now, ct).ConfigureAwait(false)).Sum(item => item.Count));

    private async ValueTask<ItemReference[]> CoinStacksAsync(SelectedSessionIdentity player, DateTimeOffset at,
        CancellationToken ct)
    {
        var legacy = await carried.FindCarriedItemsAsync(player.CharacterId, LegacyCoinItemId, ct).ConfigureAwait(false);
        var primary = await carried.FindCarriedItemsAsync(player.CharacterId, CoinItemId, ct).ConfigureAwait(false);
        return (legacy ?? []).Concat(primary ?? [])
            .Where(item => item.BusinessSlot is { } slot && slot.Space.IsCarriedItemSpace() && item.IsPile
                && !item.Snapshot.IsMirror && item.Snapshot.EquipmentLockId == 0 && item.Snapshot.SortLockFlag == 0
                && !item.Snapshot.Lifetime.IsExpired(at)).ToArray();
    }

    private static int AddPoints(int points, int earned) => Math.Min(MaximumPoints, points + earned);

    private static AdventurerTrainingProgress AddExperience(AdventurerTrainingProgress state, int experience) =>
        state with { Experience = Math.Min(AgeThresholds[^1], state.Experience + experience) };

    private static byte NativeAge(AdventurerTrainingProgress state) =>
        state.Name is null ? (byte)0 : (byte)AgeThresholds.Count(threshold => state.Experience >= threshold);

    private static ushort[] IncreasedAffinity(AdventurerTrainingProgress state, int index)
    {
        var affinity = (ushort[])state.Affinity.Clone();
        if (affinity[index] < ushort.MaxValue) affinity[index]++;
        return affinity;
    }
}
