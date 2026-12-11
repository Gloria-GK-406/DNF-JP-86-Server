using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

/// <summary>Using the Lucky Balloon box from the inventory opens it.</summary>
internal sealed class LuckyBalloonBoxUse(ILuckyBalloonDomainService balloon, LuckyBalloonRuleService rules) : IStackableUseParticipant
{
    public IReadOnlyCollection<int> ItemIds => [rules.BoxItemId];

    public async ValueTask<ItemUseApplication> UseAsync(SelectedSessionIdentity session, BusinessSlot source, ItemReference item,
        IEffectFootprintRecorder footprint, CancellationToken ct) =>
        await balloon.TryOpenBoxAsync(session, source, item, footprint, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Lucky Balloon refused its own box {item.ItemId}.");
}
