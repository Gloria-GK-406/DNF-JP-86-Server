using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.HotDeal;

public enum HotDealAction { Invalid, Query, Buy }

public sealed record HotDealRequest(GameMessageMetadata Metadata, HotDealAction Action, int HeartSlot) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameHotDeal;
}

internal sealed class HotDealDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 22) return new HotDealRequest(metadata, HotDealAction.Invalid, 0);
        // The preceding 14 stack bytes are not explicitly initialized by either builder.
        var operation = BinaryPrimitives.ReadInt32LittleEndian(body[14..]);
        var slot = BinaryPrimitives.ReadInt32LittleEndian(body[18..]);
        var action = operation switch
        {
            1 when slot == 0 => HotDealAction.Query,
            2 when slot >= 0 => HotDealAction.Buy,
            _ => HotDealAction.Invalid,
        };
        return new HotDealRequest(metadata, action, slot);
    }
}

// Candidate values at the two observed update points. The window's field meanings still need a client capture.
internal sealed record HotDealPanel(int Stock, int Remaining) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameHotDealPanel;
}

internal sealed class HotDealPanelEncoder : GameNotiMessageEncoder<HotDealPanel>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(HotDealPanel message)
    {
        var body = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(body, message.Stock);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), message.Remaining);
        return OnePayload(message, body);
    }
}

internal enum HotDealPanelState { Available = 0, Closed = 1, NeedHearts = 2, Unavailable = 3 }

internal sealed record HotDealAck(HotDealPanelState State, HotDealQuote? Quote = null) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameHotDeal;
}

internal sealed class HotDealAckEncoder : GameCmdMessageEncoder<HotDealAck>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(HotDealAck message)
    {
        var body = new byte[20];
        BinaryPrimitives.WriteInt32LittleEndian(body, (int)message.State);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), message.Quote?.Stock ?? 0);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), message.Quote?.Remaining ?? 0);
        return OnePayload(message, GameCmdEnvelope.Accept(body));
    }
}

internal sealed class HotDealClientParticipant(IHotDealDomainService hotDeals) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(
        ManagedEventClientContext context, CancellationToken ct)
    {
        if (context is not ManagedEventClientContext.TownAreaArrival { TownId: 2, AreaId: 2 }
            || !hotDeals.CanUseNativePanel(context.Session)) return [];
        var quote = await hotDeals.QuoteAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false);
        return quote is null ? [] : [new(ManagedEventClientAnchor.AfterTownAreaArrival, [new HotDealPanel(quote.Stock, quote.Remaining)])];
    }
}

public sealed record GameHotDealCommand(NetworkDispatchContext Dispatch, HotDealRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class HotDealHandler(ICommandBus commands)
    : ClientMessageHandler<HotDealRequest>, IProtocolCommandMessageHandler<GameHotDealCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, HotDealRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameHotDealCommand(context, message), ct).ConfigureAwait(false);
}

internal static class HotDealSliceRegistration
{
    internal static void AddHotDealSlice(this IServiceCollection services)
    {
        const ClientMessageType request = ClientMessageType.GameHotDeal;
        services.AddSingleton<HotDealNativeQuotes>();
        services.AddGameCmdMessageDecoder<HotDealDecoder>(request);
        services.AddGameCmdMessageEncoder<HotDealAck, HotDealAckEncoder>();
        services.AddGameNotiMessageEncoder<HotDealPanel, HotDealPanelEncoder>();
        services.AddManagedEventClientParticipant<HotDealClientParticipant>(
            new ManagedEventClientPlacement(ManagedEventClientAnchor.AfterTownAreaArrival, 90));
        services.AddProtocolCommandHandler<GameHotDealCommand, bool, GameHotDealCommandHandler>(new ProtocolCommandMessageBinding(request, typeof(HotDealRequest)));
        services.RegisterProtocolMessageHandler<HotDealHandler, HotDealRequest, GameHotDealCommand>(request);
    }
}
