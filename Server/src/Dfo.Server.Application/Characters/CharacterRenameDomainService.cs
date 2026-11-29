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
    CharacterRenameRuleService rules,
    IItemUseRuleService itemRules,
    IItemPlacementRuleService placements,
    ICharacterItemUseDomainService itemUse,
    IItemLifecycleDomainService lifecycle,
    IMarriageQueryDomainService marriages,
    TimeProvider clock) : ICharacterRenameDomainService
{
    public async ValueTask<CharacterRenameCardActivation> ActivateAsync(
        SelectedSessionIdentity session, BusinessSlot slot, CancellationToken ct)
    {
        if (!sessions.IsInWorld(session) || !rules.SupportsCard(slot.Space))
            return new(CharacterRenameCardStatus.Unavailable);

        var now = clock.GetUtcNow();
        if (slots.Find(session.CharacterId, slot)?.Container is not { IsPersistent: true } bag)
            return new(CharacterRenameCardStatus.Unavailable);
        var item = await bag.GetAsync(slot.Index, ct).ConfigureAwait(false);
        if (item is null || await rules.OrdinaryCardRuleAsync(item, now, ct).ConfigureAwait(false) is not { } rule)
            return new(CharacterRenameCardStatus.Unavailable);

        var facts = await itemUse.FactsAsync(session.CharacterId, itemRules.CooldownFor(item.ItemId, rule), now, ct)
            .ConfigureAwait(false);
        var status = rules.JudgeActivation(rule, facts);
        if (status != CharacterRenameCardStatus.Activated)
            return new(status);
        if (await MarriageBlocksRenameAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false))
            return new(CharacterRenameCardStatus.MarriageInProgress);

        if (!await renames.TrySetPendingAsync(session.CharacterId, slot, item.ItemId, ct).ConfigureAwait(false))
            return new(CharacterRenameCardStatus.Unavailable);
        var remaining = await ItemContainerOperations.ConsumeAsync(bag, item, 1, lifecycle, ct).ConfigureAwait(false);
        return new(CharacterRenameCardStatus.Activated, remaining > 0 ? item.Snapshot with { Count = remaining } : null);
    }

    public async ValueTask<CharacterRenameSource> SourceAsync(AccountId account, CharacterSummary character, CancellationToken ct)
    {
        if (await MarriageBlocksRenameAsync(account, character.CharacterId, ct).ConfigureAwait(false))
            return CharacterRenameSource.None;
        if (await renames.HasPendingAsync(character.CharacterId, ct).ConfigureAwait(false))
            return CharacterRenameSource.ActivatedCard;
        return await FindMallPaymentAsync(character, clock.GetUtcNow(), ct).ConfigureAwait(false) is null
            ? CharacterRenameSource.None : CharacterRenameSource.MallCard;
    }

    public async ValueTask<bool> CanPurchaseMallCardAsync(SelectedSessionIdentity session, int level, DateTimeOffset at,
        CancellationToken ct)
    {
        if (!await MallEligibleAsync(session.CharacterId, level, at, ct).ConfigureAwait(false)
            || await MarriageBlocksRenameAsync(session.AccountId, session.CharacterId, ct).ConfigureAwait(false))
            return false;

        var held = await inventories.FindCarriedItemsAsync(session.CharacterId, rules.MallItemId, ct).ConfigureAwait(false);
        return held is not null && !held.Any(item => rules.IsHeldMallCard(item, at));
    }

    public ValueTask<bool> IsNameReservedAsync(byte[] name, CancellationToken ct) =>
        renames.IsNameReservedAsync(name, rules.OldNameCutoff(clock.GetUtcNow()), ct);

    public async ValueTask<CharacterRenameStatus> RenameAsync(
        AccountId account, byte rosterPosition, byte[] oldName, byte[] newName, CancellationToken ct)
    {
        var shape = rules.InspectName(newName);
        if (shape is CharacterNameShape.TooLong or CharacterNameShape.TooShort)
            return CharacterRenameStatus.InvalidLength;
        if (shape != CharacterNameShape.WellFormed)
            return CharacterRenameStatus.InvalidCharacters;
        var displayName = Encoding.UTF8.GetString(newName);

        if (sessions.Find(account) is not null)
            return CharacterRenameStatus.Unavailable;
        var character = await roster.FindByRosterPositionAsync(account, rosterPosition, ct).ConfigureAwait(false);
        if (character is null)
            return CharacterRenameStatus.Unavailable;
        if (!character.Name.AsSpan().SequenceEqual(oldName) || sessions.FindByCharacter(character.CharacterId) is not null
            || await MarriageBlocksRenameAsync(account, character.CharacterId, ct).ConfigureAwait(false))
            return CharacterRenameStatus.Unavailable;

        var now = clock.GetUtcNow();
        var pending = await renames.HasPendingAsync(character.CharacterId, ct).ConfigureAwait(false);
        var payment = pending ? null : await FindMallPaymentAsync(character, now, ct).ConfigureAwait(false);
        if (!pending && payment is null)
            return CharacterRenameStatus.Unavailable;
        if (await IsNameReservedAsync(newName, ct).ConfigureAwait(false))
            return CharacterRenameStatus.NameTaken;
        if (!await renames.TryChangeNameAsync(account, character.CharacterId, oldName, newName, displayName, ct)
                .ConfigureAwait(false))
            return CharacterRenameStatus.NameTaken;

        if (payment is not null)
            await ItemContainerOperations.ConsumeAsync(payment.Bag, payment.Item, 1, lifecycle, ct).ConfigureAwait(false);
        else
            await renames.ClearPendingAsync(character.CharacterId, ct).ConfigureAwait(false);
        await renames.RecordAsync(character.CharacterId, oldName, now.ToUnixTimeSeconds(), payment is not null, ct)
            .ConfigureAwait(false);
        return CharacterRenameStatus.Renamed;
    }

    private async ValueTask<MallCardPayment?> FindMallPaymentAsync(CharacterSummary character, DateTimeOffset now, CancellationToken ct)
    {
        if (!await MallEligibleAsync(character.CharacterId, character.Level, now, ct).ConfigureAwait(false)
            || await placements.PlacementForAsync(rules.MallItemId, ct).ConfigureAwait(false) is not { } placement)
            return null;
        var inventory = inventories.GetPersistentStore(new(InventoryOwnerType.Character, character.CharacterId.Value),
            BusinessInventoryStoreKind.Item);
        // Normal grants and shop delivery can put the card in quick slots before its bag tab.
        if (ItemSlotRuleService.AllowsQuickSlot(placement)
            && await FindMallCardAsync(inventory, BusinessInventorySpace.QuickSlot, now, ct).ConfigureAwait(false) is { } quick)
            return quick;
        return await FindMallCardAsync(inventory, placement.Destination.Space, now, ct).ConfigureAwait(false);
    }

    private async ValueTask<MallCardPayment?> FindMallCardAsync(IBusinessInventoryStore inventory,
        BusinessInventorySpace space, DateTimeOffset now, CancellationToken ct)
    {
        var bag = inventory.GetContainer(space);
        var items = await bag.GetAllAsync(ct).ConfigureAwait(false);
        var card = items.FirstOrDefault(item => rules.IsUsableMallCard(item, now));
        return card is null ? null : new(bag, card);
    }

    private async ValueTask<bool> MallEligibleAsync(CharacterId character, int level, DateTimeOffset at, CancellationToken ct) =>
        await rules.MallLevelAllowedAsync(level, ct).ConfigureAwait(false)
        && !await renames.ChangedSinceAsync(character, rules.MallHistoryCutoff(at), ct).ConfigureAwait(false);

    private async ValueTask<bool> MarriageBlocksRenameAsync(AccountId account, CharacterId character, CancellationToken ct)
    {
        var state = await marriages.SnapshotAsync(account, character, ct).ConfigureAwait(false);
        return rules.MarriageBlocksRename(state.IsEngaged, state.IsMarried);
    }

    private sealed record MallCardPayment(IBusinessItemContainer Bag, ItemReference Item);
}
