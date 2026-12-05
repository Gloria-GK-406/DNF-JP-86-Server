using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.Beanstalk;

internal sealed record FeedBeanstalkRequest(GameMessageMetadata Metadata, ushort Slot) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameFeedBeanstalk;
}

internal sealed class FeedBeanstalkDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        // RVA D99C0 only initializes the last dword of its raw 18-byte request.
        if (body.Length != 18) return null;
        var slot = BinaryPrimitives.ReadUInt32LittleEndian(body[14..]);
        return slot <= ushort.MaxValue ? new FeedBeanstalkRequest(metadata, (ushort)slot) : null;
    }
}

internal sealed record FeedBeanstalkResponse(bool Accepted) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameFeedBeanstalk;
}

internal sealed class FeedBeanstalkEncoder : GameCmdMessageEncoder<FeedBeanstalkResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(FeedBeanstalkResponse message) =>
        OnePayload(message, message.Accepted ? new byte[] { 1 } : new byte[] { 0, 0x11 });
}

internal sealed record BeanstalkStageMessage(int Stage) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x049D;

    internal override byte[] EncodeBody()
    {
        // A21 reads discriminator 0, short form 0, then a 32-byte block whose first word is the stage.
        var body = new byte[37];
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(5), Stage);
        return body;
    }
}

internal sealed record GameFeedBeanstalkCommand(NetworkDispatchContext Dispatch, FeedBeanstalkRequest Input)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class FeedBeanstalkHandler(ICommandBus commands)
    : ClientMessageHandler<FeedBeanstalkRequest>, IProtocolCommandMessageHandler<GameFeedBeanstalkCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, FeedBeanstalkRequest message,
        CancellationToken ct) => _ = await commands.SendAsync(new GameFeedBeanstalkCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class FeedBeanstalkCommandHandler(ISelectedSessionDomainService sessions, IBeanstalkDomainService beanstalk,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock, ILogger<FeedBeanstalkCommandHandler> logger)
    : ICommandHandler<GameFeedBeanstalkCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameFeedBeanstalkCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var input = command.Input;
        if (GameRequestFreshness.IsStale(input.Metadata) || !sessions.TryGetInWorld(connection.ConnectionId, out var session)
            || session.ListenerPort != connection.ListenerPort)
            return false;
        BusinessSlot slot;
        try { slot = A21InventoryLayout.ToBusinessSlot(new GameSlot(InventoryContainerType.Main, input.Slot)); }
        catch (InventorySlotMappingException)
        {
            await outbox.RegisterBatchAsync(connection, [new FeedBeanstalkResponse(false)], ct).ConfigureAwait(false);
            return false;
        }
        var outcome = await units.WriteAsync(execution, new("beanstalk-feed", [new(session, connection, input.Metadata)]),
            async (_, token) => new FeedOutcome(await beanstalk.FeedAsync(session, slot, token).ConfigureAwait(false)), ct)
            .ConfigureAwait(false);
        if (!sessions.IsInWorld(session)) return false;
        if (outcome.Result is not { } result)
        {
            logger.LogInformation("Beanstalk feed refused character={Character} slot={Slot}", session.CharacterId, input.Slot);
            await outbox.RegisterBatchAsync(connection, [new FeedBeanstalkResponse(false)], ct).ConfigureAwait(false);
            return false;
        }
        await outbox.RegisterBatchAsync(connection, BeanstalkFeedProjection.Messages(new FeedBeanstalkResponse(true),
            input.Slot, result, clock.GetUtcNow()), ct).ConfigureAwait(false);
        logger.LogInformation("Beanstalk feed committed character={Character} slot={Slot} stage={Stage}",
            session.CharacterId, input.Slot, result.Stage);
        return true;
    }

    private sealed record FeedOutcome(BeanstalkFeedResult? Result);
}

internal static class BeanstalkFeedProjection
{
    internal static IGameServerMessage[] Messages(IGameCmdMessage reply, int slot, BeanstalkFeedResult result, DateTimeOffset at)
    {
        var inventory = result.Debit.Remaining is { } remaining
            ? GameInventoryDelivery.Notification(new(InventoryContainerType.Main, [new(null, slot, remaining)], at))
            : GameInventoryDelivery.ClearedSlotNotification(InventoryContainerType.Main, slot, at);
        return [reply, inventory, new BeanstalkStageMessage(result.Stage)];
    }
}

internal sealed class BeanstalkParticipant(IBeanstalkDomainService beanstalk) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        if (context is ManagedEventClientContext.TownReturn { OwnState: false }
            or ManagedEventClientContext.Refresh { Reason: EventRefreshReason.EventSignal }) return [];
        var stage = await beanstalk.ReadStageAsync(context.Session.CharacterId, context.At, ct).ConfigureAwait(false);
        if (stage is null) return [];
        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
        };
        return [new(anchor, [new BeanstalkStageMessage(stage.Value)])];
    }
}

internal static class BeanstalkRegistration
{
    internal static void AddBeanstalkSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<FeedBeanstalkDecoder>(ClientMessageType.GameFeedBeanstalk);
        services.AddGameCmdMessageEncoder<FeedBeanstalkResponse, FeedBeanstalkEncoder>();
        services.AddGameNotiMessageEncoder<BeanstalkStageMessage, GameNotiStateSynchronizationEncoder<BeanstalkStageMessage>>();
        services.AddManagedEventClientParticipant<BeanstalkParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 23), new(ManagedEventClientAnchor.RefreshAfterInformation, 23),
            new(ManagedEventClientAnchor.AfterTownReturn, 23));
        services.AddProtocolCommandHandler<GameFeedBeanstalkCommand, bool, FeedBeanstalkCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameFeedBeanstalk, typeof(FeedBeanstalkRequest)));
        services.RegisterProtocolMessageHandler<FeedBeanstalkHandler, FeedBeanstalkRequest, GameFeedBeanstalkCommand>(
            ClientMessageType.GameFeedBeanstalk);
    }
}
