using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SendChat;

namespace Dfo.Server.Protocol.Game.Fishing;

internal sealed record FishingRequest(GameMessageMetadata Metadata, bool Valid, ushort Slot, bool Automatic) : IClientNetworkMessage
{
    public ClientMessageType MessageType => IsPond ? ClientMessageType.GameFishingPond : ClientMessageType.GameFishingBait;
    internal bool IsPond => Metadata.Type == FishingRegistration.PondType;
}

internal sealed class FishingDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        metadata.Type == FishingRegistration.PondType
            ? body.Length == 3 && body[2] <= 1
                ? new FishingRequest(metadata, true, BinaryPrimitives.ReadUInt16LittleEndian(body), body[2] != 0)
                : new FishingRequest(metadata, false, 0, false)
            // The opaque bytes are not player, timer, inventory or reward authority.
            : new FishingRequest(metadata, body.Length == 18, 0, false);
}

internal readonly record struct FishingCatchEntry(short Slot, int ItemId, int Quantity);

internal sealed record FishingPondReply(int? BaitId, IReadOnlyList<FishingCatchEntry> Catches) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameFishingPond;
}

internal sealed class FishingPondReplyEncoder : GameCmdMessageEncoder<FishingPondReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(FishingPondReply message)
    {
        if (message.BaitId is not { } bait)
            return OnePayload(FishingRegistration.PondType, new byte[] { 0, 0x11 });
        var body = new byte[6 + 12 * message.Catches.Count];
        body[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), bait);
        body[5] = checked((byte)message.Catches.Count);
        for (var i = 0; i < message.Catches.Count; i++)
        {
            var entry = message.Catches[i];
            var offset = 6 + i * 12;
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(offset), entry.Slot);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(offset + 2), entry.ItemId);
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(offset + 6), entry.Quantity);
            // The final u16 is used for the music-box special template, not ordinary fish.
        }
        return OnePayload(FishingRegistration.PondType, body);
    }
}

internal sealed record FishingBaitReply(FishingBaitView? View) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameFishingBait;
}

internal sealed class FishingBaitReplyEncoder : GameCmdMessageEncoder<FishingBaitReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(FishingBaitReply message)
    {
        if (message.View is not { } view)
            return OnePayload(FishingRegistration.BaitType, new byte[] { 0, 0x11 });
        var body = new byte[11];
        body[0] = 1;
        // The client applies the view only when the first application u32 is zero.
        FishingBaitStateMessage.Write(body.AsSpan(5), view);
        return OnePayload(FishingRegistration.BaitType, body);
    }
}

internal sealed record FishingBaitStateMessage(FishingBaitView View) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x048A;

    internal override byte[] EncodeBody()
    {
        var bytes = new byte[6];
        Write(bytes, View);
        return bytes;
    }

    internal static void Write(Span<byte> bytes, FishingBaitView view)
    {
        bytes[0] = view.Ready ? (byte)1 : (byte)0;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[1..], view.ElapsedSeconds);
        bytes[5] = unchecked((byte)view.Stage);
    }
}

internal sealed class FishingClientParticipant(IFishingDomainService fishing) : IManagedEventClientParticipant
{
    public async ValueTask<IReadOnlyList<ManagedEventClientContribution>> ComposeAsync(ManagedEventClientContext context,
        CancellationToken ct)
    {
        var anchor = context.Moment == ManagedEventClientMoment.Entry
            ? ManagedEventClientAnchor.EntryAfterInformation : ManagedEventClientAnchor.RefreshAfterInformation;
        return await fishing.ReadBaitAsync(context.Session, context.At, ct).ConfigureAwait(false) is { } state
            ? [new(anchor, [new FishingBaitStateMessage(state)])] : [];
    }
}

