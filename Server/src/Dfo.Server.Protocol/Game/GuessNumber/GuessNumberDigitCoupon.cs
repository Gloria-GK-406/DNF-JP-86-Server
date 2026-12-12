using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Protocol.Game.QuestClearCoupon;

namespace Dfo.Server.Protocol.Game.GuessNumber;

/// <summary>Stackable action 150 opens one digit of the number.</summary>
internal sealed class GuessNumberDigitCoupon(IGuessNumberDomainService guessNumber, ICommandProjections projections,
    TimeProvider clock) : IQuestClearCouponAction
{
    internal const uint Action = 150;

    public string Name => "GuessNumberDigit";
    public IReadOnlyCollection<uint> Actions => [Action];

    public async ValueTask<QuestClearCouponSettlement> UseAsync(QuestClearCouponLine line, IEffectFootprintRecorder footprint,
        CancellationToken ct) =>
        new Opened(await guessNumber.UseDigitAsync(line.Session, line.Source, clock.GetUtcNow(), footprint, ct).ConfigureAwait(false));

    public async ValueTask<bool> ProjectAsync(QuestClearCouponLine line, QuestClearCouponSettlement settled, CancellationToken ct)
    {
        var used = ((Opened)settled).Use;
        await line.CompleteAsync(projections, used.Inventory,
            [new GuessNumberStateMessage(used.State), GuessNumberNotice.OpenedDigit(used.Digit)], ct).ConfigureAwait(false);
        return true;
    }

    private sealed record Opened(GuessNumberDigitUse Use) : QuestClearCouponSettlement;
}
