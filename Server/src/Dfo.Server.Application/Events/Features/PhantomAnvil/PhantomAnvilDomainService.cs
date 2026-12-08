using System.Globalization;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class PhantomAnvilDomainService(PhantomAnvilRuleService rules, IPhantomAnvilProgress progress,
    ISelectedSessionDomainService sessions, ITownAreaDomainService towns, ICharacterDomainService characters,
    IEquipmentDomainService equipment, ICharacterBusinessInventoryDomainService inventory,
    IMaterialConsumptionDomainService materials, IItemDeliveryDomainService rewards,
    IEquipmentReinforcementRollSource rolls, IDailyResetRuleService reset, TimeProvider clock,
    IEventManagementDomainService events, IEventPersistence configurations) : IPhantomAnvilDomainService
{
    private const string WeaponKey = "weapon";

    public bool Enabled => rules.Enabled;

    public async ValueTask<bool> OwnsWeaponAsync(AccountId account, ItemIdentity? uid, CancellationToken ct) =>
        uid is { } identity && await OpenSeasonAsync(clock.GetUtcNow(), ct).ConfigureAwait(false) is { } season
        && await progress.ReadAsync(account, season, WeaponKey, ct) == identity.Value;

    public async ValueTask<CharacterPositionState?> TeleportDestinationAsync(int itemId, int npcId, byte townId,
        DateTimeOffset at, CancellationToken ct) =>
        PhantomAnvilRuleService.TeleportDestination(itemId, npcId, townId) is { } destination
        && await rules.CanPlaceNpcAsync(ct).ConfigureAwait(false)
        && await events.IsOpenAsync<PhantomAnvilEvent>(at, ct).ConfigureAwait(false) ? destination : null;

    public async ValueTask<PhantomAnvilClaimState?> ClaimStateAsync(AccountId account, DateTimeOffset at, CancellationToken ct)
    {
        if (await OpenSeasonAsync(at, ct).ConfigureAwait(false) is not { } season) return null;
        return new(await progress.ReadAsync(account, season, WeaponKey, ct) is not null,
            await progress.ReadAsync(account, season, DailyKey(at), ct) is not null, rules.MaximumLevel);
    }

    public ValueTask<PhantomAnvilResult> UseAsync(SelectedSessionIdentity session, PhantomAnvilAction action,
        int argument, CancellationToken ct) => UseCoreAsync(session, action, argument, null, null, ct);

    public async ValueTask<PhantomAnvilResult> ReinforceAtNpcAsync(SelectedSessionIdentity session, BusinessSlot target,
        BusinessSlot material, int currentLevel, CancellationToken ct)
    {
        var npc = PhantomAnvilEvent.Entrance;
        if (towns.Find(session.CharacterId) is not { } member || member.Session != session
            || member.Area.TownId != npc.TownId || member.Area.AreaId != npc.AreaId
            || !await rules.CanPlaceNpcAsync(ct).ConfigureAwait(false))
            return new(PhantomAnvilOutcome.NotInTown);
        return await UseCoreAsync(session, PhantomAnvilAction.Upgrade, currentLevel, target, material, ct).ConfigureAwait(false);
    }

    private async ValueTask<PhantomAnvilResult> UseCoreAsync(SelectedSessionIdentity session, PhantomAnvilAction action,
        int argument, BusinessSlot? requiredTarget, BusinessSlot? requiredMaterial, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (await OpenSeasonAsync(now, ct).ConfigureAwait(false) is not { } season) return new(PhantomAnvilOutcome.Closed);
        if (!sessions.IsInWorld(session) || towns.Find(session.CharacterId)?.Session != session)
            return new(PhantomAnvilOutcome.NotInTown);
        if (action is PhantomAnvilAction.Daily or PhantomAnvilAction.NativeDaily)
        {
            if (!await progress.TryRecordAsync(session.AccountId, season, DailyKey(now), 1, ct))
                return new(PhantomAnvilOutcome.AlreadyClaimed);
            var grant = action == PhantomAnvilAction.NativeDaily
                ? new ItemDeliveryGrant(PhantomAnvilRuleService.DailyBoxItemId, 1)
                : new ItemDeliveryGrant(PhantomAnvilRuleService.HammerItemId, rules.DailyHammers);
            await MailAsync(session, grant, ct);
            return new(PhantomAnvilOutcome.DailyGranted, Mailed: grant);
        }

        var uid = await progress.ReadAsync(session.AccountId, season, WeaponKey, ct);
        if (uid is null)
            return await ClaimWeaponAsync(session, season, action, argument, ct);
        if (action is PhantomAnvilAction.Weapon or PhantomAnvilAction.NativeWeapon)
            return new(PhantomAnvilOutcome.AlreadyClaimed);
        var instance = await equipment.Of(session.CharacterId).FindAsync(uid.Value, ct);
        var target = instance is null ? null : await instance.ReadAsync(ct);
        if (target?.BusinessSlot is not { } slot || requiredTarget is { } requested && requested != slot
            || !(slot.Space == BusinessInventorySpace.CarriedEquipment
            || slot.Space == BusinessInventorySpace.WornEquipment))
            return new(PhantomAnvilOutcome.WeaponUnavailable);
        var core = target.Snapshot;
        var level = core.ReinforcementLevel;
        if (!rules.IsPhantomWeapon(core.ItemId) || core.IsMirror || core.SortLockFlag != 0 || core.EquipmentLockId != 0 || core.SealFlag != 0
            || core.AmplifyType != 0 || core.Lifetime.IsExpired(now))
            return new(PhantomAnvilOutcome.WeaponLocked, Level: level);
        if (rules.Tier(level) is not { } tier)
            return new(PhantomAnvilOutcome.Maximum, Level: level);

        var stacks = await inventory.FindCarriedItemsAsync(session.CharacterId, PhantomAnvilRuleService.HammerItemId, ct) ?? [];
        var hammers = stacks.Where(item => item.IsPile && item.Count > 0 && item.BusinessSlot is not null
            && item.Snapshot is { SortLockFlag: 0, EquipmentLockId: 0 } state && !state.Lifetime.IsExpired(now)).ToArray();
        if (requiredMaterial is { } source)
            hammers = hammers.Where(item => item.BusinessSlot == source).ToArray();
        var available = (int)Math.Min(int.MaxValue, hammers.Sum(item => (long)item.Count));
        if (action != PhantomAnvilAction.Upgrade)
            return new(PhantomAnvilOutcome.Quote, level, available, tier.HammerCost, tier.FailureWeight);
        if (argument != level)
            return new(PhantomAnvilOutcome.StaleQuote, level);
        if (available < tier.HammerCost)
            return new(PhantomAnvilOutcome.InsufficientHammers, level, available, tier.HammerCost);

        var costs = new List<MaterialCost>();
        var remaining = tier.HammerCost;
        foreach (var hammer in hammers)
        {
            var count = Math.Min(hammer.Count, remaining);
            costs.Add(new(hammer.BusinessSlot!.Value, hammer.ItemId, count));
            remaining -= count;
            if (remaining == 0) break;
        }
        var consumed = await materials.ConsumeAsync(session, costs, ct);
        if (!consumed.Success)
            return new(PhantomAnvilOutcome.InsufficientHammers, level, available, tier.HammerCost);

        var succeeded = PhantomAnvilRuleService.Succeeds(tier, rolls.Next(PhantomAnvilRuleService.RollScale));
        var newLevel = succeeded ? checked((byte)(level + 1)) : (byte)0;
        var changed = await instance!.SetReinforcementLevelAsync(newLevel, ct);
        ItemDeliveryGrant? reward = null;
        if (succeeded && (newLevel < PhantomAnvilRuleService.OncePerTierFrom
            || await progress.TryRecordAsync(session.AccountId, season,
                $"reward:{newLevel.ToString(CultureInfo.InvariantCulture)}", 1, ct)))
            reward = tier.SuccessReward;
        if (!succeeded && tier.FailureRefund > 0)
            reward = new(PhantomAnvilRuleService.HammerItemId, tier.FailureRefund);
        if (reward is not null) await MailAsync(session, reward, ct);
        return new(succeeded ? PhantomAnvilOutcome.Succeeded : PhantomAnvilOutcome.Failed, newLevel,
            available - tier.HammerCost, tier.HammerCost, Mailed: reward, Debits: consumed.Debits,
            EquipmentSlot: slot, Equipment: changed.Snapshot);
    }

    private async ValueTask<PhantomAnvilResult> ClaimWeaponAsync(SelectedSessionIdentity session, string season,
        PhantomAnvilAction action, int choice, CancellationToken ct)
    {
        var identity = await characters.Get(session.CharacterId).IdentityAsync(ct);
        var choices = identity is null ? [] : rules.Choices(identity.Job);
        var itemId = action switch
        {
            PhantomAnvilAction.NativeWeapon when choice >= 0 && choice < choices.Count => choices[choice],
            PhantomAnvilAction.Weapon when choice > 0 && choice <= choices.Count => choices[choice - 1],
            _ => 0,
        };
        if (itemId == 0)
            return new(PhantomAnvilOutcome.ChooseWeapon, WeaponChoices: choices);
        var grant = new ItemDeliveryGrant(itemId, 1);
        var receipt = await MailAsync(session, grant, ct);
        var uid = receipt.MailedItems.Single().ItemUid
            ?? throw new InvalidOperationException("Phantom weapon mail must contain an equipment instance.");
        if (!await progress.TryRecordAsync(session.AccountId, season, WeaponKey, uid.Value, ct))
            throw new InvalidOperationException("Phantom weapon claim changed during settlement.");
        return new(PhantomAnvilOutcome.WeaponGranted, Mailed: grant);
    }

    private string DailyKey(DateTimeOffset at) =>
        "daily:" + reset.PeriodDay(at).ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    private async ValueTask<string?> OpenSeasonAsync(DateTimeOffset at, CancellationToken ct)
    {
        if (!rules.Enabled || !await events.IsOpenAsync<PhantomAnvilEvent>(at, ct).ConfigureAwait(false))
            return null;
        return (await configurations.ConfigurationAsync(PhantomAnvilEvent.Definition.EventId, ct).ConfigureAwait(false))?.SeasonId;
    }

    private ValueTask<ItemDeliveryReceipt> MailAsync(SelectedSessionIdentity session, ItemDeliveryGrant grant,
        CancellationToken ct) => rewards.GrantByMailAsync(session.AccountId, session.CharacterId, [grant],
            PhantomAnvilRuleService.RewardSource, ct, new() { NotifyOnline = true });
}
