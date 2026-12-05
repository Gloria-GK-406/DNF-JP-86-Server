using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface ICardGameDefinitionSource
{
    CardGameDefinition Read();
}

public interface ICardGamePersistence
{
    ValueTask<CardGameProgress?> LoadAsync(AccountId account, string season, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, CardGameProgress progress, CancellationToken ct);
}

public interface ICardGameDomainService
{
    ValueTask<CardGameProjection?> ProjectionAsync(AccountId account, DateTimeOffset at, CancellationToken ct);
    ValueTask<CardGameProjection?> ProjectArrivalAsync(SelectedSessionIdentity session, byte town, byte area, CancellationToken ct);
    ValueTask<CardGameTurnReceipt?> PlayAsync(SelectedSessionIdentity session, CardGameMove move, CancellationToken ct);
    ValueTask<CardGameCompoundReceipt?> CompoundAsync(SelectedSessionIdentity session, BusinessSlot first, BusinessSlot second,
        IEffectFootprintRecorder footprint, CancellationToken ct);
}

public sealed record CardGameCompoundReceipt(int First, int Second, int Result, bool Upgraded,
    IReadOnlyList<InventorySlotEffectChange> Changes, DateTimeOffset At, CardGameStatus? Status);
