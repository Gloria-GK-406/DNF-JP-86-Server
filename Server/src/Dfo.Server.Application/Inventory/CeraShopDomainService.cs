using System.Collections.Immutable;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Creatures;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Data.World;
using Dfo.Server.Application.Creatures;
using Dfo.Server.Application.Characters;

namespace Dfo.Server.Application.Inventory;

internal sealed class CeraShopDomainService(ISelectedSessionDomainService sessions,
    ICharacterDomainService characters,
    IAccountWalletDomainService wallets, ICharacterBusinessInventoryDomainService stores,
    ICeraShopRuleService rules, IItemGrantDomainService grants, IItemDomainStore itemStore, IDomainTransactionAccessor transactions,
    ICharacterInventoryEntryDomainService inventory, IPremiumServiceDomainService premiums, IPremiumServiceUsageDomainService premiumUsage,
    ICeraShopPurchaseRestrictionDomainService restrictions, IApplyEffectsDomainService effects,
    ICreatureDomainService creatureDomains, IInventoryExpansionDomainService expansion,
    IInventoryCapacityRuleService capacityRules, ICharacterNameTagDomainService nameTags,
    IGuildRedPacketPurchasePolicy redPackets, ICharacterRenameDomainService renames,
    CharacterRenameRuleService renameRules, ICharacterIdentityQueryDomainService identities, ICharacterTable owners,
    IItemLifecycleDomainService lifecycle, IMailboxDomainService mailbox,
    CharacterSlotDomainService slots, ICharacterSkillStateDomainService skills) : ICeraShopDomainService
{
    public async ValueTask<CeraShopPurchaseResult> PurchaseAsync(SelectedSessionIdentity session, CeraShopPurchaseInput input,
        DateTimeOffset now, IEffectFootprintRecorder footprint, CancellationToken cancellationToken)
    {
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        var transaction = transactions.Current
            ?? throw new InvalidOperationException("CERA purchases require a transaction boundary.");
        if (!sessions.IsInWorld(session))
            return CeraShopPurchaseResult.Refused(CeraShopRejection.NoSession);

        var character = characters.Get(session.CharacterId);
        var progress = await character.ProgressAsync(cancellationToken).ConfigureAwait(false);
        var wallet = await wallets.ReadAsync(session.AccountId, cancellationToken).ConfigureAwait(false);
        if (progress is null || wallet is null)
            return CeraShopPurchaseResult.Refused(CeraShopRejection.NoSession);
        var quoted = await rules.QuoteAsync(input, progress.Level, now, cancellationToken).ConfigureAwait(false);
        if (quoted.Quote is not { } quote)
            return CeraShopPurchaseResult.Refused(quoted.Rejection, quoted.Detail);
        CharacterId? recipient = null;
        if (input.Header1 == 1)
        {
            if (input.GiftRecipientName is not { } name
                || await identities.FindByNameAsync(name, cancellationToken).ConfigureAwait(false) is not { } target
                || await owners.FindOwnerAsync(target.Character, cancellationToken).ConfigureAwait(false) is not { } recipientAccount
                || recipientAccount == session.AccountId)
                return CeraShopPurchaseResult.Refused(CeraShopRejection.InvalidRequest, "Gift recipient must be a live character on another account.");
            recipient = target.Character;
        }
        var renameCards = quote.Grants.Where(grant => renameRules.IsMallCard(grant.Item.ItemId))
            .Select(grant => grant.Count).ToArray();
        if (renameCards.Length > 0 && (renameCards is not [1]
            || !await renames.CanPurchaseMallCardAsync(session, progress.Level, now, cancellationToken).ConfigureAwait(false)))
            return CeraShopPurchaseResult.Refused(CeraShopRejection.PurchaseRestricted, "Character rename card is unavailable.");
        int? previousSlots = null;
        if (quote.ExtraCharacterSlots > 0)
        {
            previousSlots = await slots.PlanAsync(session.AccountId, quote.ExtraCharacterSlots, cancellationToken).ConfigureAwait(false);
            if (previousSlots is null)
                return CeraShopPurchaseResult.Refused(CeraShopRejection.PurchaseRestricted, "Character slot limit exceeded.");
        }
        if (!quote.SkillBuilds.IsEmpty)
        {
            var builds = await skills.BuildsAsync(session.CharacterId, cancellationToken).ConfigureAwait(false);
            if (quote.SkillBuilds.Any(builds.IsUnlocked))
                return CeraShopPurchaseResult.Refused(CeraShopRejection.PurchaseRestricted, "Skill build is already unlocked.");
        }
        quote = redPackets.Prepare(quote, now);
        IReadOnlyList<DomainEffect> restrictionEffects = [];
        if (!quote.Restrictions.IsEmpty)
        {
            var restrictionPlan = rules.PlanRestrictions(quote,
                await restrictions.ReadAsync(session.AccountId, now, cancellationToken).ConfigureAwait(false), now);
            if (restrictionPlan.Effects is null)
                return CeraShopPurchaseResult.Refused(restrictionPlan.Rejection, restrictionPlan.Detail);
            restrictionEffects = restrictionPlan.Effects;
        }
        if (recipient is { } targetCharacter)
            return await PurchaseGiftAsync(session, targetCharacter, quote, wallet, restrictionEffects, now, footprint, cancellationToken)
                .ConfigureAwait(false);

        IReadOnlyList<InventoryExpansionChange> capacityChanges = [];
        if (!quote.Expansions.IsEmpty)
        {
            var changes = await expansion.PlanPurchaseAsync(session, quote.Expansions, cancellationToken).ConfigureAwait(false);
            if (changes is null) return CeraShopPurchaseResult.Refused(CeraShopRejection.StateChanged, "Expansion stage is unavailable.");
            capacityChanges = changes;
        }
        var bags = new Dictionary<BusinessInventorySpace, IBusinessItemContainer>();
        var held = new Dictionary<BusinessInventorySpace, IReadOnlyList<ItemReference>>();
        var spaces = quote.Grants.Select(grant => grant.Placement.Destination.Space)
            .Concat(quote.Grants.Where(grant => grant.Placement.Destination.Space != BusinessInventorySpace.SharedMaterial && ItemSlotRuleService.AllowsQuickSlot(grant.Placement))
                .Select(_ => BusinessInventorySpace.QuickSlot)).Distinct();
        foreach (var space in spaces)
        {
            var bag = stores.GetStore(session.CharacterId, BusinessInventoryOwnership.StoreOf(space))
                .FindContainer(space);
            if (bag is null) continue;
            bags.Add(space, bag);
            held.Add(space, await bag.GetAllAsync(cancellationToken).ConfigureAwait(false));
        }
        var boundedGrants = ImmutableArray.CreateBuilder<CeraShopGrant>();
        foreach (var grant in quote.Grants)
        {
            if (!bags.TryGetValue(grant.Placement.Destination.Space, out var bag))
                return CeraShopPurchaseResult.Refused(CeraShopRejection.NoRoom);
            var space = grant.Placement.Destination.Space;
            var open = await bag.OpenSlotCountAsync(cancellationToken).ConfigureAwait(false);
            var kind = space == BusinessInventorySpace.Avatar ? Dfo.Server.Abstractions.Content.InventoryExpansionKind.Avatar
                : Dfo.Server.Abstractions.Content.InventoryExpansionKind.Main;
            var changedCapacity = capacityChanges.LastOrDefault(c => c.Kind == kind);
            if (changedCapacity is not null)
                open = capacityRules.OpenSlotCount(space, changedCapacity.Parameter);
            var placement = InventoryCapacityPlacement.Limit(grant.Placement, open);
            if (placement is null) return CeraShopPurchaseResult.Refused(CeraShopRejection.NoRoom);
            boundedGrants.Add(grant with { Placement = placement });
        }
        quote = quote with { Grants = boundedGrants.ToImmutable() };
        var gold = await character.GoldAsync(cancellationToken).ConfigureAwait(false);
        var before = wallet;
        var planned = rules.Plan(quote, held, gold, before, Dfo.Server.Application.Inventory.EquipmentQualitySeeds.NewRandom());
        if (planned.Plan is not { } plan)
            return CeraShopPurchaseResult.Refused(planned.Rejection, planned.Detail);

        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (await redPackets.RecordPurchaseAsync(session.CharacterId, quote, now, cancellationToken).ConfigureAwait(false) is { } refusal)
            return CeraShopPurchaseResult.Refused(CeraShopRejection.PurchaseRestricted, refusal);
        gold = await ApplyChargesAsync(session, before, plan, gold, restrictionEffects, now, footprint, cancellationToken)
            .ConfigureAwait(false);
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (previousSlots is int expected)
            await slots.ExpandAsync(session.AccountId, expected, quote.ExtraCharacterSlots, cancellationToken).ConfigureAwait(false);
        if (capacityChanges.Count > 0)
            await expansion.ApplyPurchaseAsync(session, capacityChanges, cancellationToken).ConfigureAwait(false);
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (!quote.NameTags.IsEmpty)
            await nameTags
                .PurchaseAsync(session.AccountId, session.CharacterId, quote.NameTags, now, cancellationToken).ConfigureAwait(false);
        foreach (var build in quote.SkillBuilds)
        {
            footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
            await skills.UnlockAsync(session.CharacterId, build, cancellationToken).ConfigureAwait(false);
        }
        foreach (var subscription in quote.Subscriptions)
        {
            footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
            await premiums.For(session.AccountId).ExtendAsync(subscription.Service, subscription.Duration,
                cancellationToken).ConfigureAwait(false);
        }
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (quote.Subscriptions.Any(subscription => subscription.Service == PremiumServiceType.DoublePot))
            await premiumUsage.RenewDoublePotAsync(session.CharacterId, cancellationToken).ConfigureAwait(false);
        foreach (var write in plan.Writes)
        {
            footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
            var bag = bags[write.Slot.Space];
            await grants.ApplyPlannedAsync(bag, write.Slot.Index, write.Core, cancellationToken).ConfigureAwait(false);
        }
        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        await itemStore.SessionIn(transaction).ApplyDecidedWritesAsync(cancellationToken).ConfigureAwait(false);

        // Read through the entry projection: it validates ownership and carries avatar facts and
        // newly allocated world identities, which a pre-write plan cannot truthfully supply.
        var snapshot = await inventory.LoadAsync(session.AccountId, session.CharacterId, cancellationToken).ConfigureAwait(false);
        var updates = ImmutableArray.CreateBuilder<CommittedInventoryUpdateState>();
        foreach (var group in plan.Writes.GroupBy(write =>
            LegacyInventoryStorageCoordinates.ToStorage(write.Slot).List).OrderBy(group => group.Key))
        {
            var changedSlots = group.Select(write =>
                LegacyInventoryStorageCoordinates.ToStorage(write.Slot).Index).ToHashSet();
            var items = snapshot.Containers.Single(container => container.ContainerType == group.Key).Items
                .Where(item => changedSlots.Contains(item.SlotIndex)).OrderBy(item => item.SlotIndex).ToArray();
            if (items.Length != changedSlots.Count)
                throw new InvalidDataException("A committed CERA grant is absent from its inventory projection.");
            updates.Add(new(group.Key, items, now));
        }
        var hasCreatures = plan.Writes.Any(write => write.Core.CreatureDetail is not null);
        ImmutableArray<CharacterPetRuntimeState> pets = [];
        if (hasCreatures)
        {
            var states = await creatureDomains.GetStore(session.CharacterId)
                .ReadAllAsync(cancellationToken).ConfigureAwait(false);
            if (states.Count > byte.MaxValue)
                throw new CeraShopPurchaseRejectedException(CeraShopRejection.NoRoom, "Creature list cannot fit its wire count.");
            pets = states.Select(CreatureRuntimeProjection.Build).ToImmutableArray();
        }
        AccountEntitlementEntryState? entitlements = null;
        IReadOnlyList<CharacterPremiumUsageSlotState> usage = [];
        if (!quote.Subscriptions.IsEmpty)
        {
            entitlements = new(await premiums.For(session.AccountId).ReadAsync(cancellationToken).ConfigureAwait(false));
            usage = await premiumUsage.ReadAsync(session.CharacterId, cancellationToken).ConfigureAwait(false);
        }
        var expandedInventory = capacityChanges.Count == 0 ? null
            : await expansion.SnapshotAsync(session, now, cancellationToken).ConfigureAwait(false);
        return new(CeraShopRejection.None, new(session, quote.ProductIds, plan.Balances, gold, plan.GoldCost > 0,
            updates.ToImmutable(), pets, hasCreatures, now)
            { ExpandedCharacterInventory = expandedInventory?.Character, ExpandedAccountInventory = expandedInventory?.Account,
                ExpandedContainers = capacityChanges.Select(c => c.Kind switch
                {
                    Dfo.Server.Abstractions.Content.InventoryExpansionKind.Main => InventoryContainerType.Main,
                    Dfo.Server.Abstractions.Content.InventoryExpansionKind.Avatar => InventoryContainerType.Avatar,
                    Dfo.Server.Abstractions.Content.InventoryExpansionKind.PersonalCargo => InventoryContainerType.PersonalCargo,
                    _ => InventoryContainerType.AccountCargo,
                }).Distinct().ToArray(),
                PremiumEntitlements = entitlements, PremiumUsageSlots = usage, NameTagChanged = !quote.NameTags.IsEmpty,
                SkillBuildChanged = !quote.SkillBuilds.IsEmpty,
                PurchaseRestrictions = quote.Restrictions.IsEmpty ? null
                    : (await restrictions.ReadAsync(session.AccountId, now, cancellationToken).ConfigureAwait(false)).Entries,
                GrantedPremiums = entitlements?.Premiums.Where(p => rules.SellsPremium(p.PremiumType)
                    && quote.Subscriptions.Any(s => (int)s.Service == p.PremiumType)).ToArray() ?? [] }, null);
    }

    private async ValueTask<CeraShopPurchaseResult> PurchaseGiftAsync(SelectedSessionIdentity session, CharacterId recipient,
        CeraShopQuote quote, AccountCeraBalances wallet, IReadOnlyList<DomainEffect> restrictionEffects, DateTimeOffset now,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        var sender = characters.Get(session.CharacterId);
        var identity = await sender.IdentityAsync(ct).ConfigureAwait(false);
        if (identity is null) return CeraShopPurchaseResult.Refused(CeraShopRejection.NoSession);
        var policy = rules.GiftMailPolicy(identity.Name);
        var gold = await sender.GoldAsync(ct).ConfigureAwait(false);
        // The seller's price rules apply, but the purchased items go straight to mail custody.
        var payment = rules.Plan(quote with { Grants = [] }, ImmutableDictionary<BusinessInventorySpace, IReadOnlyList<ItemReference>>.Empty,
            gold, wallet, identitySeed: 0);
        if (payment.Plan is not { } plan)
            return CeraShopPurchaseResult.Refused(payment.Rejection, payment.Detail);

        footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
        if (await redPackets.RecordPurchaseAsync(session.CharacterId, quote, now, ct).ConfigureAwait(false) is { } refusal)
            return CeraShopPurchaseResult.Refused(CeraShopRejection.PurchaseRestricted, refusal);
        gold = await ApplyChargesAsync(session, wallet, plan, gold, restrictionEffects, now, footprint, ct).ConfigureAwait(false);
        var records = new List<ItemRecord>();
        foreach (var grant in quote.Grants)
        {
            var isPile = grant.Placement.WorldClass == ItemWorldClass.Interchangeable;
            var instances = isPile ? 1 : grant.Count;
            for (var index = 0; index < instances; index++)
            {
                var item = CeraShopRuleService.CreateGrantSnapshot(grant, isPile ? grant.Count : 1,
                    isPile ? 0 : EquipmentQualitySeeds.NewRandom());
                records.Add(await lifecycle.CreateAsync(item, ct).ConfigureAwait(false));
            }
        }
        await mailbox.SendCeraShopGiftAsync(session.CharacterId, recipient, records, policy, ct).ConfigureAwait(false);
        return new(CeraShopRejection.None, new(session, quote.ProductIds, plan.Balances, gold, plan.GoldCost > 0,
            [], [], false, now)
        {
            PurchaseRestrictions = quote.Restrictions.IsEmpty ? null
                : (await restrictions.ReadAsync(session.AccountId, now, ct).ConfigureAwait(false)).Entries,
        }, null);
    }

    private async ValueTask<int> ApplyChargesAsync(SelectedSessionIdentity session, AccountCeraBalances before,
        CeraShopPurchasePlan plan, int gold, IReadOnlyList<DomainEffect> restrictionEffects, DateTimeOffset now,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        // From the first write onwards, every refusal must unwind the shared transaction.
        if (before != plan.Balances && !await wallets.TryApplyAsync(session.AccountId, before, plan.Balances, ct).ConfigureAwait(false))
            throw new CeraShopPurchaseRejectedException(CeraShopRejection.StateChanged, "Account balances changed before settlement.");
        if (plan.GoldCost > 0)
        {
            footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
            gold = await characters.Get(session.CharacterId).TrySpendGoldAsync(plan.GoldCost, ct).ConfigureAwait(false)
                ?? throw new CeraShopPurchaseRejectedException(CeraShopRejection.InsufficientFunds, "Gold changed before settlement.");
        }
        if (restrictionEffects.Count > 0)
        {
            footprint.DemandEffects(new(session.AccountId, session.CharacterId, session));
            await effects.ApplyAsync(new(session.AccountId, session.CharacterId, now, footprint, session), restrictionEffects, ct)
                .ConfigureAwait(false);
        }
        return gold;
    }
}
