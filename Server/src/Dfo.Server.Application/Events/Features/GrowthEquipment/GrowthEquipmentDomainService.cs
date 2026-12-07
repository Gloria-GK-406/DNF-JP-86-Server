using System.Globalization;
using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthEquipmentDomainService(IEventPersistence configurations, IEventManagementDomainService events,
    IGrowthEquipmentPersistence progress, IEquipmentDomainService equipment,
    IBusinessInventorySlotDomainService slots, IItemLifecycleDomainService lifecycle, IItemDeliveryDomainService delivery,
    ICharacterItemUseDomainService itemUse,
    GrowthEquipmentRuleService rules, IDailyResetRuleService days, ISelectedSessionDomainService sessions,
    ICharacterDailyCounterTable counters, IOnlineCharacterRuntimeDomainService runtime, ICharacterActivityQuery activities)
    : IGrowthEquipmentDomainService
{
    private static int EventId => GrowthEquipmentEvent.Definition.EventId;

    public async ValueTask<GrowthEquipmentState?> StateAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } c) return null;
        var saved = await progress.FindAsync(c.SeasonId, session.AccountId, ct).ConfigureAwait(false);
        if (saved is null)
            return new(GrowthEquipmentParticipation.Unclaimed, 0, 0, false, false);
        return saved.ItemUid is not null && saved.Character == session.CharacterId
            ? new(GrowthEquipmentParticipation.Registered, saved.Points, ClearsToday(saved, now), saved.Reinforced, saved.Permanent)
            : new(GrowthEquipmentParticipation.Restricted, 0, 0, false, false);
    }

    public async ValueTask<bool> ActAsync(SelectedSessionIdentity session, GrowthEquipmentAction action,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session)) return false;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } c) return false;
        var saved = await progress.FindAsync(c.SeasonId, session.AccountId, ct).ConfigureAwait(false);
        if (action == GrowthEquipmentAction.Claim)
            return saved is null && await ClaimAsync(session, c, now, ct).ConfigureAwait(false);
        if (saved is null || saved.ItemUid is null || saved.Character != session.CharacterId) return false;

        var (coupon, cost) = action switch
        {
            GrowthEquipmentAction.Reinforce when !saved.Reinforced =>
                (GrowthEquipmentRuleService.ReinforcementCoupon, GrowthEquipmentRuleService.ReinforcementCost),
            GrowthEquipmentAction.MakePermanent when !saved.Permanent =>
                (GrowthEquipmentRuleService.PermanentCoupon, GrowthEquipmentRuleService.PointLimit),
            _ => (0, 0),
        };
        if (cost == 0 || saved.Points < cost) return false;

        await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [new(coupon, 1)], c.Title, ct,
            options: new(c.EndsAt, $"growth-equipment:{c.SeasonId}:{session.AccountId.Value}:{coupon}")).ConfigureAwait(false);
        await progress.UpdateAsync(c.SeasonId, session.AccountId, saved with
        {
            Points = saved.Points - cost,
            Reinforced = saved.Reinforced || action == GrowthEquipmentAction.Reinforce,
            Permanent = saved.Permanent || action == GrowthEquipmentAction.MakePermanent,
        }, ct).ConfigureAwait(false);
        return true;
    }

    public ValueTask<bool> CanUseReinforcementCouponAsync(SelectedSessionIdentity session, ItemSnapshot weapon,
        ItemLifetime couponLifetime, DateTimeOffset now, CancellationToken ct) =>
        CanUseCouponAsync(session, weapon, couponLifetime, now, GrowthEquipmentAction.Reinforce, ct);

    public async ValueTask<OpeningInventoryReceipt> UsePermanentCouponAsync(SelectedSessionIdentity session, BusinessSlot sourceSlot,
        BusinessSlot targetSlot, DateTimeOffset now, CancellationToken ct)
    {
        if (sourceSlot.Space is not (BusinessInventorySpace.Consumable or BusinessInventorySpace.QuickSlot)
            || targetSlot.Space is not (BusinessInventorySpace.CarriedEquipment or BusinessInventorySpace.QuickSlot)
            || sourceSlot == targetSlot)
            throw new OpeningRejectedException(OpeningRejection.InvalidRequest, "Invalid growth coupon slots.");
        var source = slots.Find(session.CharacterId, sourceSlot);
        var coupon = source is null ? null : await source.Container.GetAsync(sourceSlot.Index, ct).ConfigureAwait(false);
        if (source is null || coupon is not
            { ItemId: GrowthEquipmentRuleService.PermanentCoupon, IsPile: true, Count: > 0, Snapshot: { EquipmentLockId: 0, SortLockFlag: 0 } }
            || await itemUse.CanUseAsync(session.CharacterId, coupon.ItemId, ct).ConfigureAwait(false) != ItemUsability.Allowed)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Missing growth duration coupon.");
        var target = await equipment.Of(session.CharacterId).FindAtAsync(targetSlot, ct).ConfigureAwait(false);
        if (target is null)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Missing growth weapon.");
        var weapon = (await target.ReadAsync(ct).ConfigureAwait(false)).Snapshot;
        if (!await CanUseCouponAsync(session, weapon, coupon.Snapshot.Lifetime, now, GrowthEquipmentAction.MakePermanent, ct)
                .ConfigureAwait(false))
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "The registered weapon must still be temporary.");

        var remaining = await ItemContainerOperations.ConsumeAsync(source.Container, coupon, 1, lifecycle, ct).ConfigureAwait(false);
        var updated = await target.TransformAsync(GrowthEquipmentRuleService.PermanentWeaponFor(weapon.ItemId),
            item => item with { ExpireTime = 0 }, ct).ConfigureAwait(false);
        return new(session,
            remaining == 0
                ? [new(targetSlot, updated.Snapshot.ItemUid, updated.Snapshot)]
                : [new(sourceSlot, coupon.Snapshot.ItemUid, coupon.Snapshot with { Count = remaining }),
                    new(targetSlot, updated.Snapshot.ItemUid, updated.Snapshot)],
            remaining == 0 ? [sourceSlot] : [], [], now) { Replaced = [targetSlot] };
    }

    private async ValueTask<bool> CanUseCouponAsync(SelectedSessionIdentity session, ItemSnapshot weapon,
        ItemLifetime couponLifetime, DateTimeOffset now, GrowthEquipmentAction action, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session) || runtime.StandingOf(session) is null || activities.Of(session) != CharacterActivity.None
            || weapon.IsMirror || weapon is not { EquipmentLockId: 0, SortLockFlag: 0 }
            || couponLifetime.IsPermanent || couponLifetime.IsExpired(now))
            return false;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        return await ActiveAsync(now, ct).ConfigureAwait(false) is { EndsAt: { } end } c
            && couponLifetime.Deadline == end.ToUnixTimeSeconds()
            && await progress.FindAsync(c.SeasonId, session.AccountId, ct).ConfigureAwait(false) is { } saved
            && saved.Character == session.CharacterId && IsRegistered(weapon, saved.ItemUid, now)
            && (action == GrowthEquipmentAction.Reinforce
                ? saved.Reinforced && GrowthEquipmentRuleService.IsPermanentWeapon(weapon.ItemId)
                : saved.Permanent && GrowthEquipmentRuleService.IsTemporaryWeapon(weapon.ItemId));
    }

    public async ValueTask<bool> RecordClearAsync(AccountId account, CharacterId character, DungeonRunState run,
        int level, DateTimeOffset now, CancellationToken ct)
    {
        if (run.RunId.Value == Guid.Empty || !run.ClearOpen
            || run.Layout is not { IsPractice: false, ConsumesFatigue: true, Mode.Kind: DungeonRunKind.Ordinary }
            || !run.ClearParticipants.Any(member => member.CharacterId == character && member.AccountId == account)
            || !await events.IsOpenAsync<GrowthEquipmentEvent>(now, ct).ConfigureAwait(false)) return false;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } c
            || await progress.FindAsync(c.SeasonId, account, ct).ConfigureAwait(false) is not { } saved
            || RewardsClaimed(saved)
            || saved.ItemUid is null || saved.Character != character || saved.Points >= GrowthEquipmentRuleService.PointLimit
            || ClearsToday(saved, now) >= GrowthEquipmentRuleService.DailyLimit
            || !await rules.RecommendedAsync(run.Layout.DungeonId, level, ct).ConfigureAwait(false)
            || await equipment.Of(character).FindAtAsync(EquipmentGrowthDomainService.WeaponSlot, ct).ConfigureAwait(false) is not { } worn
            || !IsRegistered((await worn.ReadAsync(ct).ConfigureAwait(false)).Snapshot, saved.ItemUid, now)
            || !await configurations.TryRecordConsumedRunAsync(EventId, c.SeasonId, account, run.RunId.Value, ct).ConfigureAwait(false))
            return false;

        await progress.UpdateAsync(c.SeasonId, account, saved with
        {
            Points = Math.Min(GrowthEquipmentRuleService.PointLimit, saved.Points + GrowthEquipmentEvent.Parameters(c).PointsPerClear),
            Day = days.PeriodDay(now).DayNumber,
            DailyClears = ClearsToday(saved, now) + 1,
        }, ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask RecordLoginAsync(AccountId account, CharacterId character, DateTimeOffset now, CancellationToken ct)
    {
        if (await ScoringProgressAsync(account, character, now, ct).ConfigureAwait(false) is not { } eligible)
            return;
        var (season, saved) = eligible;
        var key = $"event.growth-equipment.login:{season}";
        var period = days.PeriodDay(now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (await counters.FindClaimedPeriodAsync(character, key, ct).ConfigureAwait(false) == period)
            return;
        await counters.ClaimAsync(character, key, period, ct).ConfigureAwait(false);
        if (saved.Points < GrowthEquipmentRuleService.PointLimit)
            await progress.UpdateAsync(season, account, saved with { Points = saved.Points + 1 }, ct).ConfigureAwait(false);
    }

    public async ValueTask<bool> RecordLevelGainAsync(AccountId account, CharacterId character, int levels,
        DateTimeOffset now, CancellationToken ct)
    {
        if (levels <= 0 || await ScoringProgressAsync(account, character, now, ct).ConfigureAwait(false) is not { } eligible)
            return false;
        var (season, saved) = eligible;
        var points = (int)Math.Min(GrowthEquipmentRuleService.PointLimit, saved.Points + levels * 10L);
        if (points == saved.Points) return false;
        await progress.UpdateAsync(season, account, saved with { Points = points }, ct).ConfigureAwait(false);
        return true;
    }

    private async ValueTask<(string Season, GrowthEquipmentProgress Progress)?> ScoringProgressAsync(
        AccountId account, CharacterId character, DateTimeOffset now, CancellationToken ct)
    {
        if (!await events.IsOpenAsync<GrowthEquipmentEvent>(now, ct).ConfigureAwait(false)) return null;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } c
            || await progress.FindAsync(c.SeasonId, account, ct).ConfigureAwait(false) is not { ItemUid: not null } saved
            || saved.Character != character || RewardsClaimed(saved))
            return null;
        return (c.SeasonId, saved);
    }

    private async ValueTask<bool> ClaimAsync(SelectedSessionIdentity session, EventConfiguration c,
        DateTimeOffset now, CancellationToken ct)
    {
        await delivery.GrantByMailAsync(session.AccountId, session.CharacterId,
            [new(GrowthEquipmentRuleService.WeaponBox, 1)], c.Title, ct,
            options: new(c.EndsAt, $"growth-equipment:{c.SeasonId}:{session.AccountId.Value}")).ConfigureAwait(false);
        await progress.AddAsync(c.SeasonId, session.AccountId,
            new(session.CharacterId, null, 0, days.PeriodDay(now).DayNumber, 0, false, false), ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<GrowthEquipmentBoxOpening> PrepareBoxOpeningAsync(SelectedSessionIdentity session,
        ItemLifetime lifetime, DateTimeOffset now, CancellationToken ct)
    {
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { EndsAt: { } end } configuration
            || lifetime.IsPermanent || lifetime.Deadline != end.ToUnixTimeSeconds()
            || await progress.FindAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false) is not { ItemUid: null } issued
            || issued.Character != session.CharacterId)
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "No growth weapon box was issued to this character for this season.");
        return new(configuration.SeasonId, lifetime.Deadline, now);
    }

    public async ValueTask RegisterOpenedWeaponAsync(SelectedSessionIdentity session, GrowthEquipmentBoxOpening opening,
        ItemSnapshot weapon, CancellationToken ct)
    {
        if (weapon.ItemUid is not { } uid || !GrowthEquipmentRuleService.IsTemporaryWeapon(weapon.ItemId)
            || weapon.Lifetime.Deadline != opening.Deadline
            || !await progress.TryBindWeaponAsync(opening.SeasonId, session.AccountId, session.CharacterId, uid, ct).ConfigureAwait(false))
            throw new OpeningRejectedException(OpeningRejection.StateChanged, "The selected growth weapon could not be registered.");
        // The character is already in the game when they open the first box.
        await RecordLoginAsync(session.AccountId, session.CharacterId, opening.At, ct).ConfigureAwait(false);
    }

    private async ValueTask<EventConfiguration?> ActiveAsync(DateTimeOffset now, CancellationToken ct) =>
        await events.IsOpenAsync<GrowthEquipmentEvent>(now, ct).ConfigureAwait(false)
            ? await configurations.ConfigurationAsync(EventId, ct).ConfigureAwait(false) : null;

    private int ClearsToday(GrowthEquipmentProgress saved, DateTimeOffset now) =>
        saved.Day == days.PeriodDay(now).DayNumber ? saved.DailyClears : 0;

    private static bool RewardsClaimed(GrowthEquipmentProgress saved) => saved.Reinforced && saved.Permanent;

    private static bool IsRegistered(ItemSnapshot item, ItemIdentity? uid, DateTimeOffset now) =>
        uid is not null && item.ItemUid == uid && (item.Lifetime.IsPermanent
            ? GrowthEquipmentRuleService.IsPermanentWeapon(item.ItemId)
            : GrowthEquipmentRuleService.IsTemporaryWeapon(item.ItemId) && !item.Lifetime.IsExpired(now));
}
