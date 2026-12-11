using Dfo.Server.Protocol.Game.QuestClearCoupon;
using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.Snorkeling;

public sealed record SnorkelingRequest(GameMessageMetadata Metadata, uint Action) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameSnorkeling;
}

internal sealed class SnorkelingDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length == 18 ? new SnorkelingRequest(metadata, BinaryPrimitives.ReadUInt32LittleEndian(body[14..])) : null;
}

internal sealed record SnorkelingResponse(bool Succeeded, uint Action, SnorkelingCatch? Catch = null) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameSnorkeling;
}

internal sealed class SnorkelingResponseEncoder : GameCmdMessageEncoder<SnorkelingResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(SnorkelingResponse message)
    {
        if (!message.Succeeded) return OnePayload(message, new byte[] { 0 });
        var body = new byte[14];
        body[0] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(5), message.Action);
        // The open reply's avatar indicator is enabled for every participant.
        body[9] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(10), message.Catch switch
        {
            null => 0,
            SnorkelingCatch.Coral => 5,
            SnorkelingCatch.FirstFish => 6,
            SnorkelingCatch.SecondFish => 7,
            SnorkelingCatch.ThirdFish => 8,
            SnorkelingCatch.FourthFish => 9,
            _ => throw new ArgumentOutOfRangeException(nameof(message)),
        });
        return OnePayload(message, body);
    }
}

internal sealed record SnorkelingStateMessage(SnorkelingState State) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => GameWireKey.TypeOf(ServerMessageType.GameIntegratedEventData);

    internal override byte[] EncodeBody()
    {
        var body = new byte[37];
        BinaryPrimitives.WriteInt32LittleEndian(body, SnorkelingEvent.Definition.EventId);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(5), State.TotalDives);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(9), State.Remaining);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(13), State.Remaining);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(21), State.RecommendedClears);
        return body;
    }
}

public sealed class SnorkelingHandler(ICommandBus commands) : ClientMessageHandler<SnorkelingRequest>,
    IProtocolCommandMessageHandler<GameSnorkelingCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, SnorkelingRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameSnorkelingCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class SnorkelingClientParticipant(ISnorkelingDomainService snorkeling) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
    {
        if (context is ManagedEventClientContext.TownReturn { OwnState: false }) return [];
        var state = await snorkeling.ReadAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false);
        if (state is null) return [];
        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshAfterInformation,
            ManagedEventClientMoment.TownReturn => ManagedEventClientAnchor.AfterTownReturn,
            _ => throw new ArgumentOutOfRangeException(nameof(context)),
        };
        return [new(anchor, [new SnorkelingStateMessage(state)])];
    }
}

internal static class SnorkelingRegistration
{
    internal static IServiceCollection AddSnorkelingSlice(this IServiceCollection services)
    {
        services.AddQuestClearCouponAction<SnorkelingTicketCoupon>();
        services.AddManagedEventClientParticipant<SnorkelingClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 35),
            new(ManagedEventClientAnchor.RefreshAfterInformation, 35),
            new(ManagedEventClientAnchor.AfterTownReturn, 45));
        services.RegisterProtocolMessageHandler<SnorkelingHandler, SnorkelingRequest, GameSnorkelingCommand>(ClientMessageType.GameSnorkeling);
        services.AddProtocolCommandHandler<GameSnorkelingCommand, bool, GameSnorkelingCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameSnorkeling, typeof(SnorkelingRequest)));
        services.AddGameCmdMessageDecoder<SnorkelingDecoder>(ClientMessageType.GameSnorkeling);
        services.AddGameCmdMessageEncoder<SnorkelingResponse, SnorkelingResponseEncoder>();
        services.AddGameNotiMessageEncoder<SnorkelingStateMessage, GameNotiStateSynchronizationEncoder<SnorkelingStateMessage>>();
        return services;
    }
}
