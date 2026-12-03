using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.MailRecipientRoster;

public sealed record GameMailRecipientRosterCommand(NetworkDispatchContext Dispatch, MailRecipientRosterRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameMailRecipientRosterCommandHandler(
    ISelectedSessionDomainService sessions,
    IOnlineUserQueryDomainService users,
    ICharacterRosterDomainService characters,
    ICommandWorkUnits units,
    IGameCommandOutbox outbox) : ICommandHandler<GameMailRecipientRosterCommand, bool>
{
    public async ValueTask<bool> HandleAsync(
        CommandExecutionContext context, GameMailRecipientRosterCommand command, CancellationToken cancellationToken)
    {
        var connection = command.Dispatch.Connection;
        if (!sessions.TryGetInWorld(connection.ConnectionId, out var session)
            || !users.TryGetByConnection(connection.ConnectionId, out var user)
            || user is null || !ReferenceEquals(user.Connection, connection)
            || user.AccountId != session.AccountId || user.CurrentCharacterId != session.CharacterId)
            return false;

        var group = command.Input.ServerGroup;
        IReadOnlyList<byte[]> names = [];
        if (group == GameProtocol.ServerIndex)
        {
            var recipient = new SelectedSessionRecipient(session, connection, command.Input.Metadata);
            var roster = await units.ReadOnlyAsync(context, new("MailRecipientRoster", [recipient]),
                token => characters.GetAccountRosterAsync(session.AccountId, token), cancellationToken).ConfigureAwait(false);
            names = [.. roster.Characters.Select(character => character.Name)];
        }

        await outbox.RegisterBatchAsync(connection,
            [new MailRecipientRosterNotice(group, names)], cancellationToken).ConfigureAwait(false);
        return true;
    }
}

public sealed class MailRecipientRosterHandler(ICommandBus commands) : ClientMessageHandler<MailRecipientRosterRequest>,
    IProtocolCommandMessageHandler<GameMailRecipientRosterCommand>
{
    protected override async ValueTask HandleMessageAsync(
        NetworkDispatchContext context, MailRecipientRosterRequest message, CancellationToken cancellationToken) =>
        _ = await commands.SendAsync(new GameMailRecipientRosterCommand(context, message), cancellationToken).ConfigureAwait(false);
}
