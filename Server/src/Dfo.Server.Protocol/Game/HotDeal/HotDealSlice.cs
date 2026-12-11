using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SendChat;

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

// The client plays the splash and updates the pooled window's item widget.
internal sealed record HotDealAnnouncement(int ItemId, int Quantity) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameHotDealAnnouncement;
}

internal sealed class HotDealAnnouncementEncoder : GameNotiMessageEncoder<HotDealAnnouncement>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(HotDealAnnouncement message)
    {
        var body = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(body, message.ItemId);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), message.Quantity);
        return OnePayload(message, body);
    }
}

internal enum HotDealPanelState { NoUpdate = -1, Available = 0, SoldOut = 1, NeedHearts = 2, ReadOnly = 3 }

internal sealed record HotDealAck(HotDealPanelState State, HotDealQuote? Quote = null) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameHotDeal;
}

internal sealed class HotDealAckEncoder : GameCmdMessageEncoder<HotDealAck>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(HotDealAck message)
    {
        if (message.State == HotDealPanelState.NoUpdate)
            return OnePayload(message, GameCmdEnvelope.Refuse(0));
        var body = new byte[20];
        BinaryPrimitives.WriteInt32LittleEndian(body, (int)message.State);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(4), message.Quote?.ItemId ?? 0);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), message.Quote?.Quantity ?? 0);
        return OnePayload(message, GameCmdEnvelope.Accept(body));
    }
}

/// <summary>A selection that can use the native panel is shown the current hot deal right after the town frames.</summary>
internal sealed class HotDealClientParticipant(IHotDealDomainService hotDeals) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        if (context is not ManagedEventClientContext.Published || !hotDeals.CanUseNativePanel(context.Session)) return [];
        return await hotDeals.QuoteAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false) is { } quote
            ? [new(ManagedEventClientAnchor.PublishedAfterTown, [new HotDealAnnouncement(quote.ItemId, quote.Quantity)])]
            : [];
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
        services.AddChatCommand<HotDealChat>();
        const ClientMessageType request = ClientMessageType.GameHotDeal;
        services.AddGameCmdMessageDecoder<HotDealDecoder>(request);
        services.AddGameCmdMessageEncoder<HotDealAck, HotDealAckEncoder>();
        services.AddGameNotiMessageEncoder<HotDealAnnouncement, HotDealAnnouncementEncoder>();
        services.AddManagedEventClientParticipant<HotDealClientParticipant>(new ManagedEventClientPlacement(ManagedEventClientAnchor.PublishedAfterTown, 100));
        services.AddProtocolCommandHandler<GameHotDealCommand, bool, GameHotDealCommandHandler>(new ProtocolCommandMessageBinding(request, typeof(HotDealRequest)));
        services.RegisterProtocolMessageHandler<HotDealHandler, HotDealRequest, GameHotDealCommand>(request);
    }
}
