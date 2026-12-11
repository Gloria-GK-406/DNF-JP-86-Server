using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.QuestClearCoupon;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Protocol.Game.JewelryBattle;

/// <summary>A jewelry fragment used through the Beanstalk stackable action compounds instead of feeding the stalk.</summary>
internal sealed class JewelryFragmentCoupon(IJewelryBattleDomainService jewelryBattle, ICommandProjections projections,
    TimeProvider clock) : IQuestClearCouponAction
{
    public string Name => "MaterialCompound";
    public IReadOnlyCollection<uint> Actions => [Beanstalk.BeanstalkCoupon.Action];
    public IReadOnlyCollection<int> SourceItemIds => [JewelryBattleView.FragmentItemId];

    public byte RefusalCode(Exception failure) => Beanstalk.BeanstalkCoupon.MissingMaterialCode(failure);

    public async ValueTask<QuestClearCouponSettlement> UseAsync(QuestClearCouponLine line, IEffectFootprintRecorder footprint,
        CancellationToken ct) =>
        new QuestClearCouponReceipt(await jewelryBattle.UseFragmentAsync(line.Session, line.Source, clock.GetUtcNow(), footprint, ct)
            .ConfigureAwait(false));

    public async ValueTask<bool> ProjectAsync(QuestClearCouponLine line, QuestClearCouponSettlement settled, CancellationToken ct)
    {
        await line.CompleteAsync(projections, ((QuestClearCouponReceipt)settled).Inventory, [], ct).ConfigureAwait(false);
        return true;
    }
}
