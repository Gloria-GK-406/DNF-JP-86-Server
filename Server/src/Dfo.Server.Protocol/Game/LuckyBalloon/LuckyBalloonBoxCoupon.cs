using Dfo.Server.Data.Inventory;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.QuestClearCoupon;

namespace Dfo.Server.Protocol.Game.LuckyBalloon;

/// <summary>Stackable action 149 opens a Lucky Balloon box.</summary>
internal sealed class LuckyBalloonBoxCoupon(ILuckyBalloonDomainService balloon, IOpeningInventoryDomainService inventory,
    ICommandProjections projections, TimeProvider clock) : IQuestClearCouponAction
{
    internal const uint Action = 149;

    public string Name => "LuckyBalloonBox";
    public IReadOnlyCollection<uint> Actions => [Action];

    public async ValueTask<QuestClearCouponSettlement> UseAsync(QuestClearCouponLine line, IEffectFootprintRecorder footprint,
        CancellationToken ct)
    {
        var source = await inventory.SourceAsync(line.Session, line.Source, clock.GetUtcNow(), ct).ConfigureAwait(false);
        var used = await balloon.TryOpenBoxAsync(line.Session, line.Source, source, footprint, ct).ConfigureAwait(false);
        if (used is not { Outcome: LuckyBalloonBoxOpened box, OpeningReceipt: { } receipt })
            throw new OpeningRejectedException(OpeningRejection.ItemUnusable, $"Lucky Balloon box rejected: {used?.Status}.");
        return new Opened(receipt, box);
    }

    public async ValueTask<bool> ProjectAsync(QuestClearCouponLine line, QuestClearCouponSettlement settled, CancellationToken ct)
    {
        var opened = (Opened)settled;
        await line.CompleteAsync(projections, opened.Receipt, [new LuckyBalloonBoardMessage(opened.Box.State)], ct)
            .ConfigureAwait(false);
        return true;
    }

    private sealed record Opened(OpeningInventoryReceipt Receipt, LuckyBalloonBoxOpened Box) : QuestClearCouponSettlement;
}
