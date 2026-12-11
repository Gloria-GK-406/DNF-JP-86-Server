using Dfo.Server.Data.Inventory;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.QuestClearCoupon;

namespace Dfo.Server.Protocol.Game.Bingo;

/// <summary>Stackable action 55 opens a native Bingo box.</summary>
internal sealed class BingoBoxCoupon(IBingoNativeDomainService bingo, IOpeningInventoryDomainService inventory,
    ICommandProjections projections, TimeProvider clock) : IQuestClearCouponAction
{
    internal const uint Action = 55;

    public string Name => "BingoBox";
    public IReadOnlyCollection<uint> Actions => [Action];

    public async ValueTask<QuestClearCouponSettlement> UseAsync(QuestClearCouponLine line, IEffectFootprintRecorder footprint,
        CancellationToken ct)
    {
        var source = await inventory.SourceAsync(line.Session, line.Source, clock.GetUtcNow(), ct).ConfigureAwait(false);
        var used = await bingo.TryOpenBoxAsync(line.Session, line.Source, source, footprint, ct).ConfigureAwait(false);
        if (used?.Outcome is not BingoBoxOpened { Result: { Inventory: not null } opened })
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, "Native Bingo cube use was rejected.");
        return new Opened(opened);
    }

    public async ValueTask<bool> ProjectAsync(QuestClearCouponLine line, QuestClearCouponSettlement settled, CancellationToken ct)
    {
        var opened = ((Opened)settled).Result;
        await line.CompleteAsync(projections, opened.Inventory!, BingoNativeFrames.Opened(opened), ct).ConfigureAwait(false);
        return true;
    }

    private sealed record Opened(BingoNativeResult Result) : QuestClearCouponSettlement;
}
