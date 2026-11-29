using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.AccountStriker;

public sealed record AccountStrikerSelectRequest(GameMessageMetadata Metadata, byte? RosterPosition, ushort SkillId)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameAccountStrikerSelect;
}

internal sealed class AccountStrikerSelectDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 3
            ? new AccountStrikerSelectRequest(metadata, body[0], BinaryPrimitives.ReadUInt16LittleEndian(body[1..]))
            : new AccountStrikerSelectRequest(metadata, null, 0);
}

internal sealed record AccountStrikerSelectRefusal : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameAccountStrikerSelect;
}

internal sealed class AccountStrikerSelectRefusalEncoder : GameCmdMessageEncoder<AccountStrikerSelectRefusal>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(AccountStrikerSelectRefusal message) =>
        OnePayload(message, GameCmdEnvelope.Refuse(0));
}

public sealed record GameAccountStrikerSelectCommand(NetworkDispatchContext Dispatch, AccountStrikerSelectRequest Request)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

internal sealed class GameAccountStrikerSelectCommandHandler(
    ISelectedSessionDomainService sessions,
    IDungeonParticipationDomainService dungeons,
    IAccountStrikerSelectionDomainService striker,
    ICommandWorkUnits units,
    IGameCommandOutbox outbox,
    TimeProvider clock) : ICommandHandler<GameAccountStrikerSelectCommand, bool>
{
    public async ValueTask<bool> HandleAsync(
        CommandExecutionContext context, GameAccountStrikerSelectCommand command, CancellationToken ct)
    {
        var request = command.Request;
        if (GameRequestFreshness.IsStale(request.Metadata))
            return false;

        var connection = command.Dispatch.Connection;
        if (request.RosterPosition is not { } position
            || !sessions.TryGetInWorld(connection.ConnectionId, out var session)
            || session.ListenerPort != connection.ListenerPort || dungeons.Find(session.CharacterId) is not null)
        {
            await outbox.RegisterBatchAsync(connection, [new AccountStrikerSelectRefusal()], ct).ConfigureAwait(false);
            return false;
        }

        var preparedAt = clock.GetUtcNow();
        var recipient = new SelectedSessionRecipient(session, connection, request.Metadata);
        var response = await units.WriteAsync<IGameServerMessage>(context, new("account-striker-selection", [recipient]),
            async (unit, token) =>
            {
                var result = await striker.ChooseAsync(session.AccountId, session.CharacterId, position,
                    request.SkillId, preparedAt, token).ConfigureAwait(false);
                if (!result.Accepted)
                    return new AccountStrikerSelectRefusal();

                if (result.Relation is { } selected && !StateSynchronizationPayloadCodec.CanEncodeSupportSkills(selected))
                {
                    unit.RequireRollback();
                    return new AccountStrikerSelectRefusal();
                }

                var notification = new SupportCharacterStateMessage(
                    result.Relation is { } relation ? [relation] : [], preparedAt);
                // The selection and its first projection must agree before either can be published.
                notification.EncodeBody();
                return notification;
            }, ct).ConfigureAwait(false);

        if (!sessions.IsInWorld(session))
            return false;

        await outbox.RegisterBatchAsync(connection, [response], ct).ConfigureAwait(false);
        return response is SupportCharacterStateMessage;
    }
}

public sealed class AccountStrikerSelectHandler(ICommandBus commands)
    : ClientMessageHandler<AccountStrikerSelectRequest>, IProtocolCommandMessageHandler<GameAccountStrikerSelectCommand>
{
    protected override async ValueTask HandleMessageAsync(
        NetworkDispatchContext context, AccountStrikerSelectRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameAccountStrikerSelectCommand(context, message), ct).ConfigureAwait(false);
}

internal static class AccountStrikerSelectRegistration
{
    internal static void AddAccountStrikerSelect(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<AccountStrikerSelectDecoder>(ClientMessageType.GameAccountStrikerSelect);
        services.AddGameCmdMessageEncoder<AccountStrikerSelectRefusal, AccountStrikerSelectRefusalEncoder>();
        services.AddProtocolCommandHandler<GameAccountStrikerSelectCommand, bool, GameAccountStrikerSelectCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameAccountStrikerSelect, typeof(AccountStrikerSelectRequest)));
        services.RegisterProtocolMessageHandler<AccountStrikerSelectHandler, AccountStrikerSelectRequest, GameAccountStrikerSelectCommand>(
            ClientMessageType.GameAccountStrikerSelect);
    }
}
