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
    ICharacterBusinessInventoryDomainService inventory, IItemDeliveryDomainService delivery, GrowthEquipmentRuleService rules,
    IDailyResetRuleService days, ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService runtime,
    ICharacterActivityQuery activities, ICharacterDailyCounterTable counters)
    : IGrowthEquipmentDomainService
{
    private static readonly GrowthEquipmentResult Refused = new(false);
    private static int EventId => GrowthEquipmentEvent.Definition.EventId;

    public async ValueTask<GrowthEquipmentState?> StateAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } c) return null;
        var saved = await progress.FindAsync(c.SeasonId, session.AccountId, ct).ConfigureAwait(false);
        if (saved is null)
            return new(GrowthEquipmentParticipation.Unclaimed, 0, 0, false, false);
        return saved.ItemUid > 0 && saved.Character == session.CharacterId
            ? new(GrowthEquipmentParticipation.Registered, saved.Points, ClearsToday(saved, now), saved.Reinforced, saved.Permanent)
            : new(GrowthEquipmentParticipation.Restricted, 0, 0, false, false);
    }

    public async ValueTask<GrowthEquipmentResult> ActAsync(SelectedSessionIdentity session, GrowthEquipmentAction action,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session)) return Refused;
        if (action != GrowthEquipmentAction.Claim
            && (runtime.StandingOf(session) is null || activities.Of(session) != CharacterActivity.None)) return Refused;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } c) return Refused;
        var saved = await progress.FindAsync(c.SeasonId, session.AccountId, ct).ConfigureAwait(false);
        if (action == GrowthEquipmentAction.Claim)
            return saved is null ? await ClaimAsync(session, c, now, ct).ConfigureAwait(false) : Refused;
        if (saved is null || saved.ItemUid == 0 || saved.Character != session.CharacterId || saved.Permanent) return Refused;

        var cost = action switch
        {
            GrowthEquipmentAction.Reinforce when !saved.Reinforced => GrowthEquipmentRuleService.ReinforcementCost,
            GrowthEquipmentAction.MakePermanent when saved.Reinforced => GrowthEquipmentRuleService.PointLimit,
            _ => 0,
        };
        if (cost == 0 || saved.Points < cost) return Refused;
        // A template replacement needs the normal carried-slot clear/fill projection.
        var bag = inventory.GetStore(session.CharacterId, BusinessInventoryStoreKind.Item)
            .GetContainer(BusinessInventorySpace.CarriedEquipment, isDefault: true);
        var carried = (await bag.GetAllAsync(ct).ConfigureAwait(false)).FirstOrDefault(
            item => IsRegistered(item.Snapshot, saved.ItemUid, now));
        if (carried is null) return Refused;
        var slot = new BusinessSlot(BusinessInventorySpace.CarriedEquipment, carried.SlotIndex);
        var piece = await equipment.Of(session.CharacterId).FindAtAsync(slot, ct).ConfigureAwait(false);
        if (piece is null || piece.ItemUid != saved.ItemUid) return Refused;

        var permanent = action == GrowthEquipmentAction.MakePermanent;
        var updated = permanent
            ? await piece.TransformAsync(GrowthEquipmentRuleService.PermanentWeaponFor(carried.Snapshot.ItemId),
                item => item with { ExpireTime = 0 }, ct).ConfigureAwait(false)
            : await piece.SetReinforcementLevelAsync(Math.Max(GrowthEquipmentRuleService.ReinforcementLevel,
                carried.Snapshot.ReinforcementLevel), ct).ConfigureAwait(false);
        await progress.UpdateAsync(c.SeasonId, session.AccountId, saved with
        {
            Points = saved.Points - cost, Reinforced = true, Permanent = permanent,
        }, ct).ConfigureAwait(false);
        return new(true, Slot: slot, UpdatedItem: updated.Snapshot, ReplacedTemplate: permanent);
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
            || await progress.FindAsync(c.SeasonId, account, ct).ConfigureAwait(false) is not { Permanent: false } saved
            || saved.ItemUid == 0 || saved.Character != character || saved.Points >= GrowthEquipmentRuleService.PointLimit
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
            || await progress.FindAsync(c.SeasonId, account, ct).ConfigureAwait(false) is not { ItemUid: > 0, Permanent: false } saved
            || saved.Character != character)
            return null;
        return (c.SeasonId, saved);
    }

    private async ValueTask<GrowthEquipmentResult> ClaimAsync(SelectedSessionIdentity session, EventConfiguration c,
        DateTimeOffset now, CancellationToken ct)
    {
        await delivery.GrantByMailAsync(session.AccountId, session.CharacterId,
            [new(GrowthEquipmentRuleService.WeaponBox, 1)], c.Title, ct,
            options: new(c.EndsAt, $"growth-equipment:{c.SeasonId}:{session.AccountId.Value}")).ConfigureAwait(false);
        await progress.AddAsync(c.SeasonId, session.AccountId,
            new(session.CharacterId, 0, 0, days.PeriodDay(now).DayNumber, 0, false, false), ct).ConfigureAwait(false);
        return new(true);
    }

    public async ValueTask<GrowthEquipmentBoxOpening> PrepareBoxOpeningAsync(SelectedSessionIdentity session,
        ItemLifetime lifetime, DateTimeOffset now, CancellationToken ct)
    {
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { EndsAt: { } end } configuration
            || lifetime.IsPermanent || lifetime.Deadline != end.ToUnixTimeSeconds()
            || await progress.FindAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false) is not { ItemUid: 0 })
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "No issued growth weapon box for this season.");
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

    private static bool IsRegistered(ItemSnapshot item, int uid, DateTimeOffset now) =>
        item.ItemUid?.Value == uid && GrowthEquipmentRuleService.IsTemporaryWeapon(item.ItemId)
        && !item.Lifetime.IsPermanent && item.Lifetime.Deadline > now.ToUnixTimeSeconds();
}
