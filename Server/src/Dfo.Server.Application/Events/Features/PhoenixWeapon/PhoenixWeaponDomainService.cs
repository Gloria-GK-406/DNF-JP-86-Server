using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using static Dfo.Server.Application.Events.PhoenixWeaponEvent;

namespace Dfo.Server.Application.Events;

internal sealed class PhoenixWeaponDomainService(IEventPersistence configurations, IEventManagementDomainService events,
    IPhoenixWeaponPersistence progress, ICharacterDomainService characters, IEquipmentDomainService equipment,
    IItemDeliveryDomainService delivery, IDailyResetRuleService days,
    ISelectedSessionDomainService sessions, IOnlineCharacterRuntimeDomainService runtime, ICharacterActivityQuery activities,
    PhoenixWeaponRuleService rules, IBusinessInventorySlotDomainService slots, IItemLifecycleDomainService lifecycle)
    : IPhoenixWeaponDomainService
{
    private const byte ClaimLevel = 20;
    private const byte ReinforcementLevel = 30;
    private const byte ExchangeLevel = 15;
    private const byte ReinforcementStep = 3;

    public async ValueTask SendStarterBoxOnEntryAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session) || await ActiveAsync(now, ct).ConfigureAwait(false) is not { EndsAt: { } ends } configuration)
            return;

        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await progress.FindAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false) is not null
            || !await progress.TryRecordStarterAsync(configuration.SeasonId, session.AccountId, session.CharacterId, ct)
                .ConfigureAwait(false))
            return;

        var receipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [new(PhoenixStarterOpening.BoxItemId, 1)],
            "新生之不死鸟武器礼盒", ct,
            new(ends, MailKey(configuration, session.AccountId, "starter"))).ConfigureAwait(false);
        if (receipt.MailedCount != 1 || receipt.MailIds.Count != 1)
            throw new InvalidDataException("Phoenix starter box was not delivered as one mail attachment.");
    }

    public async ValueTask<PhoenixStarterOpening> PrepareStarterOpeningAsync(SelectedSessionIdentity session, int template,
        DateTimeOffset now, CancellationToken ct)
    {
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { EndsAt: { } end } configuration
            || await progress.ReadStarterRecipientAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false) != session.CharacterId
            || await progress.FindAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false) is not null)
            throw new OpeningRejectedException(OpeningRejection.WrongItem, "本期礼盒仅可由收到邮件的角色开启一次。");
        if (!await rules.CanBindStarterWeaponAsync(template, ct).ConfigureAwait(false))
            throw new OpeningRejectedException(OpeningRejection.UnsupportedContent, "未找到配对的凤凰武器模板。");
        return new(configuration.SeasonId, template, checked((int)end.ToUnixTimeSeconds()));
    }

    public ValueTask RegisterStarterWeaponAsync(SelectedSessionIdentity session, PhoenixStarterOpening opening, ItemSnapshot weapon,
        DateTimeOffset now, CancellationToken ct)
    {
        if (weapon.ItemUid is not { } uid || weapon.ItemId != opening.Template || weapon.IsMirror
            || weapon.Lifetime.IsPermanent || weapon.Lifetime.Deadline > opening.Deadline
            || weapon.Lifetime.Deadline <= now.ToUnixTimeSeconds())
            throw new InvalidDataException("Phoenix starter opening did not produce the selected temporary weapon.");

        return progress.SaveAsync(opening.SeasonId, session.AccountId,
            new(session.CharacterId, uid, weapon.ItemId, 0, days.PeriodDay(now).DayNumber, 0, 0, false, false), ct);
    }

    public async ValueTask<PhoenixWeaponPanel?> ReadPanelAsync(SelectedSessionIdentity session, DateTimeOffset now,
        CancellationToken ct)
    {
        return await ActiveAsync(now, ct).ConfigureAwait(false) is { } configuration
            ? await ReadPanelAsync(session, configuration, now, ct).ConfigureAwait(false) : null;
    }

    private async ValueTask<PhoenixWeaponPanel> ReadPanelAsync(SelectedSessionIdentity session,
        EventConfiguration configuration, DateTimeOffset now, CancellationToken ct)
    {
        var character = characters.Get(session.CharacterId);
        var identity = await character.IdentityAsync(ct).ConfigureAwait(false);
        var level = (await character.ProgressAsync(ct).ConfigureAwait(false))?.Level ?? 0;
        var saved = await progress.FindAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false);
        var eligible = identity is not null && level >= ClaimLevel && (saved is null || saved.Character == session.CharacterId);
        var claimed = await progress.ReadClaimedLevelsAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false);
        var claimedClears = await progress.ReadClaimedClearsAsync(configuration.SeasonId, session.AccountId,
            days.PeriodDay(now).DayNumber, ct).ConfigureAwait(false);
        var upgrade = eligible ? await ReadUpgradeStateAsync(configuration, session, saved, now, ct).ConfigureAwait(false)
            : PhoenixUpgradeRewardState.Unavailable;
        return new(eligible, level, identity?.Name ?? [], eligible && saved is not null ? DailyClears(saved, now) : 0,
            eligible ? saved?.Clears ?? 0 : 0, claimed, claimedClears, upgrade);
    }

    private async ValueTask<PhoenixUpgradeRewardState> ReadUpgradeStateAsync(EventConfiguration configuration,
        SelectedSessionIdentity session, PhoenixWeaponProgress? saved, DateTimeOffset now, CancellationToken ct)
    {
        var state = await progress.ReadUpgradeRewardAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false);
        if (state != PhoenixUpgradeRewardState.Unavailable) return state;
        if (saved is not { Exchanged: false } || rules.UpgradeReward() is not { } reward
            || await equipment.Of(session.CharacterId).FindAsync(saved.WeaponIdentity.Value, ct).ConfigureAwait(false) is not { } item)
            return PhoenixUpgradeRewardState.Unavailable;
        var held = (await item.ReadAsync(ct).ConfigureAwait(false)).Snapshot;
        return IsRegistered(held, saved, now) && held.ReinforcementLevel >= reward.RequiredLevel
            ? PhoenixUpgradeRewardState.Available : PhoenixUpgradeRewardState.Unavailable;
    }

    public async ValueTask<bool> ObserveUpgradeRewardAsync(SelectedSessionIdentity session, ItemSnapshot item,
        byte previousLevel, DateTimeOffset now, CancellationToken ct)
    {
        if (item.ItemUid is null || await ActiveAsync(now, ct).ConfigureAwait(false) is not { } active
            || await progress.FindAsync(active.SeasonId, session.AccountId, ct).ConfigureAwait(false) is not { Exchanged: false } saved
            || saved.Character != session.CharacterId || !IsRegistered(item, saved, now)
            || rules.UpgradeReward() is not { } reward || Math.Max(previousLevel, item.ReinforcementLevel) < reward.RequiredLevel)
            return false;
        return await progress.TryAdvanceUpgradeRewardAsync(active.SeasonId, session.AccountId,
            PhoenixUpgradeRewardState.Available, ct).ConfigureAwait(false);
    }

    public async ValueTask<PhoenixLevelRewardResult> ClaimUpgradeRewardAsync(SelectedSessionIdentity session,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!CanOperateInTown(session)) return new(PhoenixLevelRewardOutcome.Ineligible, null);
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } configuration)
            return new(PhoenixLevelRewardOutcome.Ineligible, null);

        var panel = await ReadPanelAsync(session, configuration, now, ct).ConfigureAwait(false);
        if (panel.UpgradeReward == PhoenixUpgradeRewardState.Claimed)
            return new(PhoenixLevelRewardOutcome.AlreadyClaimed, panel);
        if (panel.UpgradeReward != PhoenixUpgradeRewardState.Available
            || await rules.FindDeliverableUpgradeRewardAsync(ct).ConfigureAwait(false) is not { } reward)
            return new(PhoenixLevelRewardOutcome.Ineligible, panel);

        var claimedPanel = panel with { UpgradeReward = PhoenixUpgradeRewardState.Claimed };
        if (!await progress.TryAdvanceUpgradeRewardAsync(configuration.SeasonId, session.AccountId,
                PhoenixUpgradeRewardState.Claimed, ct).ConfigureAwait(false))
            return new(PhoenixLevelRewardOutcome.AlreadyClaimed, claimedPanel);
        var receipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [new(reward.ItemId, 1)],
            configuration.Title, ct, new(MailDeliveryKey: MailKey(configuration, session.AccountId, "upgrade-reward")))
            .ConfigureAwait(false);
        if (receipt.MailedCount != 1 || receipt.MailIds.Count != 1)
            throw new InvalidDataException("Phoenix upgrade reward was not delivered as one mail attachment.");
        return new(PhoenixLevelRewardOutcome.Granted, claimedPanel);
    }

    public async ValueTask<PhoenixLevelRewardResult> ClaimLevelAsync(SelectedSessionIdentity session, int tier,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!CanOperateInTown(session)) return new(PhoenixLevelRewardOutcome.Ineligible, null);

        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } configuration)
            return new(PhoenixLevelRewardOutcome.Ineligible, null);

        var panel = await ReadPanelAsync(session, configuration, now, ct).ConfigureAwait(false);
        if (!panel.Eligible) return new(PhoenixLevelRewardOutcome.Ineligible, panel);
        if (await rules.FindLevelRewardAsync(tier, panel.Level, ct).ConfigureAwait(false) is not { } reward)
            return new(PhoenixLevelRewardOutcome.Ineligible, panel);

        var bit = 1u << tier;
        var claimedPanel = panel with { ClaimedLevels = panel.ClaimedLevels | bit };
        if (!await progress.TryClaimLevelAsync(configuration.SeasonId, session.AccountId, bit, ct).ConfigureAwait(false))
            return new(PhoenixLevelRewardOutcome.AlreadyClaimed, claimedPanel);

        var receipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [new(reward.ItemId, 1)],
            $"不死鸟的恩泽 Lv{reward.RequiredLevel} 达成奖励", ct,
            new(MailDeliveryKey: MailKey(configuration, session.AccountId, $"level-{tier}"))).ConfigureAwait(false);
        if (receipt.MailedCount != 1 || receipt.MailIds.Count != 1)
            throw new InvalidDataException("Phoenix level reward was not delivered as one mail attachment.");
        return new(PhoenixLevelRewardOutcome.Granted, claimedPanel);
    }

    public async ValueTask<PhoenixLevelRewardResult> ClaimClearAsync(SelectedSessionIdentity session, int tier,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!CanOperateInTown(session)) return new(PhoenixLevelRewardOutcome.Ineligible, null);
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } configuration)
            return new(PhoenixLevelRewardOutcome.Ineligible, null);

        var panel = await ReadPanelAsync(session, configuration, now, ct).ConfigureAwait(false);
        if (!panel.Eligible || tier is < 0 or >= IPhoenixWeaponDefinitionSource.ClearTierCount)
            return new(PhoenixLevelRewardOutcome.Ineligible, panel);
        var bit = 1u << tier;
        if ((panel.ClaimedClears & bit) != 0) return new(PhoenixLevelRewardOutcome.AlreadyClaimed, panel);

        var cumulative = tier == IPhoenixWeaponDefinitionSource.ClearTierCount - 1;
        var clears = cumulative ? panel.TotalClears : panel.DailyClears;
        if (await rules.FindClearRewardAsync(tier, clears, ct).ConfigureAwait(false) is not { } reward)
            return new(PhoenixLevelRewardOutcome.Ineligible, panel);

        var day = cumulative ? 0 : days.PeriodDay(now).DayNumber;
        var claimedPanel = panel with { ClaimedClears = panel.ClaimedClears | bit };
        if (!await progress.TryClaimClearAsync(configuration.SeasonId, session.AccountId, day, bit, ct).ConfigureAwait(false))
            return new(PhoenixLevelRewardOutcome.AlreadyClaimed, claimedPanel);

        var receipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [new(reward.ItemId, 1)],
            configuration.Title, ct, new(MailDeliveryKey: MailKey(configuration, session.AccountId, $"clear-{day}-{tier}")))
            .ConfigureAwait(false);
        if (receipt.MailedCount != 1 || receipt.MailIds.Count != 1)
            throw new InvalidDataException("Phoenix clear reward was not delivered as one mail attachment.");
        return new(PhoenixLevelRewardOutcome.Granted, claimedPanel);
    }

    public async ValueTask<PhoenixPermanentResult> RedeemPermanentAsync(SelectedSessionIdentity session, BusinessSlot target,
        BusinessSlot voucher, DateTimeOffset now, CancellationToken ct)
    {
        if (!CanOperateInTown(session) || target.Space != BusinessInventorySpace.CarriedEquipment
            || !voucher.Space.IsCarriedItemSpace() || target == voucher) return new();
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } configuration
            || await progress.FindAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false)
                is not { Permanent: false, Exchanged: false } saved
            || saved.Character != session.CharacterId || saved.Clears < PermanentClears(configuration)
            || await equipment.Of(session.CharacterId).FindAtAsync(target, ct).ConfigureAwait(false) is not { } piece
            || piece.ItemUid != saved.WeaponIdentity.Value)
            return new();

        var held = (await piece.ReadAsync(ct).ConfigureAwait(false)).Snapshot;
        if (!IsRegistered(held, saved, now) || held.EquipmentLockId != 0 || held.SortLockFlag != 0
            || rules.PermanentVoucher() is not { } voucherId
            || slots.Find(session.CharacterId, voucher) is not { } bound
            || await bound.Container.GetAsync(bound.Slot.Index, ct).ConfigureAwait(false) is not { IsPile: true, Count: > 0 } ticket
            || ticket.ItemId != voucherId || ticket.Snapshot.Lifetime.IsExpired(now)
            || ticket.Snapshot.SortLockFlag != 0 || ticket.Snapshot.EquipmentLockId != 0
            || !await rules.CanBindStarterWeaponAsync(saved.TemporaryTemplate, ct).ConfigureAwait(false))
            return new();

        var consumed = await bound.Container.TakeAsync(ticket, 1, ct).ConfigureAwait(false);
        await lifecycle.DeleteItemAsync(consumed, ct).ConfigureAwait(false);
        var permanent = await MakePermanentAsync(configuration, session.AccountId, saved, piece, ct).ConfigureAwait(false);
        var remaining = await bound.Container.GetAsync(bound.Slot.Index, ct).ConfigureAwait(false);
        return new(permanent, remaining?.Snapshot);
    }

    public async ValueTask<bool> ExchangeRequiemAsync(SelectedSessionIdentity session, BusinessSlot target,
        DateTimeOffset now, CancellationToken ct)
    {
        if (!CanOperateInTown(session) || target.Space != BusinessInventorySpace.CarriedEquipment) return false;
        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } configuration
            || await progress.FindAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false)
                is not { Permanent: true, Exchanged: false } saved
            || saved.Character != session.CharacterId
            || await equipment.Of(session.CharacterId).FindAtAsync(target, ct).ConfigureAwait(false) is not { } piece
            || piece.ItemUid != saved.WeaponIdentity.Value)
            return false;

        var held = (await piece.ReadAsync(ct).ConfigureAwait(false)).Snapshot;
        if (!IsRegistered(held, saved, now) || held.EquipmentLockId != 0 || held.SortLockFlag != 0
            || held.ReinforcementLevel != ExchangeLevel) return false;
        await DeliverRequiemAsync(configuration, session, saved, piece, ct).ConfigureAwait(false);
        return true;
    }

    public async ValueTask<PhoenixWeaponResult> ActAsync(SelectedSessionIdentity session, PhoenixWeaponAction action,
        DateTimeOffset now, CancellationToken ct, byte targetReinforcement = 0)
    {
        if (!CanOperateInTown(session))
            return new("请在城镇空闲时操作凤凰武器。");

        if (action != PhoenixWeaponAction.Status)
            await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } configuration)
            return new("凤凰武器活动当前未开放。");

        var saved = await progress.FindAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false);
        if (saved is not null && saved.Character != session.CharacterId)
            return new("本账号的凤凰武器已绑定本期另一位角色，请切换至领取角色。");
        if (saved is null)
        {
            var recipient = await progress.ReadStarterRecipientAsync(configuration.SeasonId, session.AccountId, ct).ConfigureAwait(false);
            return new(recipient == session.CharacterId ? "请查收邮箱并开启本期的不死鸟武器礼盒。"
                : recipient is null ? "请重新进入游戏领取本期不死鸟武器礼盒。"
                : "本期不死鸟武器礼盒已发给本账号另一位角色。");
        }

        var character = characters.Get(session.CharacterId);
        var level = (await character.ProgressAsync(ct).ConfigureAwait(false))?.Level ?? 0;
        if (level < ClaimLevel)
            return new("凤凰武器已登记，20 级起可累计推荐地下城通关。");
        if (action == PhoenixWeaponAction.Status)
            return new(Describe(configuration, saved, now));
        if (saved.Exchanged) return new("本期已寄送镇魂武器礼盒。");

        var piece = await equipment.Of(session.CharacterId).FindAsync(saved.WeaponIdentity.Value, ct).ConfigureAwait(false);
        if (piece is null || piece.Reference.BusinessSlot is not { Space: BusinessInventorySpace.CarriedEquipment } slot)
            return new("请领取附件，并将登记的凤凰武器卸到随身装备栏。");
        var held = await piece.ReadAsync(ct).ConfigureAwait(false);
        if (!IsRegistered(held.Snapshot, saved, now) || held.Snapshot.EquipmentLockId != 0 || held.Snapshot.SortLockFlag != 0)
            return new("凤凰武器不匹配、已到期或已锁定。");

        switch (action)
        {
            case PhoenixWeaponAction.Reinforce:
                if (level < ReinforcementLevel || saved.Clears / ClearsPerReinforcement <= saved.Reinforcements
                    || held.Snapshot.ReinforcementLevel >= ExchangeLevel)
                    return new("强化需达到 30 级、每次消耗三次有效通关的强化资格，最高 +15。");
                var next = (byte)Math.Min(ExchangeLevel, held.Snapshot.ReinforcementLevel + ReinforcementStep);
                if (targetReinforcement != next) return new($"当前强化为 +{held.Snapshot.ReinforcementLevel}，下一档请输入 !phoenix upgrade {next}。");
                var reinforced = await piece.SetReinforcementLevelAsync(next, ct).ConfigureAwait(false);
                await ObserveUpgradeRewardAsync(session, reinforced.Snapshot, held.Snapshot.ReinforcementLevel, now, ct)
                    .ConfigureAwait(false);
                await SaveAsync(configuration, session.AccountId, saved with { Reinforcements = saved.Reinforcements + 1 }, ct)
                    .ConfigureAwait(false);
                return new($"凤凰武器已强化至 +{next}。", slot, reinforced.Snapshot);

            case PhoenixWeaponAction.MakePermanent:
                if (saved.Permanent || saved.Clears < PermanentClears(configuration))
                    return new($"永久化需要累计 {PermanentClears(configuration)} 次有效通关，且每把武器只能转换一次。");
                var permanent = await MakePermanentAsync(configuration, session.AccountId, saved, piece, ct).ConfigureAwait(false);
                return new("凤凰武器已永久化，原强化和打造保留。", slot, permanent, ClearSlot: true);

            case PhoenixWeaponAction.Exchange:
                if (!saved.Permanent || held.Snapshot.ReinforcementLevel != ExchangeLevel)
                    return new("兑换需要 +15 的永久凤凰武器。请确认武器已卸下。");
                await DeliverRequiemAsync(configuration, session, saved, piece, ct).ConfigureAwait(false);
                return new("已使用凤凰武器兑换 +12 镇魂武器礼盒，请查收邮件。", slot, ClearSlot: true);

            default:
                return new("请用 !phoenix 查看操作。");
        }
    }

    public async ValueTask RecordClearAsync(AccountId account, CharacterId character, DungeonRunState run,
        int level, DateTimeOffset now, CancellationToken ct)
    {
        if (level < ClaimLevel || run.RunId.Value == Guid.Empty || !run.ClearOpen
            || run.Layout is not { IsPractice: false, ConsumesFatigue: true, Mode.Kind: DungeonRunKind.Ordinary }
            || !run.ClearParticipants.Any(member => member.CharacterId == character && member.AccountId == account)
            || !await events.IsOpenAsync<PhoenixWeaponEvent>(now, ct).ConfigureAwait(false)) return;

        await configurations.AcquireWriteAsync(ct).ConfigureAwait(false);
        if (await ActiveAsync(now, ct).ConfigureAwait(false) is not { } configuration
            || await progress.FindAsync(configuration.SeasonId, account, ct).ConfigureAwait(false) is not { Exchanged: false } saved
            || saved.Character != character || DailyClears(saved, now) >= DailyLimit
            || !await rules.IsRecommendedAsync(run.Layout.DungeonId, level, ct).ConfigureAwait(false)
            || await equipment.Of(character).FindAsync(saved.WeaponIdentity.Value, ct).ConfigureAwait(false) is not { } registered
            || !IsRegistered((await registered.ReadAsync(ct).ConfigureAwait(false)).Snapshot, saved, now)
            || !await progress.TryRecordRunAsync(Definition.EventId, configuration.SeasonId, account, run.RunId.Value, ct)
                .ConfigureAwait(false)) return;

        await SaveAsync(configuration, account, saved with
        {
            Clears = Math.Min(saved.Clears + 1, MaxClears),
            Day = days.PeriodDay(now).DayNumber,
            DailyClears = DailyClears(saved, now) + 1,
        }, ct).ConfigureAwait(false);
    }

    private async ValueTask<EventConfiguration?> ActiveAsync(DateTimeOffset now, CancellationToken ct) =>
        await events.IsOpenAsync<PhoenixWeaponEvent>(now, ct).ConfigureAwait(false)
            ? await configurations.ConfigurationAsync(Definition.EventId, ct).ConfigureAwait(false) : null;

    private int DailyClears(PhoenixWeaponProgress saved, DateTimeOffset now) =>
        saved.Day == days.PeriodDay(now).DayNumber ? saved.DailyClears : 0;

    private bool CanOperateInTown(SelectedSessionIdentity session) =>
        sessions.IsInWorld(session) && runtime.StandingOf(session) is not null
        && activities.Of(session) == CharacterActivity.None;

    private string Describe(EventConfiguration configuration, PhoenixWeaponProgress saved, DateTimeOffset now) => saved switch
    {
        { Exchanged: true } => "本期镇魂武器礼盒已寄出。",
        _ => $"凤凰武器累计 {saved.Clears}/{PermanentClears(configuration)}，今日 {DailyClears(saved, now)}/{DailyLimit}，"
            + $"可强化 {saved.Clears / ClearsPerReinforcement - saved.Reinforcements} 次。"
            + (saved.Permanent ? "已永久化。!phoenix exchange 兑换镇魂礼盒。" : "!phoenix permanent 永久化。")
            + " !phoenix upgrade 3 强化至 +3，后续输入下一档数值。",
    };

    private ValueTask SaveAsync(EventConfiguration c, AccountId account, PhoenixWeaponProgress saved, CancellationToken ct) =>
        progress.SaveAsync(c.SeasonId, account, saved, ct);

    private async ValueTask<ItemSnapshot> MakePermanentAsync(EventConfiguration configuration, AccountId account,
        PhoenixWeaponProgress saved, IEquipmentInstance piece, CancellationToken ct)
    {
        var permanent = await piece.TransformAsync(saved.TemporaryTemplate + 1, item => item with { ExpireTime = 0 }, ct)
            .ConfigureAwait(false);
        await SaveAsync(configuration, account, saved with { Permanent = true }, ct).ConfigureAwait(false);
        return permanent.Snapshot;
    }

    private async ValueTask DeliverRequiemAsync(EventConfiguration configuration, SelectedSessionIdentity session,
        PhoenixWeaponProgress saved, IEquipmentInstance piece, CancellationToken ct)
    {
        await piece.DestroyAsync(ct).ConfigureAwait(false);
        var receipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [new(RequiemBox, 1)],
            configuration.Title, ct, new(MailDeliveryKey: MailKey(configuration, session.AccountId, "exchange"))).ConfigureAwait(false);
        if (receipt.MailedCount != 1 || receipt.MailIds.Count != 1)
            throw new InvalidDataException("Phoenix Requiem reward was not delivered as one mail attachment.");
        await SaveAsync(configuration, session.AccountId, saved with { Exchanged = true }, ct).ConfigureAwait(false);
    }

    private static string MailKey(EventConfiguration c, AccountId account, string stage) =>
        $"phoenix-weapon:{c.SeasonId}:{account.Value}:{stage}";

    private static bool IsRegistered(ItemSnapshot item, PhoenixWeaponProgress saved, DateTimeOffset now) =>
        item.ItemUid == saved.WeaponIdentity && !item.IsMirror
        && item.ItemId == saved.TemporaryTemplate + (saved.Permanent ? 1 : 0)
        && (saved.Permanent ? item.Lifetime.IsPermanent
            : !item.Lifetime.IsPermanent && item.Lifetime.Deadline > now.ToUnixTimeSeconds());
}
