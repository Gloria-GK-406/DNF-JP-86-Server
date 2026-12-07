using System.Buffers.Binary;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.SeriaDecoration;

internal sealed record SeriaDecorationRequest(GameMessageMetadata Metadata, ushort? Slot) : IEffectSettlementRequest
{
    public ClientMessageType MessageType => ClientMessageType.GameSeriaDecoration;
    public ReplayProjectionNeeds MinimumReplayNeeds => ReplayProjectionNeeds.Inventory;
}

internal sealed class SeriaDecorationDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new SeriaDecorationRequest(metadata, body.Length == sizeof(ushort) ? BinaryPrimitives.ReadUInt16LittleEndian(body) : null);
}

internal sealed record SeriaDecorationResponse(byte Error, ushort Slot = 0, ushort Stage = 0) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameSeriaDecoration;
}

internal sealed class SeriaDecorationEncoder : GameCmdMessageEncoder<SeriaDecorationResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(SeriaDecorationResponse message)
    {
        if (message.Error != 0) return OnePayload(message, new byte[] { 0, message.Error });
        var body = new byte[5];
        body[0] = 1;
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(1), message.Slot);
        BinaryPrimitives.WriteUInt16LittleEndian(body.AsSpan(3), message.Stage);
        return OnePayload(message, body);
    }
}

internal sealed record SeriaDecorationStage(ushort Stage) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x01C4;

    internal override byte[] EncodeBody()
    {
        var body = new byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(body, Stage);
        return body;
    }
}

internal sealed class SeriaDecorationParticipant(ISeriaDecorationDomainService decoration,
    ITownAreaDomainService areas) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context, CancellationToken ct)
    {
        var member = areas.Find(context.Session.CharacterId);
        (byte Town, byte Area)? room = context switch
        {
            ManagedEventClientContext.Entry { Snapshot.World.Channel.Spawn: { IsTransient: false } spawn }
                => (spawn.TownId, spawn.AreaId),
            ManagedEventClientContext.Refresh { Reason: EventRefreshReason.ManagedEventChanged { EventId: SeriaDecorationEvent.EventId } }
                when member?.Session == context.Session => (member.Area.TownId, member.Area.AreaId),
            ManagedEventClientContext.TownReturn { OwnState: true }
                when member?.Session == context.Session => (member.Area.TownId, member.Area.AreaId),
            ManagedEventClientContext.TownAreaArrival arrival when member?.Session == context.Session
                && member.Area.TownId == arrival.TownId && member.Area.AreaId == arrival.AreaId => (arrival.TownId, arrival.AreaId),
            _ => null,
        };
        if (room is not { } area || await decoration.ProjectionAsync(context.Session.CharacterId, area.Town, area.Area,
            context.At, ct).ConfigureAwait(false) is not { } stage)
            return [];
        var anchor = context.Moment switch
        {
            ManagedEventClientMoment.Entry => ManagedEventClientAnchor.EntryAfterInformation,
            ManagedEventClientMoment.Refresh => ManagedEventClientAnchor.RefreshTail,
            ManagedEventClientMoment.TownAreaArrival => ManagedEventClientAnchor.AfterTownAreaArrival,
            _ => ManagedEventClientAnchor.AfterTownReturn,
        };
        return [new(anchor, [new SeriaDecorationStage(checked((ushort)stage))])];
    }
}

internal sealed class SeriaDecorationHandler(ICommandBus commands) : ClientMessageHandler<SeriaDecorationRequest>,
    IProtocolCommandMessageHandler<GameSeriaDecorationCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, SeriaDecorationRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameSeriaDecorationCommand(context, message), ct).ConfigureAwait(false);
}

internal static class SeriaDecorationRegistration
{
    internal static IServiceCollection AddSeriaDecorationSlice(this IServiceCollection services)
    {
        services.AddSingleton<SeriaDecorationChat>();
        services.AddSessionEntryParticipant<SeriaDecorationLoginParticipant>();
        services.AddGameCmdMessageDecoder<SeriaDecorationDecoder>(ClientMessageType.GameSeriaDecoration);
        services.AddGameCmdMessageEncoder<SeriaDecorationResponse, SeriaDecorationEncoder>();
        services.AddGameNotiMessageEncoder<SeriaDecorationStage, GameNotiStateSynchronizationEncoder<SeriaDecorationStage>>();
        services.AddManagedEventClientParticipant<SeriaDecorationParticipant>(new(ManagedEventClientAnchor.EntryAfterInformation, 70),
            new(ManagedEventClientAnchor.RefreshTail, 70), new(ManagedEventClientAnchor.AfterTownReturn, 70),
            new(ManagedEventClientAnchor.AfterTownAreaArrival, 70));
        services.AddProtocolCommandHandler<GameSeriaDecorationCommand, bool, GameSeriaDecorationCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch],
            new ProtocolCommandMessageBinding(ClientMessageType.GameSeriaDecoration, typeof(SeriaDecorationRequest)));
        services.RegisterProtocolMessageHandler<SeriaDecorationHandler, SeriaDecorationRequest, GameSeriaDecorationCommand>(
            ClientMessageType.GameSeriaDecoration);
        return services;
    }
}
