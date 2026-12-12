using Dfo.Server.Protocol.Game.QuestClearCoupon;
using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.JewelryBattle;

internal sealed record JewelryBattleStartRequest(GameMessageMetadata Metadata, uint? Difficulty) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameJewelryBattleStart;
}

internal sealed record JewelryBattleCheckRequest(GameMessageMetadata Metadata, uint Finish, uint Partial, uint Total)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameJewelryBattleCheck;
}

internal sealed class JewelryBattleStartDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new JewelryBattleStartRequest(metadata, body.Length == 18 ? BinaryPrimitives.ReadUInt32LittleEndian(body[14..]) : null);
}

internal sealed class JewelryBattleCheckDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage? Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        body.Length != 26 ? null : new JewelryBattleCheckRequest(metadata, BinaryPrimitives.ReadUInt32LittleEndian(body[14..]),
            BinaryPrimitives.ReadUInt32LittleEndian(body[18..]), BinaryPrimitives.ReadUInt32LittleEndian(body[22..]));
}

internal sealed record JewelryBattleStartResponse(JewelryBattleStartStatus Status) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameJewelryBattleStart;
}

internal sealed class JewelryBattleStartEncoder : GameCmdMessageEncoder<JewelryBattleStartResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(JewelryBattleStartResponse message) =>
        OnePayload(message, message.Status == JewelryBattleStartStatus.Started
            ? new byte[] { 1 } : new byte[] { 0, (byte)message.Status });
}

internal sealed record JewelryBattleStopMessage(uint Score, int Coins) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameJewelryBattleStop;
}

internal sealed class JewelryBattleStopEncoder : GameNotiMessageEncoder<JewelryBattleStopMessage>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(JewelryBattleStopMessage message)
    {
        var body = new byte[12];
        BinaryPrimitives.WriteUInt32LittleEndian(body, message.Score);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), message.Coins);
        return OnePayload(message, body);
    }
}

internal sealed record JewelryBattleProgressMessage(JewelryBattleView View) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x049D;

    internal override byte[] EncodeBody()
    {
        var body = new byte[37]; // event ID, zero selecting the 32-byte native data block, then that block.
        BinaryPrimitives.WriteInt32LittleEndian(body, JewelryBattleView.EventId);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(5), View.Completed);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(9), View.UsedToday);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(13), View.ResetRun ? 1 : 0);
        return body;
    }
}

internal sealed class JewelryBattleClientParticipant(IJewelryBattleDomainService battle) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        var view = await battle.ViewAsync(context.Session.AccountId, context.At, ct).ConfigureAwait(false);
        if (view is null) return [];
        var anchor = context.Moment == ManagedEventClientMoment.Entry
            ? ManagedEventClientAnchor.EntryAfterInformation : ManagedEventClientAnchor.RefreshAfterInformation;
        return [new(anchor, [new JewelryBattleProgressMessage(view)])];
    }
}

internal sealed class JewelryBattleStartHandler(ICommandBus commands) : ClientMessageHandler<JewelryBattleStartRequest>,
    IProtocolCommandMessageHandler<GameJewelryBattleStartCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, JewelryBattleStartRequest request, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameJewelryBattleStartCommand(context, request), ct).ConfigureAwait(false);
}

internal sealed class JewelryBattleCheckHandler(ICommandBus commands) : ClientMessageHandler<JewelryBattleCheckRequest>,
    IProtocolCommandMessageHandler<GameJewelryBattleCheckCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, JewelryBattleCheckRequest request, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameJewelryBattleCheckCommand(context, request), ct).ConfigureAwait(false);
}

internal static class JewelryBattleProtocolRegistration
{
    internal static void AddJewelryBattleSlice(this IServiceCollection services)
    {
        services.AddQuestClearCouponAction<JewelryFragmentCoupon>();
        services.AddGameCmdMessageDecoder<JewelryBattleStartDecoder>(ClientMessageType.GameJewelryBattleStart);
        services.AddGameCmdMessageDecoder<JewelryBattleCheckDecoder>(ClientMessageType.GameJewelryBattleCheck);
        services.AddGameCmdMessageEncoder<JewelryBattleStartResponse, JewelryBattleStartEncoder>();
        services.AddGameNotiMessageEncoder<JewelryBattleStopMessage, JewelryBattleStopEncoder>();
        services.AddGameNotiMessageEncoder<JewelryBattleProgressMessage, GameNotiStateSynchronizationEncoder<JewelryBattleProgressMessage>>();
        services.RegisterProtocolMessageHandler<JewelryBattleStartHandler, JewelryBattleStartRequest, GameJewelryBattleStartCommand>(ClientMessageType.GameJewelryBattleStart);
        services.RegisterProtocolMessageHandler<JewelryBattleCheckHandler, JewelryBattleCheckRequest, GameJewelryBattleCheckCommand>(ClientMessageType.GameJewelryBattleCheck);
        services.AddProtocolCommandHandler<GameJewelryBattleStartCommand, bool, JewelryBattleCommands>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameJewelryBattleStart, typeof(JewelryBattleStartRequest)));
        services.AddProtocolCommandHandler<GameJewelryBattleCheckCommand, bool, JewelryBattleCommands>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameJewelryBattleCheck, typeof(JewelryBattleCheckRequest)));
        services.AddManagedEventClientParticipant<JewelryBattleClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 515), new(ManagedEventClientAnchor.RefreshAfterInformation, 515));
    }
}
