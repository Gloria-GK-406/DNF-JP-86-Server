using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Accounts;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.ExpertJobs;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.OnlineUsers;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Inventory;

internal sealed class NpcShopDomainService(
    ISelectedSessionDomainService sessions,
    IOnlineCharacterRuntimeDomainService onlineCharacters,
    ICharacterDomainService characters,
    IAccountWalletDomainService wallets,
    ICharacterBusinessInventoryDomainService inventories,
    IItemPlacementRuleService placements,
    INpcShopRuleService rules,
    INpcShopPurchaseTable purchases, IItemLifecycleDomainService lifecycle, IItemGrantDomainService grants,
    Dfo.Server.Abstractions.World.BossTower.IBossTowerDomainService bossTower, ICharacterActivityAdmission activityAdmission,
    IGuildHallAccessDomainService halls, IGuildDungeonDomainService guildDungeons,
    IExpertJobQueryDomainService expertJobs, IDungeonRunSettlementDomainService dungeonRuns,
    RoundTableQuestPolicy roundTable, IHotDealDomainService hotDeals,
    Dfo.Server.Abstractions.Events.IBeanstalkDomainService beanstalk,
    IThreeKingdomsDungeonDomainService threeKingdoms, IGothicPartyDungeonDomainService gothicParty,
    ICaptureAntonieDomainService captureAntonie,
    Dfo.Server.Abstractions.Events.ILuckyBalloonDomainService luckyBalloon,
    IHugePumpkinDomainService hugePumpkin, IGrowthSupportCapsuleDomainService growthSupport,
    YundyRunShopAccessDomainService yundyShop, IEpicRoadAccessDomainService epicRoad,
    ISnorkelingDomainService snorkeling,
    IAdventurerTrainingDomainService training,
    IGuessNumberDomainService guessNumber,
    IMahjongDomainService mahjong, IJewelryBattleDomainService jewelryBattle, IFishingDomainService fishing,
    ICraneExchangeRuleService crane, IFarmDomainService farm, IBingoDomainService bingo,
    TreasureCityExchange treasureCityExchange) : INpcShopDomainService
{
    public async ValueTask<NpcShopPurchaseResult> PurchaseAsync(
        SelectedSessionIdentity session, int itemId, int rawCount, int shopId, int npcId,
        DateTimeOffset now, IEffectFootprintRecorder footprint, CancellationToken cancellationToken)
    {
        footprint.DemandActive(session);
        if (!sessions.IsInWorld(session))
            return NpcShopPurchaseResult.Refused(NpcShopRejection.NoSession);
        if (TreasureCityRuleService.IsRoomMerchant(npcId))
        {
            if (dungeonRuns.Find(session.CharacterId) is
                { Layout.Mode: DungeonRunMode.TreasureCity, ModeState: DungeonRunModeState.TreasureCity } treasureCityRun)
                return await PurchaseTreasureCityAsync(session, treasureCityRun, itemId, rawCount, shopId, npcId, now,
                    footprint, cancellationToken).ConfigureAwait(false);
            if (TreasureCityRuleService.IsRoomShop(shopId))
                return NpcShopPurchaseResult.Refused(NpcShopRejection.ShopUnavailable);
        }
        var inBossTower = bossTower.Find(session) is not null;
        if (inBossTower ? !bossTower.CanShop(session, npcId, shopId)
            : activityAdmission.Conflict(ActivityAdmission.NpcShop, session) is not null
                || onlineCharacters.StandingOf(session) is null)
            return NpcShopPurchaseResult.Refused(NpcShopRejection.ShopUnavailable);
        if (npcId == TreasureCityRuleService.ExchangeNpcId || shopId == TreasureCityRuleService.ExchangeShopId)
        {
            if (npcId != TreasureCityRuleService.ExchangeNpcId || shopId != TreasureCityRuleService.ExchangeShopId
                || !await CanUseTreasureCityExchangeAsync(session, now, cancellationToken).ConfigureAwait(false))
                return NpcShopPurchaseResult.Refused(NpcShopRejection.ShopUnavailable);
        }
        if (!await roundTable.CanShopAsync(session, npcId, cancellationToken).ConfigureAwait(false)
            || !await threeKingdoms.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await gothicParty.CanAccessShopAsync(session, npcId, shopId, now, cancellationToken).ConfigureAwait(false)
            || !await captureAntonie.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await luckyBalloon.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await hugePumpkin.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await hotDeals.CanAccessNpcShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await growthSupport.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await yundyShop.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await snorkeling.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await training.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await guessNumber.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await mahjong.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await bingo.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await jewelryBattle.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await fishing.CanAccessShopAsync(session, npcId, shopId, now, cancellationToken).ConfigureAwait(false)
            || !await farm.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false))
            return NpcShopPurchaseResult.Refused(NpcShopRejection.ShopUnavailable);
        if (EpicRoadRuleService.ShopLocationAllows(npcId, shopId, onlineCharacters.StandingOf(session)?.Area) is { } epicRoadShop
            && (!epicRoadShop || !await epicRoad.IsOpenAsync(now, cancellationToken).ConfigureAwait(false)))
            return NpcShopPurchaseResult.Refused(NpcShopRejection.ShopUnavailable);
        if (crane.RestrictsShopAccess(npcId, shopId, onlineCharacters.StandingOf(session)?.Area))
            return NpcShopPurchaseResult.Refused(NpcShopRejection.ShopUnavailable);
        var access = await GuildAccessAsync(session, npcId, itemId, shopId, now, cancellationToken).ConfigureAwait(false);
        if (!access.Allowed || !await beanstalk.CanAccessShopAsync(session, npcId, cancellationToken).ConfigureAwait(false))
            return NpcShopPurchaseResult.Refused(NpcShopRejection.ShopUnavailable);
        var character = characters.Get(session.CharacterId);
        var identity = await character.IdentityAsync(cancellationToken).ConfigureAwait(false);
        if (identity is null)
            return NpcShopPurchaseResult.Refused(NpcShopRejection.NoSession);

        var expertJob = await ReadExpertJobAsync(session.CharacterId, cancellationToken).ConfigureAwait(false);
        var priced = await rules.QuoteAsync(npcId, shopId, identity.Job, itemId, rawCount, cancellationToken, access.ActiveVariant, expertJob)
            .ConfigureAwait(false);
        if (priced.Quote is not { } quote)
            return NpcShopPurchaseResult.Refused(priced.Rejection);

        return await ExecutePurchaseAsync(session, character, npcId, quote, now, footprint, cancellationToken)
            .ConfigureAwait(false);
    }

    private async ValueTask<NpcShopPurchaseResult> PurchaseTreasureCityAsync(SelectedSessionIdentity session,
        DungeonRunState run, int itemId, int rawCount, int shopId, int npcId, DateTimeOffset now,
        IEffectFootprintRecorder footprint, CancellationToken ct)
    {
        if (run is not { Layout.Mode: DungeonRunMode.TreasureCity mode, ModeState: DungeonRunModeState.TreasureCity state }
            || !run.ReadyParticipants.Contains(session.CharacterId) || run.DeadParticipants.Contains(session.CharacterId)
            || !mode.Merchants.TryGetValue(run.CurrentRoomMapId, out var merchant)
            || merchant.ShopId != shopId || (merchant.NpcId != npcId && merchant.CatalogNpcId != npcId))
            return NpcShopPurchaseResult.Refused(NpcShopRejection.ShopUnavailable);
        if (rawCount != 1 || state.PurchasedItems.Contains(itemId))
            return NpcShopPurchaseResult.Refused(NpcShopRejection.PurchaseLimitReached);

        var character = characters.Get(session.CharacterId);
        var identity = await character.IdentityAsync(ct).ConfigureAwait(false);
        if (identity is null) return NpcShopPurchaseResult.Refused(NpcShopRejection.NoSession);
        var priced = await rules.QuoteAsync(merchant.CatalogNpcId, shopId, identity.Job, itemId, rawCount, ct,
            activeVariant: merchant.ShopId).ConfigureAwait(false);
        if (priced.Quote is not { } quote) return NpcShopPurchaseResult.Refused(priced.Rejection);
        var purchase = await ExecutePurchaseAsync(session, character, merchant.NpcId, quote, now, footprint, ct).ConfigureAwait(false);
        if (purchase.Receipt is not null
            && !dungeonRuns.TryStageTreasureCityPurchase(session.CharacterId, run.RunId, run.RoomVersion, itemId))
            throw new NpcShopPurchaseRejectedException(NpcShopRejection.ShopUnavailable);
        return purchase;
    }

    public async ValueTask<SecretShopPurchaseResult> PurchaseSecretAsync(
        SelectedSessionIdentity session, int itemId, int rawCount, DateTimeOffset now,
        IEffectFootprintRecorder footprint, CancellationToken cancellationToken)
    {
        footprint.DemandActive(session);
        if (!sessions.IsInWorld(session))
            return new(NpcShopRejection.NoSession);
        if (dungeonRuns.Find(session.CharacterId) is not { SecretShop: { } offer } run)
            return new(NpcShopRejection.ShopUnavailable);
        if (offer.Items.FirstOrDefault(item => item.ItemId == itemId) is not { } product)
            return new(NpcShopRejection.ItemNotSold);

        var priced = await rules.QuoteSecretAsync(product, rawCount, cancellationToken).ConfigureAwait(false);
        if (priced.Quote is not { } quote)
            return new(priced.Rejection);

        var purchase = await ExecutePurchaseAsync(session, characters.Get(session.CharacterId),
            offer.NpcId, quote, now, footprint, cancellationToken).ConfigureAwait(false);
        if (purchase.Receipt is not { } receipt)
            return new(purchase.Rejection);

        if (!dungeonRuns.TryStageSecretShopPurchase(session.CharacterId, run.RunId, itemId, quote.Count))
            throw new NpcShopPurchaseRejectedException(NpcShopRejection.ShopUnavailable);
        var costItemRemaining = receipt.MaterialChanges.FirstOrDefault()?.Core?.Count ?? 0;
        return new(NpcShopRejection.None, receipt, product.RemainingCount - quote.Count,
            product.CostItemId, costItemRemaining);
    }

    private async ValueTask<NpcShopPurchaseResult> ExecutePurchaseAsync(SelectedSessionIdentity session,
        ICharacter character, int npcId, NpcShopQuote quote, DateTimeOffset now,
        IEffectFootprintRecorder footprint, CancellationToken cancellationToken)
    {
        var itemId = quote.Definition.ItemId;
        var spaces = new HashSet<BusinessInventorySpace> { quote.Placement.Destination.Space };
        if (quote.Placement.Destination.Space != BusinessInventorySpace.SharedMaterial && ItemSlotRuleService.AllowsQuickSlot(quote.Placement))
            spaces.Add(BusinessInventorySpace.QuickSlot);
        var materialIds = quote.Materials.SelectMany(cost => cost.AlternativeItemId is { } alternative
            ? new[] { cost.ItemId, alternative } : [cost.ItemId]).Distinct();
        foreach (var materialId in materialIds)
        {
            var material = await placements.PlacementForAsync(materialId, cancellationToken).ConfigureAwait(false);
            if (material is null) return NpcShopPurchaseResult.Refused(NpcShopRejection.UnsupportedItem);
            spaces.Add(material.Destination.Space);
            if (material.Destination.Space != BusinessInventorySpace.SharedMaterial && ItemSlotRuleService.AllowsQuickSlot(material))
                spaces.Add(BusinessInventorySpace.QuickSlot);
        }
        var bags = new Dictionary<BusinessInventorySpace, IBusinessItemContainer>();
        var held = new Dictionary<BusinessInventorySpace, IReadOnlyList<ItemReference>>();
        foreach (var space in spaces)
        {
            var bag = inventories.GetStore(session.CharacterId, BusinessInventoryOwnership.StoreOf(space))
                .FindContainer(space);
            if (bag is null) return NpcShopPurchaseResult.Refused(NpcShopRejection.NoRoom);
            bags.Add(space, bag);
            held.Add(space, await bag.GetAllAsync(cancellationToken).ConfigureAwait(false));
        }

        var boundedPlacement = InventoryCapacityPlacement.Limit(quote.Placement,
            await bags[quote.Placement.Destination.Space].OpenSlotCountAsync(cancellationToken).ConfigureAwait(false));
        if (boundedPlacement is null) return NpcShopPurchaseResult.Refused(NpcShopRejection.NoRoom);
        quote = quote with { Placement = boundedPlacement };
        NpcShopPurchaseKey? purchaseKey = null;
        NpcShopPurchaseCount? purchaseCount = null;
        if (quote.Definition.Limit is { } limit)
        {
            purchaseKey = await KeyAsync(session, npcId, itemId, limit, now, cancellationToken).ConfigureAwait(false);
            var bought = await purchases.ReadAsync(purchaseKey, cancellationToken).ConfigureAwait(false);
            if (quote.Count > limit.Count - bought)
                return NpcShopPurchaseResult.Refused(NpcShopRejection.PurchaseLimitReached);
            purchaseCount = new(itemId, checked(bought + quote.Count));
        }

        var gold = await character.GoldAsync(cancellationToken).ConfigureAwait(false);
        var planned = rules.Plan(quote, held, gold, Dfo.Server.Application.Inventory.EquipmentQualitySeeds.NewRandom());
        if (planned.Plan is not { } plan)
            return NpcShopPurchaseResult.Refused(planned.Rejection);

        var skillPoints = await character.RemainingSkillPointsAsync(cancellationToken).ConfigureAwait(false);
        if (skillPoints is null)
            return NpcShopPurchaseResult.Refused(NpcShopRejection.NoSession);
        var wallet = await wallets.ReadAsync(session.AccountId, cancellationToken).ConfigureAwait(false);
        if (wallet is null)
            return NpcShopPurchaseResult.Refused(NpcShopRejection.NoSession);
        var cera = checked((int)wallet.Cera);

        footprint.RecordInventorySlots(session,
            plan.MaterialChanges.Select(change => change.Slot).Concat(plan.GrantedSlots.Select(grant => grant.Slot)).Distinct().ToArray());
        if (quote.GoldCost > 0)
        {
            footprint.DemandActive(session);
            gold = await character.TrySpendGoldAsync(quote.GoldCost, cancellationToken).ConfigureAwait(false)
                ?? throw new NpcShopPurchaseRejectedException(NpcShopRejection.InsufficientGold);
        }
        foreach (var change in plan.MaterialChanges)
        {
            var bag = bags[change.Slot.Space];
            var existing = await bag.GetAsync(change.Slot.Index, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Shop material disappeared after planning.");
            footprint.DemandActive(session);
            await ItemContainerOperations.ConsumeAsync(bag, existing, existing.Count - (change.Core?.Count ?? 0), lifecycle, cancellationToken).ConfigureAwait(false);
        }
        foreach (var grant in plan.GrantedSlots)
        {
            var bag = bags[grant.Slot.Space];
            footprint.DemandActive(session);
            await grants.ApplyPlannedAsync(bag, grant.Slot.Index, grant.Core, cancellationToken).ConfigureAwait(false);
        }
        footprint.DemandActive(session);
        if (purchaseKey is not null
            && !await purchases.TryAddAsync(purchaseKey, quote.Count, quote.Definition.Limit!.Count, cancellationToken)
                .ConfigureAwait(false))
            throw new NpcShopPurchaseRejectedException(NpcShopRejection.PurchaseLimitReached);

        return new(NpcShopRejection.None, new(session, itemId, quote.Count, gold, skillPoints.Page0Sp,
            cera, quote.GoldCost > 0, plan.MaterialChanges, plan.GrantedSlots, now) { PurchaseCount = purchaseCount });
    }

    public async ValueTask<NpcShopPurchaseCountsResult> PurchaseCountsAsync(
        SelectedSessionIdentity session, int npcId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!sessions.IsInWorld(session))
            return new(NpcShopRejection.NoSession, []);
        if (npcId == TreasureCityRuleService.ExchangeNpcId
            && !await CanUseTreasureCityExchangeAsync(session, now, cancellationToken).ConfigureAwait(false))
            return new(NpcShopRejection.ShopUnavailable, []);
        if (!await roundTable.CanShopAsync(session, npcId, cancellationToken).ConfigureAwait(false)
            || !await threeKingdoms.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await captureAntonie.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await luckyBalloon.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await hugePumpkin.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await hotDeals.CanAccessNpcShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await growthSupport.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await yundyShop.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await snorkeling.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await training.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await guessNumber.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await bingo.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await jewelryBattle.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false)
            || !await fishing.CanAccessShopAsync(session, npcId, null, now, cancellationToken).ConfigureAwait(false)
            || !await farm.CanAccessShopAsync(session, npcId, now, cancellationToken).ConfigureAwait(false))
            return new(NpcShopRejection.ShopUnavailable, []);
        var identity = await characters.Get(session.CharacterId).IdentityAsync(cancellationToken).ConfigureAwait(false);
        if (identity is null)
            return new(NpcShopRejection.NoSession, []);
        var access = await GuildAccessAsync(session, npcId, null, null, now, cancellationToken).ConfigureAwait(false);
        if (!access.Allowed || !await beanstalk.CanAccessShopAsync(session, npcId, cancellationToken).ConfigureAwait(false))
            return new(NpcShopRejection.ShopUnavailable, []);
        var expertJob = await ReadExpertJobAsync(session.CharacterId, cancellationToken).ConfigureAwait(false);
        var limited = await rules.LimitedItemsAsync(npcId, identity.Job, cancellationToken, access.ActiveVariant, expertJob).ConfigureAwait(false);
        if (limited is null)
            return new(NpcShopRejection.ShopUnavailable, []);
        var result = new List<NpcShopPurchaseCount>();
        foreach (var item in limited)
        {
            var key = await KeyAsync(session, npcId, item.ItemId, item.Limit!, now, cancellationToken).ConfigureAwait(false);
            var bought = await purchases.ReadAsync(key, cancellationToken)
                .ConfigureAwait(false);
            if (bought > 0)
                result.Add(new(item.ItemId, bought));
        }
        return new(NpcShopRejection.None, result);
    }

    private async ValueTask<bool> CanUseTreasureCityExchangeAsync(SelectedSessionIdentity session, DateTimeOffset now,
        CancellationToken ct) => onlineCharacters.StandingOf(session)?.Position is { } position
        && await treasureCityExchange.ReadDisplayAsync(position.TownId, position.AreaId, now, ct).ConfigureAwait(false)
            is { Visible: true };

    private async ValueTask<NpcShopExpertJob> ReadExpertJobAsync(CharacterId owner, CancellationToken ct)
    {
        var state = await expertJobs.ReadAsync(owner, ct).ConfigureAwait(false);
        return await expertJobs.DescribeAsync(state, ct).ConfigureAwait(false) is { } progress
            ? new(state.Type, progress.Level) : default;
    }

    private async ValueTask<(bool Allowed, int? ActiveVariant)> GuildAccessAsync(SelectedSessionIdentity session,
        int npcId, int? itemId, int? shopId, DateTimeOffset now, CancellationToken ct)
    {
        if (NpcShopRuleService.AccessFor(npcId, itemId) is not { } access)
            return (false, null);
        var visit = access.RequiredArea is { } area
            ? await halls.VisitAsync(session, area, ct).ConfigureAwait(false) : null;
        if (!access.AllowsMember(visit?.Membership.Member))
            return (false, null);
        var variant = access.UsesMedalShop && visit is not null
            ? await guildDungeons.ReadMedalShopAsync(visit.Membership.Guild.Id, now, ct).ConfigureAwait(false) : null;
        return (access.AllowsVariant(shopId, variant), variant);
    }

    private ValueTask<NpcShopPurchaseKey> KeyAsync(SelectedSessionIdentity session, int npcId, int itemId,
        NpcShopPurchaseLimit limit, DateTimeOffset now, CancellationToken ct) =>
        snorkeling.ScopePurchaseCounterAsync(new(limit.Scope == NpcShopLimitScope.Account ? "account" : "character",
            limit.Scope == NpcShopLimitScope.Account ? session.AccountId.Value : session.CharacterId.Value,
            RoundTableQuestPolicy.PurchaseCounterNpc(npcId, itemId), itemId, rules.PurchasePeriod(limit, now)), ct);

}
