using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Application.Inventory;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

/// <summary>Using a native Bingo box from the inventory opens it.</summary>
internal sealed class BingoBoxUse(IBingoNativeDomainService bingo, BingoNativeRuleService rules) : IStackableUseParticipant
{
    public IReadOnlyCollection<int> ItemIds => rules.BoxItemIds;

    public async ValueTask<ItemUseApplication> UseAsync(SelectedSessionIdentity session, BusinessSlot source, ItemReference item,
        IEffectFootprintRecorder footprint, CancellationToken ct) =>
        await bingo.TryOpenBoxAsync(session, source, item, footprint, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Bingo refused its own box {item.ItemId}.");
}
