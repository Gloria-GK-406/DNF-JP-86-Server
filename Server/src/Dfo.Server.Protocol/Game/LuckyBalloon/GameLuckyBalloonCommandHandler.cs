using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;

namespace Dfo.Server.Protocol.Game.LuckyBalloon;

internal sealed class GameLuckyBalloonCommandHandler(ISelectedSessionDomainService sessions, ILuckyBalloonDomainService balloons,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<GameLuckyBalloonCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameLuckyBalloonCommand command, CancellationToken ct)
    {
        if (sessions.FindByConnection(command.Dispatch.Connection.ConnectionId) is not { } session || !sessions.IsInWorld(session))
            return false;
        var input = command.Input;
        var recipient = new SelectedSessionRecipient(session, command.Dispatch.Connection, input.Metadata);
        var result = GameRequestFreshness.IsStale(input.Metadata)
            ? new LuckyBalloonResult(LuckyBalloonOutcome.Duplicate)
            : await units.WriteAsync(execution, new("LuckyBalloonPlay", [recipient], Footprint: CommandFootprintMode.NonRequest),
                (unit, token) => balloons.PlayAsync(session, input.Action, clock.GetUtcNow(), unit.Footprint, token), ct).ConfigureAwait(false);
        await outbox.RegisterSessionExplicitAsync(session, LuckyBalloonPlayerProjection.Compose(result, nativeAck: true), ct)
            .ConfigureAwait(false);
        return LuckyBalloonPlayerProjection.Succeeded(result);
    }
}
