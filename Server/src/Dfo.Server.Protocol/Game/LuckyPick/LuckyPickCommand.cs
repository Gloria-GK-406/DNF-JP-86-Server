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
        IReadOnlyList<IGameServerMessage> frames;
        var awarded = false;
        if (kind == ClientMessageType.GameDrawLuckyPick)
        {
            var result = await units.WriteAsync(context, new("lucky-pick", [new(session, connection, command.Input.Metadata)]),
                (_, token) => picks.PickAsync(session, command.Input.Cell, clock.GetUtcNow(), token), ct).ConfigureAwait(false);
            awarded = result.Awarded;
            frames = result.Board is { } board && result.Revealed is null
                ? [new LuckyPickDrawMessage(result), new LuckyPickBoardMessage(board)]
                : [new LuckyPickDrawMessage(result)];
        }
        else
        {
            var board = await picks.ReadAsync(session.AccountId, clock.GetUtcNow(), ct).ConfigureAwait(false);
            // Opening the board invokes the native chance-grant request. A success response
            // shows the grant popup even if the balance is unchanged; only the snapshot is a refresh.
            frames = kind == ClientMessageType.GameRefreshLuckyPickChance
                ? board is null ? [new LuckyPickChanceNotGrantedMessage()]
                    : [new LuckyPickBoardMessage(board), new LuckyPickChanceNotGrantedMessage()]
                : [new LuckyPickBoardMessage(board)];
        }
        if (sessions.IsInWorld(session))
            await outbox.RegisterSessionExplicitAsync(session, new(frames, []), ct).ConfigureAwait(false);
        return awarded;
    }
}
