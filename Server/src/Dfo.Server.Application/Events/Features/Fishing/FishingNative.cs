using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed partial class FishingDomainService
{
    private static readonly int[] Milestones = [900, 1800, 3600];
    private static readonly int[] BaitAmounts = [15, 10, 5];

    public async ValueTask<ItemDeliveryReceipt?> GrantStarterAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (!rules.Native || !sessions.IsInWorld(session) || !await MeetsNativeLevelAsync(session, ct).ConfigureAwait(false))
            return null;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await NativeSeasonAsync(now, ct).ConfigureAwait(false) is not { } season) return null;
        var day = reset.PeriodDay(now);
        var state = await days.GetNativeAsync(session.AccountId, season.SeasonId, day, ct).ConfigureAwait(false);
        var next = Sample(state, session, season.Revision, now);
        if (state.StarterGranted)
        {
            if (next != state) await days.SaveNativeAsync(session.AccountId, season.SeasonId, day, next, ct).ConfigureAwait(false);
            return null;
        }

        var reward = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId,
            [.. FishingRules.Baits.Select(item => new ItemDeliveryGrant(item, 1))], "每日钓鱼鱼饵", ct, mailOverflow: true,
            new(MailDeliveryKey: $"fishing-starter:{season.SeasonId}:{session.AccountId.Value}:{day.DayNumber}")).ConfigureAwait(false);
        await days.SaveNativeAsync(session.AccountId, season.SeasonId, day, next with { StarterGranted = true }, ct).ConfigureAwait(false);
        return reward;
    }

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, int? shopId,
        DateTimeOffset now, CancellationToken ct)
    {
        if (npcId != FishingTownNpcRuleService.MerchantNpcId && shopId != FishingTownNpcRuleService.MerchantShopId)
            return true;
        if (npcId != FishingTownNpcRuleService.MerchantNpcId || (shopId.HasValue && shopId != FishingTownNpcRuleService.MerchantShopId))
            return false;
        return runtime.StandingOf(session) is { Area: { TownId: FishingTownNpcRuleService.TownId, AreaId: FishingTownNpcRuleService.AreaId, Instance: 0 } }
            && await NativeSeasonAsync(now, ct).ConfigureAwait(false) is not null
            && await MeetsNativeLevelAsync(session, ct).ConfigureAwait(false);
    }

    public async ValueTask<FishingBaitView?> ReadBaitAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (await NativeSeasonAsync(now, ct).ConfigureAwait(false) is not { } season
            || !await MeetsNativeLevelAsync(session, ct).ConfigureAwait(false))
            return null;
        var state = await days.GetNativeAsync(session.AccountId, season.SeasonId, reset.PeriodDay(now), ct).ConfigureAwait(false);
        return View(Sample(state, session, season.Revision, now));
    }

    public async ValueTask<bool> SampleOnlineAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (!rules.Native || !sessions.IsInWorld(session)
            || !await MeetsNativeLevelAsync(session, ct).ConfigureAwait(false))
            return false;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (!sessions.IsInWorld(session) || await NativeSeasonAsync(now, ct).ConfigureAwait(false) is not { } season)
            return false;
        var day = reset.PeriodDay(now);
        var before = await days.GetNativeAsync(session.AccountId, season.SeasonId, day, ct).ConfigureAwait(false);
        var next = Sample(before, session, season.Revision, now);
        if (next == before) return false;
        await days.SaveNativeAsync(session.AccountId, season.SeasonId, day, next, ct).ConfigureAwait(false);
        return before.SampleSession is null || View(next).Ready != View(before).Ready;
    }

    public async ValueTask<(FishingBaitView? View, ItemDeliveryReceipt? Reward)> ClaimNativeBaitAsync(
        SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (!rules.Native || !sessions.IsInWorld(session)
            || !await MeetsNativeLevelAsync(session, ct).ConfigureAwait(false))
            return (null, null);
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await NativeSeasonAsync(now, ct).ConfigureAwait(false) is not { } season)
            return (null, null);

        var day = reset.PeriodDay(now);
        var before = await days.GetNativeAsync(session.AccountId, season.SeasonId, day, ct).ConfigureAwait(false);
        var state = Sample(before, session, season.Revision, now);
        var view = View(state);
        if (!view.Ready) return (view, null);
        var next = state with { Claimed = state.Claimed + 1 };
        var reward = await Grant(session, FishingRules.Baits[state.Claimed], BaitAmounts[state.Claimed], ct).ConfigureAwait(false);
        await days.SaveNativeAsync(session.AccountId, season.SeasonId, day, next, ct).ConfigureAwait(false);
        return (View(next), reward);
    }

    public async ValueTask<FishingPondResult?> FishNativeAsync(SelectedSessionIdentity session, BusinessSlot slot, bool automatic,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!rules.Native || !sessions.IsInWorld(session)
            || runtime.StandingOf(session) is not { Area: { TownId: FishingTownNpcRuleService.TownId, AreaId: FishingTownNpcRuleService.AreaId, Instance: 0 } }
            || admission.Conflict(ActivityAdmission.Fishing, session) is not null
            || !slot.Space.IsCarriedItemSpace() || !await MeetsNativeLevelAsync(session, ct).ConfigureAwait(false))
            return null;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await NativeSeasonAsync(now, ct).ConfigureAwait(false) is not { } season) return null;
        var day = reset.PeriodDay(now);
        var state = await days.GetNativeAsync(session.AccountId, season.SeasonId, day, ct).ConfigureAwait(false);
        // The client emits this request when its animation ends; there is no independent cast request.
        if (state.LastCatch is { } last && (now - last).TotalSeconds < rules.WaitSeconds)
            return null;
        var container = inventory.GetStore(session.CharacterId, BusinessInventoryOwnership.StoreOf(slot.Space))
            .FindContainer(slot.Space);
        var bait = container is null ? null : await container.GetAsync(slot.Index, ct).ConfigureAwait(false);
        if (bait is not { IsPile: true, Count: > 0 } || bait.Snapshot.Lifetime.IsExpired(now)
            || bait.Snapshot.IsMirror || bait.Snapshot.EquipmentLockId != 0 || bait.Snapshot.SortLockFlag != 0)
            return null;
        var tier = FishingRules.NativeBaits.ToList().IndexOf(bait.Snapshot.ItemId);
        if (tier < 0) return null;

        if (await pondRewards.ReadAsync(tier, ct).ConfigureAwait(false) is not { } pool)
            return null;
        var debit = await materials.ConsumeAsync(session, [new(slot, bait.Snapshot.ItemId, 1)], ct).ConfigureAwait(false);
        if (!debit.Success) return null;
        var reward = await delivery.GrantToInventoryAsync(session.AccountId, session.CharacterId,
            pondRewards.Draw(pool), "钓鱼", ct,
            mailOverflow: false, ItemDeliveryOptions.FullInventory).ConfigureAwait(false);
        await days.SaveNativeAsync(session.AccountId, season.SeasonId, day, state with { LastCatch = now }, ct).ConfigureAwait(false);
        var remaining = await inventory.FindCarriedItemsAsync(session.CharacterId, bait.ItemId, ct).ConfigureAwait(false) ?? [];
        var baitSlots = remaining.Where(item => item.BusinessSlot.HasValue)
            .Select(item => new FishingBaitSlot(item.BusinessSlot!.Value, item.Snapshot.ToCore())).ToArray();
        return new(bait.ItemId, debit.Debits.Single(), reward, baitSlots);
    }

    private async ValueTask<EventConfiguration?> NativeSeasonAsync(DateTimeOffset at, CancellationToken ct) =>
        rules.Native && await events.IsOpenAsync<FishingEvent>(at, ct).ConfigureAwait(false)
            ? await configurations.ConfigurationAsync(FishingEvent.Definition.EventId, ct).ConfigureAwait(false)
            : null;

    private async ValueTask<bool> MeetsNativeLevelAsync(SelectedSessionIdentity session, CancellationToken ct) =>
        await characters.Get(session.CharacterId).ProgressAsync(ct).ConfigureAwait(false) is { } character
        && character.Level >= rules.MinimumLevel;

    private FishingNativeDay Sample(FishingNativeDay state, SelectedSessionIdentity session, long revision, DateTimeOffset now)
    {
        if (state.Claimed >= Milestones.Length) return state;
        var seconds = now.ToUnixTimeSeconds();
        if (seconds <= state.SampleAt) return state;
        var key = $"{instanceId:N}:{revision}:{session.ConnectionId.Value}:{session.ConnectionGeneration}";
        var delta = seconds - state.SampleAt;
        var credited = state.SampleSession == key && delta <= 30 ? (int)delta : 0;
        return state with { SampleSession = key, SampleAt = seconds, OnlineSeconds = Math.Min(3600, state.OnlineSeconds + credited) };
    }

    private static FishingBaitView View(FishingNativeDay state)
    {
        if (state.Claimed >= Milestones.Length) return new(false, 0, -1);
        var start = state.Claimed == 0 ? 0 : Milestones[state.Claimed - 1];
        var elapsed = Math.Clamp(state.OnlineSeconds - start, 0, Milestones[state.Claimed] - start);
        return new(state.OnlineSeconds >= Milestones[state.Claimed], (uint)elapsed, (sbyte)state.Claimed);
    }
}
