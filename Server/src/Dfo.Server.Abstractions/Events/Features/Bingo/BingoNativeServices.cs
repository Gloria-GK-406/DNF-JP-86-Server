using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface IBingoNativeDefinitionSource
{
    ValueTask<BingoNativeContent?> ReadAsync(CancellationToken ct);
}

public interface IBingoNativePersistence
{
    ValueTask<BingoNativeProgress?> ReadAsync(AccountId account, string season, int week, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, int week, BingoNativeProgress progress, CancellationToken ct);
}

public sealed record BingoNativeCompletionStart(BingoNativeProgress Progress, int Lines);

public sealed record BingoNativeResult(BingoNativeStatus Status, BingoNativeView? View = null, byte Drawn = 0,
    OpeningInventoryReceipt? Inventory = null, BingoNativeCompletionStart? CompletionStart = null);

/// <summary>A native Bingo box opened from the inventory.</summary>
public sealed record BingoBoxOpened(BingoNativeResult Result) : ItemUseOutcome;

public interface IBingoNativeDomainService
{
    ValueTask<BingoNativeView?> ViewAsync(SelectedSessionIdentity player, DateTimeOffset at, CancellationToken ct);
    ValueTask<BingoNativeResult> PlayAsync(SelectedSessionIdentity player, BingoNativeAction action, uint operand,
        IEffectFootprintRecorder footprint, CancellationToken ct);
    ValueTask<ItemUseApplication?> TryOpenBoxAsync(SelectedSessionIdentity player, BusinessSlot slot,
        ItemReference item, IEffectFootprintRecorder footprint, CancellationToken ct);
}
