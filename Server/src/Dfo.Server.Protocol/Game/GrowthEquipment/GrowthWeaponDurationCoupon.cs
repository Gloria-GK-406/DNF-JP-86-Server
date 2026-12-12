using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.QuestClearCoupon;

namespace Dfo.Server.Protocol.Game.GrowthEquipment;

/// <summary>Stackable action 0x58 makes a growth weapon permanent; the target's main slot rides in the third operand.</summary>
internal sealed class GrowthWeaponDurationCoupon(IGrowthEquipmentDomainService growthEquipment, ICommandProjections projections,
    TimeProvider clock) : IQuestClearCouponAction
{
    internal const uint Action = 0x58;

    public string Name => "GrowthWeaponDuration";
    public IReadOnlyCollection<uint> Actions => [Action];

    public bool AcceptsOperands(uint reserved2, uint reserved3) => reserved2 == 0 && reserved3 is >= 3 and <= 351;

    public async ValueTask<QuestClearCouponSettlement> UseAsync(QuestClearCouponLine line, IEffectFootprintRecorder footprint,
        CancellationToken ct)
    {
        footprint.DemandEffects(new(line.Session.AccountId, line.Session.CharacterId, line.Session));
        var target = OpeningWireSlots.FromMain((int)line.Request.Reserved3);
        return new QuestClearCouponReceipt(await growthEquipment.UsePermanentCouponAsync(line.Session, line.Source, target,
            clock.GetUtcNow(), ct).ConfigureAwait(false));
    }

    public async ValueTask<bool> ProjectAsync(QuestClearCouponLine line, QuestClearCouponSettlement settled, CancellationToken ct)
    {
        await line.CompleteAsync(projections, ((QuestClearCouponReceipt)settled).Inventory, [], ct).ConfigureAwait(false);
        return true;
    }
}
