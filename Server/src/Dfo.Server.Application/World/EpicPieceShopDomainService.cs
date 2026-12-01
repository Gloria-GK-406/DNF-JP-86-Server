using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Transactions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class EpicPieceShopDomainService(IEpicPieceShopRunDomainService runs, EpicPieceShopRuleService rules,
    IEpicBookDomainService book, ICharacterDomainService characters, ISelectedSessionDomainService sessions,
    IDomainTransactionAccessor transactions) : IEpicPieceShopDomainService
{
    public ValueTask<EpicPieceShopResult> HandleAsync(SelectedSessionIdentity session, EpicPieceShopAction action,
        int targetPieceId, CancellationToken ct)
    {
        var transaction = transactions.Current ?? throw new InvalidOperationException("Epic piece exchange requires a transaction.");
        if (!sessions.IsInWorld(session) || rules.Terms is not { } terms || runs.FindShop(session) is not { } visit
            || visit.Offer is { Completed: true }) return ValueTask.FromResult(EpicPieceShopResult.Refused);

        return action switch
        {
            EpicPieceShopAction.SelectTarget => SelectAsync(session, visit, terms, targetPieceId, ct),
            EpicPieceShopAction.ChangeMaterials when visit.Offer is { } offer && offer.PresentedRoomVersion == visit.RoomVersion
                => ChangeAsync(session, visit, offer, terms, transaction, ct),
            EpicPieceShopAction.Complete when visit.Offer is { } offer && offer.PresentedRoomVersion == visit.RoomVersion
                => CompleteAsync(session, visit, offer, terms, transaction, ct),
            _ => ValueTask.FromResult(EpicPieceShopResult.Refused),
        };
    }

    private async ValueTask<EpicPieceShopResult> SelectAsync(SelectedSessionIdentity session, EpicPieceShopVisit visit,
        EpicPieceShopTerms terms, int targetPieceId, CancellationToken ct)
    {
        if (visit.Offer is { } offer)
        {
            if (offer.TargetPieceId != targetPieceId) return EpicPieceShopResult.Refused;
            if (offer.PresentedRoomVersion == visit.RoomVersion) return new(true, offer);
            var restored = offer with { PresentedRoomVersion = visit.RoomVersion };
            return runs.TryStageOffer(session, visit, restored)
                ? new(true, restored, RestoreListChanges: offer.ListChanges) : EpicPieceShopResult.Refused;
        }

        var materials = await rules.DrawAsync(terms, targetPieceId, [], ct).ConfigureAwait(false);
        if (materials.IsEmpty) return EpicPieceShopResult.Refused;
        var quote = new EpicPieceShopOffer(targetPieceId, materials, terms.RequiredPerKind, 0, visit.RoomVersion);
        return runs.TryStageOffer(session, visit, quote) ? new(true, quote) : EpicPieceShopResult.Refused;
    }

    private async ValueTask<EpicPieceShopResult> ChangeAsync(SelectedSessionIdentity session, EpicPieceShopVisit visit,
        EpicPieceShopOffer offer, EpicPieceShopTerms terms, IDomainTransaction transaction, CancellationToken ct)
    {
        if (offer.ListChanges >= terms.ListChangeLimit) return EpicPieceShopResult.Refused;
        var materials = await rules.DrawAsync(terms, offer.TargetPieceId, offer.Materials, ct).ConfigureAwait(false);
        if (materials.IsEmpty || await characters.Get(session.CharacterId).TrySpendGoldAsync(terms.ListChangeGold, ct)
            .ConfigureAwait(false) is not { } gold) return EpicPieceShopResult.Refused;

        var updated = offer with { Materials = materials, ListChanges = offer.ListChanges + 1 };
        if (!runs.TryStageOffer(session, visit, updated)) return RefuseAndRollback(transaction);
        return new(true, updated, Gold: gold);
    }

    private async ValueTask<EpicPieceShopResult> CompleteAsync(SelectedSessionIdentity session, EpicPieceShopVisit visit,
        EpicPieceShopOffer offer, EpicPieceShopTerms terms, IDomainTransaction transaction, CancellationToken ct)
    {
        var held = (await book.GetBalancesAsync(session.AccountId, ct).ConfigureAwait(false))
            .ToDictionary(x => x.PieceId, x => x.Count);
        if (held.GetValueOrDefault(offer.TargetPieceId) > int.MaxValue - terms.Provided
            || offer.Materials.Any(id => held.GetValueOrDefault(id) < offer.RequiredPerKind)) return EpicPieceShopResult.Refused;

        var balances = new List<EpicPieceBalance>(offer.Materials.Length + 1);
        foreach (var id in offer.Materials)
        {
            var balance = await book.TrySpendPiecesAsync(session.AccountId, id, offer.RequiredPerKind, ct).ConfigureAwait(false);
            if (balance is null) return RefuseAndRollback(transaction);
            balances.Add(balance);
        }
        var added = await book.AddPiecesAsync(session.AccountId, offer.TargetPieceId, terms.Provided, ct).ConfigureAwait(false);
        if (added.Added != terms.Provided || !runs.TryStageOffer(session, visit, offer with { Completed = true }))
            return RefuseAndRollback(transaction);
        balances.Add(new(added.PieceId, added.Total));
        return new(true, Balances: balances);
    }

    private static EpicPieceShopResult RefuseAndRollback(IDomainTransaction transaction)
    {
        transaction.RequireRollback();
        return EpicPieceShopResult.Refused;
    }
}
