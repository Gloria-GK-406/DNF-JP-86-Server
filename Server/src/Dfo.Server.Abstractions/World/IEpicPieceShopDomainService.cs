using System.Collections.Immutable;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.World;

public enum EpicPieceShopAction { SelectTarget, ChangeMaterials, Complete }

public sealed record EpicPieceShopOffer(int TargetPieceId, ImmutableArray<int> Materials, int RequiredPerKind,
    int ListChanges, long PresentedRoomVersion, bool Completed = false);

public sealed record EpicPieceShopResult(bool Succeeded, EpicPieceShopOffer? Offer = null,
    int? Gold = null, IReadOnlyList<EpicPieceBalance>? Balances = null, int RestoreListChanges = 0)
{
    public static EpicPieceShopResult Refused { get; } = new(false);
}

public interface IEpicPieceShopDomainService
{
    ValueTask<EpicPieceShopResult> HandleAsync(SelectedSessionIdentity session, EpicPieceShopAction action,
        int targetPieceId, CancellationToken cancellationToken);
}

public sealed record EpicPieceShopVisit(DungeonRunId RunId, long RoomVersion, EpicPieceShopOffer? Offer);

public interface IEpicPieceShopRunDomainService
{
    EpicPieceShopVisit? FindShop(SelectedSessionIdentity session);
    bool TryStageOffer(SelectedSessionIdentity session, EpicPieceShopVisit visit, EpicPieceShopOffer offer);
}
