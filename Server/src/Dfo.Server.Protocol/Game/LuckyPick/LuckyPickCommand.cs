using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.LuckyPick;

internal sealed record LuckyPickCommand(NetworkDispatchContext Dispatch, LuckyPickRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class LuckyPickHandler(ICommandBus commands)
    : ClientMessageHandler<LuckyPickRequest>, IProtocolCommandMessageHandler<LuckyPickCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, LuckyPickRequest message,
        CancellationToken ct) => _ = await commands.SendAsync(new LuckyPickCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class LuckyPickCommandHandler(ISelectedSessionDomainService sessions, ILuckyPickDomainService picks,
    TimeProvider clock, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<LuckyPickCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, LuckyPickCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (!sessions.TryGetInWorld(connection.ConnectionId, out var session)) return false;
        var kind = command.Input.MessageType;
        IGameServerMessage frame;
        var awarded = false;
        if (kind == ClientMessageType.GameDrawLuckyPick)
        {
            var result = await units.WriteAsync(context, new("lucky-pick", [new(session, connection, command.Input.Metadata)]),
                (_, token) => picks.PickAsync(session, command.Input.Cell, clock.GetUtcNow(), token), ct).ConfigureAwait(false);
            awarded = result.Awarded;
            frame = new LuckyPickDrawMessage(result);
        }
        else if (kind == ClientMessageType.GameRefreshLuckyPickChance)
        {
            // The native UI opens locally and sends 0256 to request extra chances.
            // A 0254 snapshot here would put the newly opened window into the close queue.
            frame = new LuckyPickChanceNotGrantedMessage();
        }
        else
        {
            var board = await picks.ReadAsync(session.AccountId, clock.GetUtcNow(), ct).ConfigureAwait(false);
            frame = new LuckyPickBoardMessage(board);
        }
        if (sessions.IsInWorld(session))
            await outbox.RegisterSessionExplicitAsync(session, new([frame], []), ct).ConfigureAwait(false);
        return awarded;
    }
}
