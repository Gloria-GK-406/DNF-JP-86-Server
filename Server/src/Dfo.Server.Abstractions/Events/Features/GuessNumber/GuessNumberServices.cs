using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events;

public interface IGuessNumberPersistence
{
    ValueTask<GuessNumberState?> ReadAsync(string season, AccountId account, CancellationToken ct);
    ValueTask SaveAsync(string season, AccountId account, GuessNumberState state, CancellationToken ct);
}

public sealed record GuessNumberDigitUse(OpeningInventoryReceipt Inventory, GuessNumberState State, int Digit);

public interface IGuessNumberDomainService
{
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, DateTimeOffset at, CancellationToken ct);
    ValueTask<GuessNumberState?> ViewAsync(AccountId account, DateTimeOffset at, CancellationToken ct);
    ValueTask<GuessNumberDigitUse> UseDigitAsync(SelectedSessionIdentity session,
        BusinessSlot slot, DateTimeOffset at, IEffectFootprintRecorder footprint, CancellationToken ct);
    ValueTask<GuessNumberResult> PlayAsync(SelectedSessionIdentity session, int action, int guess, DateTimeOffset at, CancellationToken ct);
}