internal sealed record FishingCommand(NetworkDispatchContext Dispatch, FishingRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal readonly record struct FishingPondOutcome(FishingPondResult? Result, bool NoRoom = false);

internal sealed class FishingCommandHandler(ISelectedSessionDomainService sessions, IFishingDomainService fishing,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock) : ICommandHandler<FishingCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, FishingCommand command, CancellationToken ct)
    {
        var request = command.Input;
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(request.Metadata)
            || sessions.FindByConnection(connection.ConnectionId) is not { } session || !sessions.IsInWorld(session))
            return false;
        var now = clock.GetUtcNow();
        var recipient = new SelectedSessionRecipient(session, connection, request.Metadata);
        List<IGameServerMessage> frames = [];
        bool accepted;
        if (request.IsPond)
        {
            var slot = request.Valid ? ToBusinessSlot(request.Slot) : null;
            var outcome = slot is { } target
                ? await units.WriteAsync(execution, new("Fishing.Pond", [recipient]), async (unit, token) =>
                {
                    try { return new FishingPondOutcome(await fishing.FishNativeAsync(session, target, request.Automatic, now, token).ConfigureAwait(false)); }
                    catch (ContainerAdditionException ex) when (ex.Reason == ContainerAdditionFailure.NoRoom)
                    {
                        unit.RequireRollback();
                        return new FishingPondOutcome(null, NoRoom: true);
                    }
                }, ct).ConfigureAwait(false) : default;
            var result = outcome.Result;
            accepted = result is not null;
            if (result is null)
                frames.Add(new FishingPondReply(null, []));
            else
            {
                var items = result.Reward.Inventory.GroupBy(item => item.Slot).Select(group => group.Last())
                    .Select(addition => new FishingCatchEntry(checked((short)A21InventoryLayout.ToGameSlot(addition.Slot).Index),
                        addition.Snapshot.ItemId, addition.Snapshot.Count)).ToArray();
                frames.Add(new FishingPondReply(result.BaitId, items));
                var baitSlot = A21InventoryLayout.ToGameSlot(result.Debit.Cost.Slot);
                if (result.Debit.Remaining is null)
                    frames.Add(GameInventoryDelivery.ClearedSlotNotification(baitSlot.Space, baitSlot.Index, now));
                // The native reply locates the first stack by template rather than the requested slot.
                frames.AddRange(ItemGrantWireProjection.SlotFrames(result.BaitSlots.Select(entry =>
                {
                    var slot = A21InventoryLayout.ToGameSlot(entry.Slot);
                    return (slot, new InventoryItemState(null, slot.Index, entry.Item));
                }), now));
                frames.AddRange(ItemGrantWireProjection.InventoryFrames(result.Reward, now));
            }
            if (outcome.NoRoom) frames.Add(new GameServerNoticeMessage("背包空间不足，未消耗鱼饵。", GameServerNoticeModes.ChatLine));
        }
        else
        {
            var result = request.Valid
                ? await units.WriteAsync(execution, new("Fishing.Bait", [recipient]), async (unit, token) =>
                {
                    try
                    {
                        var claim = await fishing.ClaimNativeBaitAsync(session, now, token).ConfigureAwait(false);
                        return (claim.View, claim.Reward, NoRoom: false);
                    }
                    catch (ContainerAdditionException ex) when (ex.Reason == ContainerAdditionFailure.NoRoom)
                    {
                        unit.RequireRollback();
                        return (View: (FishingBaitView?)null, Reward: (ItemDeliveryReceipt?)null, NoRoom: true);
                    }
                }, ct).ConfigureAwait(false) : default;
            frames.AddRange(ItemGrantWireProjection.InventoryFrames(result.Reward, now));
            frames.Add(new FishingBaitReply(result.View));
            if (result.NoRoom) frames.Add(new GameServerNoticeMessage("背包空间不足，未消耗领取资格。", GameServerNoticeModes.ChatLine));
            accepted = result.Reward is not null;
        }
        await outbox.RegisterSessionExplicitAsync(session, new(frames, []), ct).ConfigureAwait(false);
        return accepted;
    }

    private static BusinessSlot? ToBusinessSlot(ushort index)
    {
        try { return A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, index)); }
        catch (InventorySlotMappingException) { return null; }
    }
}

internal sealed class FishingHandler(ICommandBus commands) : ClientMessageHandler<FishingRequest>,
    IProtocolCommandMessageHandler<FishingCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, FishingRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new FishingCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class FishingLoginParticipant(IFishingDomainService fishing, TimeProvider clock) : ISessionEntryParticipant
{
    public SessionEntrySlot Slot => SessionEntrySlots.FishingLogin;

    public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (await fishing.GrantStarterAsync(context.Session, now, ct).ConfigureAwait(false) is not { } reward) return;
        var frames = ItemGrantWireProjection.InventoryFrames(reward, now);
        if (frames.Count > 0 && context.SendsTrailingFrames)
            await context.Frames.RegisterExplicitAsync(new(frames, []), ct).ConfigureAwait(false);
    }
}

internal static class FishingRegistration
{
    internal const ushort PondType = 0x01B2;
    internal const ushort BaitType = 0x04B0;

    internal static void AddFishingSlice(this IServiceCollection services)
    {
        services.AddChatCommand<FishingChat>();
        ClientMessageType[] commands = [ClientMessageType.GameFishingPond, ClientMessageType.GameFishingBait];
        services.AddProtocolCommandHandler<FishingCommand, bool, FishingCommandHandler>(
            commands.Select(command => new ProtocolCommandMessageBinding(command, typeof(FishingRequest))).ToArray());
        foreach (var command in commands)
        {
            services.AddGameCmdMessageDecoder<FishingDecoder>(command);
            services.RegisterProtocolMessageHandler<FishingHandler, FishingRequest, FishingCommand>(command);
        }
        services.AddGameCmdMessageEncoder<FishingPondReply, FishingPondReplyEncoder>();
        services.AddGameCmdMessageEncoder<FishingBaitReply, FishingBaitReplyEncoder>();
        services.AddGameNotiMessageEncoder<FishingBaitStateMessage, GameNotiStateSynchronizationEncoder<FishingBaitStateMessage>>();
        services.AddSessionEntryParticipant<FishingLoginParticipant>();
        services.AddManagedEventClientParticipant<FishingClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 95), new(ManagedEventClientAnchor.RefreshAfterInformation, 95));
    }
}