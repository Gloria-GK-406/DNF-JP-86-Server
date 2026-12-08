using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Persistence;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface ISnorkelingDomainService
{
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now, CancellationToken ct);
    ValueTask<NpcShopPurchaseKey> ScopePurchaseCounterAsync(NpcShopPurchaseKey key, CancellationToken ct);
    ValueTask<SnorkelingProgress?> ReadAsync(AccountId account, DateTimeOffset now, CancellationToken ct);
    ValueTask<SnorkelingResult?> DiveAsync(SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct);
    ValueTask RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset now, CancellationToken ct);
    ValueTask<OpeningInventoryReceipt> UseTicketAsync(SelectedSessionIdentity session, BusinessSlot slot,
        bool upgrade, DateTimeOffset now, IEffectFootprintRecorder footprint, CancellationToken ct);
}

public interface ISnorkelingPersistence
{
    ValueTask<SnorkelingProgress> ReadAsync(AccountId account, string season, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, SnorkelingProgress progress, CancellationToken ct);
    ValueTask<bool> TryRecordClearAsync(int eventId, AccountId account, string season, Guid run, CancellationToken ct);
}
