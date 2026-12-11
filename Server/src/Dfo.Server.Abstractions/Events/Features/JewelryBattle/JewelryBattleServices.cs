using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface IJewelryBattlePersistence
{
    ValueTask<JewelryBattleProgress?> ReadAsync(AccountId account, string season, CancellationToken ct);
    ValueTask<bool> HasReceivedDailyTicketAsync(AccountId account, DateOnly day, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, JewelryBattleProgress progress, CancellationToken ct);
}

public sealed record JewelryBattleAdmission(JewelryBattleStartStatus Status,
    JewelryBattleView? View = null, MaterialDebit? Debit = null);

public sealed record JewelryBattleResult(JewelryBattleView? View = null, uint? Score = null, int Coins = 0)
{
    public static JewelryBattleResult NoProjection { get; } = new();
}

public interface IJewelryBattleDomainService : IOnlineTicketRefillDomainService
{
    /// <summary>The fragments that compound through the stackable action instead of feeding the Beanstalk.</summary>
    IReadOnlyCollection<int> FragmentItemIds { get; }
    ValueTask<OpeningInventoryReceipt> UseFragmentAsync(SelectedSessionIdentity session, BusinessSlot slot,
        DateTimeOffset now, IEffectFootprintRecorder footprint, CancellationToken ct);
    ValueTask<JewelryBattleView?> ViewAsync(AccountId account, DateTimeOffset now, CancellationToken ct);
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset now, CancellationToken ct);
    ValueTask<JewelryBattleAdmission> StartAsync(SelectedSessionIdentity session, uint difficulty,
        DateTimeOffset now, CancellationToken ct);
    ValueTask<JewelryBattleResult> ReportAsync(SelectedSessionIdentity session, uint finish, uint partial, uint total,
        DateTimeOffset now, CancellationToken ct);
}
