namespace Dfo.Server.Abstractions.Content;

public sealed record EpicPieceShopTerms(int Provided, int RequiredPerKind, int SameTypeKinds,
    int OtherTypeKinds, int ListChangeLimit, int ListChangeGold);

public interface IEpicPieceShopContentSource
{
    EpicPieceShopTerms? Read();
}
