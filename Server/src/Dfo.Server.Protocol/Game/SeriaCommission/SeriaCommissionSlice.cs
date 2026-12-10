using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.SeriaCommission;

internal sealed record SeriaCommissionCheckRequest(GameMessageMetadata Metadata, bool Completed) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameSeriaCommissionCheck;
}

internal sealed class SeriaCommissionCheckDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 1 && body[0] <= 1 ? new SeriaCommissionCheckRequest(metadata, body[0] == 1) : null;
}

internal sealed record SeriaCommissionCheckResponse(bool Accepted) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameSeriaCommissionCheck;
}

internal sealed class SeriaCommissionCheckEncoder : GameCmdMessageEncoder<SeriaCommissionCheckResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(SeriaCommissionCheckResponse message) =>
        OnePayload(message, message.Accepted ? new byte[] { 1 } : new byte[] { 0, 1 });
}

internal sealed record SeriaCommissionStateMessage(uint RemainingSeconds, byte Clears) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameSeriaCommissionState;
}

internal sealed class SeriaCommissionStateEncoder : GameNotiMessageEncoder<SeriaCommissionStateMessage>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(SeriaCommissionStateMessage message)
    {
        var body = new byte[5];
        BinaryPrimitives.WriteUInt32LittleEndian(body, message.RemainingSeconds);
        body[4] = message.Clears;
        return OnePayload(message, body);
    }
}

internal sealed record SeriaCommissionWelcomeMessage : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameSeriaCommissionWelcome;
}

internal sealed class SeriaCommissionWelcomeEncoder : GameNotiMessageEncoder<SeriaCommissionWelcomeMessage>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(SeriaCommissionWelcomeMessage message) =>
        OnePayload(message, new byte[] { 0 });
}

internal sealed class SeriaCommissionCheckHandler(ICommandBus commands)
    : ClientMessageHandler<SeriaCommissionCheckRequest>, IProtocolCommandMessageHandler<GameSeriaCommissionCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, SeriaCommissionCheckRequest message,
        CancellationToken ct) =>
        _ = await commands.SendAsync(new GameSeriaCommissionCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed record GameSeriaCommissionCommand(NetworkDispatchContext Dispatch, SeriaCommissionCheckRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GameSeriaCommissionCommandHandler(ISelectedSessionDomainService sessions,
    ISeriaCommissionDomainService commission, TimeProvider clock, ICommandWorkUnits units, IGameCommandOutbox outbox)
    : ICommandHandler<GameSeriaCommissionCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameSeriaCommissionCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var message = command.Input;
        if (GameRequestFreshness.IsStale(message.Metadata) || !sessions.TryGetInWorld(connection.ConnectionId, out var actor))
            return false;

        var accepted = await units.WriteAsync(execution, new("CheckSeriaCommission", [new(actor, connection, message.Metadata)]),
            (_, token) => commission.CheckAsync(actor.AccountId, actor.CharacterId, message.Completed, clock.GetUtcNow(), token), ct)
            .ConfigureAwait(false);
        if (sessions.IsInWorld(actor))
            await outbox.RegisterCmdAsync(connection.ConnectionId, new SeriaCommissionCheckResponse(accepted), ct).ConfigureAwait(false);
        return accepted;
    }
}

internal sealed class SeriaCommissionEntryParticipant(ISeriaCommissionDomainService commission, TimeProvider clock)
    : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.SeriaCommission;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken ct)
    {
        if (!context.SendsTrailingFrames || !context.Snapshot.World.Channel.PersistsPosition) return;
        var session = context.Session;
        var level = context.Snapshot.Character.Progression.Level;
        if (await commission.NeedsEntryAsync(session.AccountId, session.CharacterId, level, clock.GetUtcNow(), ct)
                .ConfigureAwait(false))
            context.Then(new Prepare(commission, clock, level));
    }

    private sealed class Prepare(ISeriaCommissionDomainService commission, TimeProvider clock, int level)
        : ISessionEntryStep
    {
        public string UnitName => "PrepareSeriaCommission";

        public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken ct)
        {
            var session = context.Session;
            var entry = await commission.EnterAsync(session.AccountId, session.CharacterId, level, clock.GetUtcNow(), ct)
                .ConfigureAwait(false);
            if (entry is null) return;

            var state = new SeriaCommissionStateMessage(entry.RemainingSeconds, entry.Clears);
            IReadOnlyList<IGameServerMessage> messages = entry.Welcome ? [new SeriaCommissionWelcomeMessage(), state] : [state];
            await context.Frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(messages, []), ct).ConfigureAwait(false);
        }
    }
}

internal static class SeriaCommissionProtocolRegistration
{
    internal static IServiceCollection AddSeriaCommissionSlice(this IServiceCollection services)
    {
        services.AddSessionEntryParticipant<SeriaCommissionEntryParticipant>();
        services.AddGameCmdMessageDecoder<SeriaCommissionCheckDecoder>(ClientMessageType.GameSeriaCommissionCheck);
        services.AddGameCmdMessageEncoder<SeriaCommissionCheckResponse, SeriaCommissionCheckEncoder>();
        services.AddGameNotiMessageEncoder<SeriaCommissionStateMessage, SeriaCommissionStateEncoder>();
        services.AddGameNotiMessageEncoder<SeriaCommissionWelcomeMessage, SeriaCommissionWelcomeEncoder>();
        services.AddProtocolCommandHandler<GameSeriaCommissionCommand, bool, GameSeriaCommissionCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameSeriaCommissionCheck, typeof(SeriaCommissionCheckRequest)));
        services.RegisterProtocolMessageHandler<SeriaCommissionCheckHandler, SeriaCommissionCheckRequest, GameSeriaCommissionCommand>(
            ClientMessageType.GameSeriaCommissionCheck);
        return services;
    }
}
