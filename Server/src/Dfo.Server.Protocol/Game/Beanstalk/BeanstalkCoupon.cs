using Dfo.Server.Data.Inventory;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.QuestClearCoupon;
using Dfo.Server.Abstractions.Sessions;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.Beanstalk;

/// <summary>Stackable action 0x83 crafts with a Beanstalk material or feeds the stalk.</summary>
internal sealed class BeanstalkCoupon(IBeanstalkDomainService beanstalk, ISelectedSessionDomainService sessions,
    ICommandProjections projections, IGameCommandOutbox outbox, TimeProvider clock, ILogger<BeanstalkCoupon> logger)
    : IQuestClearCouponAction
{
    internal const uint Action = 0x83;

    /// <summary>The refusal a missing material shows on this action; any other failure stays silent.</summary>
    internal static byte MissingMaterialCode(Exception failure) =>
        failure is OpeningRejectedException { Reason: OpeningRejection.MissingMaterial } ? (byte)0x16 : QuestClearCouponPayloadCodec.SilentFailure;

    public string Name => "Beanstalk";
    public IReadOnlyCollection<uint> Actions => [Action];

    public byte RefusalCode(Exception failure) => MissingMaterialCode(failure);

    public async ValueTask<QuestClearCouponSettlement> UseAsync(QuestClearCouponLine line, IEffectFootprintRecorder footprint,
        CancellationToken ct) =>
        await beanstalk.UseStackableAsync(line.Session, line.Source, clock.GetUtcNow(), footprint, ct).ConfigureAwait(false) switch
        {
            BeanstalkStackableResult.Crafted crafted => new QuestClearCouponReceipt(crafted.Inventory),
            BeanstalkStackableResult.Cultivated cultivated => new Fed(cultivated.Feed),
            _ => throw new InvalidOperationException("Unknown Beanstalk stackable result."),
        };

    public async ValueTask<bool> ProjectAsync(QuestClearCouponLine line, QuestClearCouponSettlement settled, CancellationToken ct)
    {
        if (settled is QuestClearCouponReceipt crafted)
        {
            await line.CompleteAsync(projections, crafted.Inventory, [], ct).ConfigureAwait(false);
            return true;
        }
        var feed = ((Fed)settled).Result;
        if (!sessions.IsInWorld(line.Session)) return false;
        await outbox.RegisterBatchAsync(line.Dispatch.Connection,
            BeanstalkFeedProjection.Messages(line.Accepted, line.Request.SourceSlot, feed, clock.GetUtcNow()), ct).ConfigureAwait(false);
        logger.LogInformation("Beanstalk feed committed from inventory character={Character} slot={Slot} stage={Stage}",
            line.Session.CharacterId, line.Request.SourceSlot, feed.Stage);
        return true;
    }

    private sealed record Fed(BeanstalkFeedResult Result) : QuestClearCouponSettlement;
}
