using System.Buffers.Binary;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.DailyBossTower;

internal sealed record DailyBossTowerTicketClaimRequest(GameMessageMetadata Metadata, uint Tier) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameDailyBossTowerTicketClaim;
}

internal sealed class DailyBossTowerTicketClaimDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) => body.Length == 18
        ? new DailyBossTowerTicketClaimRequest(metadata, BinaryPrimitives.ReadUInt32LittleEndian(body[14..]))
        : throw new InvalidDataException("The daily boss tower ticket claim requires 18 bytes.");
}

internal sealed record DailyBossTowerTicketClaimResponse(bool Succeeded) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameDailyBossTowerTicketClaim;
}

internal sealed class DailyBossTowerTicketClaimEncoder : GameCmdMessageEncoder<DailyBossTowerTicketClaimResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(DailyBossTowerTicketClaimResponse message) =>
        OnePayload(message, message.Succeeded ? GameCmdEnvelope.Accept(new byte[4]) : GameCmdEnvelope.Refuse(0));
}

internal sealed record GameDailyBossTowerTicketClaimCommand(NetworkDispatchContext Dispatch, DailyBossTowerTicketClaimRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class DailyBossTowerTicketClaimHandler(ICommandBus commands)
    : ClientMessageHandler<DailyBossTowerTicketClaimRequest>, IProtocolCommandMessageHandler<GameDailyBossTowerTicketClaimCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, DailyBossTowerTicketClaimRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameDailyBossTowerTicketClaimCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class GameDailyBossTowerTicketClaimHandler(ISelectedSessionDomainService sessions,
    IDailyBossTowerDomainService activity, TimeProvider clock, ICommandWorkUnits units, ICommandProjections projections)
    : ICommandHandler<GameDailyBossTowerTicketClaimCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameDailyBossTowerTicketClaimCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (!sessions.TryGetInWorld(connection.ConnectionId, out var session))
            return false;

        var update = await units.WriteAsync(execution, new("ClaimDailyBossTowerTicket", [new(session, connection, command.Input.Metadata)]),
            async (_, token) =>
            {
                var at = clock.GetUtcNow();
                var receipt = await activity.ClaimTicketAsync(session.AccountId, session.CharacterId, command.Input.Tier, at, token)
                    .ConfigureAwait(false);
                return new DailyBossTowerTicketUpdate(at, new(receipt is not null), receipt);
            }, ct).ConfigureAwait(false);
        await projections.ProjectAsync(new NotificationAudience.TheseSessions([session]), update, ct).ConfigureAwait(false);
        return update.Delivery is not null;
    }
}
