using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.QuestClearCoupon;
using Dfo.Server.Application.Commands;

namespace Dfo.Server.Protocol.Game.Snorkeling;

/// <summary>Stackable actions 154 and 155 spend a dive chance ticket or an upgrade ticket.</summary>
internal sealed class SnorkelingTicketCoupon(ISnorkelingDomainService snorkeling, ICommandWorkUnits units,
    ICommandProjections projections, TimeProvider clock) : IQuestClearCouponAction
{
    internal const uint ChanceAction = 154;
    internal const uint UpgradeAction = 155;

    public string Name => "Snorkeling";
    public IReadOnlyCollection<uint> Actions => [ChanceAction, UpgradeAction];

    public async ValueTask<QuestClearCouponSettlement> UseAsync(QuestClearCouponLine line, IEffectFootprintRecorder footprint,
        CancellationToken ct) =>
        new QuestClearCouponReceipt(await snorkeling.UseTicketAsync(line.Session, line.Source,
            line.Request.Action == UpgradeAction, clock.GetUtcNow(), footprint, ct).ConfigureAwait(false));

    public async ValueTask<bool> ProjectAsync(QuestClearCouponLine line, QuestClearCouponSettlement settled, CancellationToken ct)
    {
        var receipt = ((QuestClearCouponReceipt)settled).Inventory;
        var snapshot = await units.ReadOnlyAsync(line.Execution, new("ReadSnorkeling", [line.Recipient]), async token =>
            new SnorkelingSnapshot(await snorkeling.ReadAsync(line.Session.AccountId, receipt.PreparedAt, token).ConfigureAwait(false)), ct)
            .ConfigureAwait(false);
        await line.CompleteAsync(projections, receipt, snapshot.State is { } state ? [new SnorkelingStateMessage(state)] : [], ct)
            .ConfigureAwait(false);
        return true;
    }
}
