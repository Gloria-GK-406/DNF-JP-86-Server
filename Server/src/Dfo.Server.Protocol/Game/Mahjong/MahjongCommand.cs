using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.Mahjong;

internal sealed class MahjongHandler(ICommandBus commands) : ClientMessageHandler<MahjongRequest>,
    IProtocolCommandMessageHandler<MahjongCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, MahjongRequest request, CancellationToken ct)
        => _ = await commands.SendAsync(new MahjongCommand(context, request), ct).ConfigureAwait(false);
}

internal sealed record MahjongCommand(NetworkDispatchContext Dispatch, MahjongRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class MahjongCommandHandler(ISelectedSessionDomainService sessions, IMahjongDomainService mahjong,
    ICommandWorkUnits units, ICommandProjections projections, TimeProvider clock) : ICommandHandler<MahjongCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, MahjongCommand command, CancellationToken ct)
    {
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata)
            || !sessions.TryGetInWorld(command.Dispatch.Connection.ConnectionId, out var session))
            return false;

        var result = await units.WriteAsync(execution, new("play-mahjong", [new(session, command.Dispatch.Connection, input.Metadata)]),
            (_, token) => mahjong.PlayAsync(session, input.Action, input.Value, clock.GetUtcNow(), token), ct).ConfigureAwait(false);
        await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]),
            new MahjongMoveApplied(session, input.Metadata.Type, input.Action, result), ct).ConfigureAwait(false);
        return result.Succeeded;
    }
}

internal sealed record MahjongMoveApplied(SelectedSessionIdentity Session, ushort Type, MahjongAction Action, MahjongMove Move)
    : INotification<MahjongMoveApplied>;

internal sealed class MahjongMoveAppliedHandler(ISelectedSessionDomainService sessions) : INotificationHandler<MahjongMoveApplied>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(NotificationRecipient recipient,
        MahjongMoveApplied notice, CancellationToken ct)
    {
        if (recipient.ConnectionId != notice.Session.ConnectionId || recipient.CharacterId != notice.Session.CharacterId
            || !sessions.IsInWorld(notice.Session))
            return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>([]);

        List<IServerNetworkMessage> frames = [];
        // The window reads the projected hand as soon as the successful CMD starts its animation.
        if (notice.Move.Board is { } board)
            frames.Add(new MahjongHandMessage(board));
        frames.Add(new MahjongResponse(notice.Type, notice.Action, notice.Move.Board));
        if (notice.Move.Attempts is { } attempts)
            frames.Add(new MahjongCountMessage(attempts));
        return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>(frames);
    }
}
