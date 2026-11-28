using System.Text;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;
using Dfo.Server.Application.Inventory;

namespace Dfo.Server.Application.Characters;

internal sealed class CharacterRenameDomainService(
    ICharacterRepository roster,
    ICharacterRenameDomainStore renames,
    ISelectedSessionDomainService sessions,
    IBusinessInventorySlotDomainService slots,
    ICharacterBusinessInventoryDomainService inventories,
    IItemUseRuleService itemRules,
    IItemPlacementRuleService placements,
    ICharacterItemUseDomainService itemUse,
    IItemLifecycleDomainService lifecycle,
    IMarriageQueryDomainService marriages,
    TimeProvider clock) : ICharacterRenameDomainService
{
    internal const string CardAction = "[character name change]";
    internal const int MallCard = 2682290;
    internal const int MallProduct = 100902;
    private const int MaxNameCharacters = 12;
    private static readonly TimeSpan MallCooldown = TimeSpan.FromDays(90);
    private static readonly TimeSpan OldNameRetention = TimeSpan.FromDays(180);

    public async ValueTask<CharacterRenameCardStatus> ActivateAsync(
        SelectedSessionIdentity session, BusinessSlot slot, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session) || !SupportsCard(slot.Space))
            return CharacterRenameCardStatus.Unavailable;

        var now = clock.GetUtcNow();
        var bag = slots.Find(session.CharacterId, slot)?.Container;
        var item = bag is { IsPersistent: true } ? await bag.GetAsync(slot.Index, ct).ConfigureAwait(false) : null;
        if (item is null || !UsableCard(item, now)
            || await itemRules.RuleForAsync(item.ItemId, ct).ConfigureAwait(false) is not { Action: CardAction, IsReadable: true } rule)
            return CharacterRenameCardStatus.Unavailable;

        var facts = await itemUse.FactsAsync(session.CharacterId, itemRules.CooldownFor(item.ItemId, rule), now, ct)
            .ConfigureAwait(false);
        if (facts?.Place is not (ItemUsePlace.Village or ItemUsePlace.SeriaRoom))
            return CharacterRenameCardStatus.OutsideTown;
        if (itemRules.Judge(rule, facts) != ItemUsability.Allowed)
            return CharacterRenameCardStatus.Unavailable;
        if (await MarriageBlocksRenameAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false))
            return CharacterRenameCardStatus.MarriageInProgress;

        // A pending selection records a payable source. Piles have no public instance ID.
        // Re-read the same owned slot and require its template again when settling.
        await renames.SetPendingAsync(session.CharacterId, new(slot, item.ItemId), ct).ConfigureAwait(false);
        return CharacterRenameCardStatus.Activated;
    }

    public async ValueTask<CharacterRenameSource> SourceAsync(AccountId account, CharacterSummary character, CancellationToken ct)
    {
        var payment = await ReadPaymentAsync(character, clock.GetUtcNow(), ct).ConfigureAwait(false);
        return payment is not null && !await MarriageBlocksRenameAsync(account, character.CharacterId, ct).ConfigureAwait(false)
            ? payment.Source : CharacterRenameSource.None;
    }

    public async ValueTask<bool> CanPurchaseMallCardAsync(SelectedSessionIdentity session, int level, DateTimeOffset at,
        CancellationToken ct)
    {
        if (!await MallEligibleAsync(session.CharacterId, level, at, ct).ConfigureAwait(false)
            || await MarriageBlocksRenameAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false))
            return false;

        var held = await inventories.FindCarriedItemsAsync(session.CharacterId, MallCard, ct).ConfigureAwait(false);
        return held is not null && !held.Any(item => item.Count > 0 && !item.Snapshot.Lifetime.IsExpired(at));
    }

    public ValueTask<bool> IsNameReservedAsync(byte[] name, CancellationToken ct) =>
        renames.IsNameReservedAsync(name, (clock.GetUtcNow() - OldNameRetention).ToUnixTimeSeconds(), ct);

    public ValueTask LeaveRenameAsync(CharacterId character, CancellationToken ct) =>
        renames.ClearPendingAsync(character, ct);

    public async ValueTask<CharacterRenameStatus> RenameAsync(
        AccountId account, byte rosterPosition, byte[] oldName, byte[] newName, CancellationToken ct)
    {
        var shape = CharacterNameRules.Inspect(newName, 2, MaxNameCharacters * 3);
        if (shape is CharacterNameShape.TooLong or CharacterNameShape.TooShort)
            return CharacterRenameStatus.InvalidLength;
        if (shape != CharacterNameShape.WellFormed)
            return CharacterRenameStatus.InvalidCharacters;
        var displayName = Encoding.UTF8.GetString(newName);
        if (displayName.Length > MaxNameCharacters)
            return CharacterRenameStatus.InvalidLength;

        if (sessions.Find(account) is not null)
            return CharacterRenameStatus.Unavailable;
        var characters = await roster.ListByAccountAsync(account, ct).ConfigureAwait(false);
        if (rosterPosition >= characters.Count)
            return CharacterRenameStatus.Unavailable;
        var character = characters[rosterPosition];
        if (!character.Name.AsSpan().SequenceEqual(oldName) || sessions.FindByCharacter(character.CharacterId) is not null
            || await MarriageBlocksRenameAsync(account, character.CharacterId, ct).ConfigureAwait(false))
            return CharacterRenameStatus.Unavailable;

        var now = clock.GetUtcNow();
        if (await ReadPaymentAsync(character, now, ct).ConfigureAwait(false) is not { } payment)
            return CharacterRenameStatus.Unavailable;
        if (await IsNameReservedAsync(newName, ct).ConfigureAwait(false))
            return CharacterRenameStatus.NameTaken;
        if (!await renames.TryChangeNameAsync(account, character.CharacterId, oldName, newName, displayName, ct)
                .ConfigureAwait(false))
            return CharacterRenameStatus.NameTaken;

        await ItemContainerOperations.ConsumeAsync(payment.Bag, payment.Item, 1, lifecycle, ct).ConfigureAwait(false);
        await renames.ClearPendingAsync(character.CharacterId, ct).ConfigureAwait(false);
        await renames.RecordAsync(character.CharacterId, oldName, now.ToUnixTimeSeconds(),
            payment.Source == CharacterRenameSource.MallCard, ct).ConfigureAwait(false);
        return CharacterRenameStatus.Renamed;
    }

    internal static bool SupportsCard(BusinessInventorySpace space) => space is
        BusinessInventorySpace.QuickSlot or BusinessInventorySpace.Consumable or BusinessInventorySpace.Material
        or BusinessInventorySpace.Quest or BusinessInventorySpace.ExpertMaterial;

    private async ValueTask<CardPayment?> ReadPaymentAsync(CharacterSummary character, DateTimeOffset now, CancellationToken ct)
    {
        var inventory = inventories.GetPersistentStore(new(InventoryOwnerType.Character, character.CharacterId.Value),
            BusinessInventoryStoreKind.Item);
        var pending = await renames.PendingAsync(character.CharacterId, ct).ConfigureAwait(false);
        if (pending is not null)
        {
            if (!SupportsCard(pending.Slot.Space))
                return null;
            var bag = inventory.GetContainer(pending.Slot.Space);
            if (await bag.GetAsync(pending.Slot.Index, ct).ConfigureAwait(false) is { } item
                && item.ItemId == pending.ItemId && UsableCard(item, now)
                && await itemRules.RuleForAsync(item.ItemId, ct).ConfigureAwait(false)
                    is { Action: CardAction, IsReadable: true } definition
                && character.Level >= definition.MinimumLevel)
                return new(bag, item, CharacterRenameSource.ActivatedCard);
            // An ordinary-card dialog must not charge a mall card if its source disappeared.
            return null;
        }

        if (!await MallEligibleAsync(character.CharacterId, character.Level, now, ct).ConfigureAwait(false)
            || await placements.PlacementForAsync(MallCard, ct).ConfigureAwait(false) is not { } placement)
            return null;
        // Normal grants and shop delivery can put the card in quick slots before its bag tab.
        if (ItemSlotRuleService.AllowsQuickSlot(placement)
            && await FindMallCardAsync(inventory, BusinessInventorySpace.QuickSlot, now, ct).ConfigureAwait(false) is { } quick)
            return quick;
        return await FindMallCardAsync(inventory, placement.Destination.Space, now, ct).ConfigureAwait(false);
    }

    private static async ValueTask<CardPayment?> FindMallCardAsync(IBusinessInventoryStore inventory,
        BusinessInventorySpace space, DateTimeOffset now, CancellationToken ct)
    {
        var bag = inventory.GetContainer(space);
        var items = await bag.GetAllAsync(ct).ConfigureAwait(false);
        var card = items.FirstOrDefault(item => item.ItemId == MallCard && UsableCard(item, now));
        return card is null ? null : new(bag, card, CharacterRenameSource.MallCard);
    }

    private async ValueTask<bool> MallEligibleAsync(CharacterId character, int level, DateTimeOffset at, CancellationToken ct) =>
        await itemRules.RuleForAsync(MallCard, ct).ConfigureAwait(false) is { IsReadable: true, MinimumLevel: > 0 } rule
        && level >= rule.MinimumLevel
        && !await renames.ChangedSinceAsync(character, (at - MallCooldown).ToUnixTimeSeconds(), ct).ConfigureAwait(false);

    private async ValueTask<bool> MarriageBlocksRenameAsync(AccountId account, CharacterId character, CancellationToken ct)
    {
        var state = await marriages.SnapshotAsync(account, character, ct).ConfigureAwait(false);
        return state.IsEngaged && !state.IsMarried;
    }

    private static bool UsableCard(ItemReference item, DateTimeOffset now)
    {
        var snapshot = item.Snapshot;
        return item.IsPile && item.Count > 0 && !snapshot.IsMirror && snapshot.SortLockFlag == 0
            && snapshot.EquipmentLockId == 0 && !snapshot.Lifetime.IsExpired(now);
    }

    private sealed record CardPayment(IBusinessItemContainer Bag, ItemReference Item, CharacterRenameSource Source);
}
