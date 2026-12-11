using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.GrowthSupport;

internal sealed record GrowthCapsuleWishRequest(GameMessageMetadata Metadata, BusinessSlot? MaterialSlot) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameGrowthCapsuleWish;
}

internal sealed class GrowthCapsuleWishDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        if (body.Length != 18) throw new InvalidDataException("Growth capsule wish requires an 18-byte body.");

        var source = new GameSlot(InventoryContainerType.Main, BinaryPrimitives.ReadInt32LittleEndian(body[14..]));
        BusinessSlot? material = null;
        try { material = A21InventoryLayout.ToBusinessSlot(source); }
        catch (InventorySlotMappingException) { }
        return new GrowthCapsuleWishRequest(metadata, material);
    }
}

internal sealed record GrowthCapsuleWishResponse(int? ResultItemId) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameGrowthCapsuleWish;
}

internal sealed class GrowthCapsuleWishEncoder : GameCmdMessageEncoder<GrowthCapsuleWishResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(GrowthCapsuleWishResponse message)
    {
        if (message.ResultItemId is not { } result) return OnePayload(message, GameCmdEnvelope.Refuse(0));
        // The second dword feeds the result-window item, with -1 selecting short level-up feedback.
        Span<byte> body = stackalloc byte[8];
        body.Clear();
        BinaryPrimitives.WriteInt32LittleEndian(body[4..], result);
        return OnePayload(message, GameCmdEnvelope.Accept(body));
    }
}

internal sealed record GameGrowthCapsuleWishCommand(NetworkDispatchContext Dispatch, GrowthCapsuleWishRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class GrowthCapsuleWishHandler(ICommandBus commands) : ClientMessageHandler<GrowthCapsuleWishRequest>,
    IProtocolCommandMessageHandler<GameGrowthCapsuleWishCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, GrowthCapsuleWishRequest message,
        CancellationToken ct) => _ = await commands.SendAsync(new GameGrowthCapsuleWishCommand(context, message), ct);
}

internal sealed class GameGrowthCapsuleWishCommandHandler(ISelectedSessionDomainService sessions, IGrowthSupportCapsuleDomainService capsule,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock) : ICommandHandler<GameGrowthCapsuleWishCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameGrowthCapsuleWishCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(command.Input.Metadata)
            || sessions.FindByConnection(connection.ConnectionId) is not { } session || !sessions.IsInWorld(session)) return false;
        var recipient = new SelectedSessionRecipient(session, connection, command.Input.Metadata);
        var now = clock.GetUtcNow();
        var result = await units.WriteAsync(execution, new("GrowthCapsuleWish", [recipient]),
            (_, token) => capsule.WishAsync(session, command.Input.MaterialSlot, now, token), ct);

        List<IGameServerMessage> frames = [];
        if (result.Debit is { } debit)
        {
            var slot = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
            frames.Add(debit.Remaining is { } remaining
                ? GameInventoryDelivery.Notification(new(slot.Space, [new(null, slot.Index, remaining)], now))
                : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, now));
        }
        frames.Add(new GrowthCapsuleWishResponse(result.Outcome == GrowthCapsuleWishOutcome.LevelUp ? -1 : result.BoxItemId));
        if (result.Experience is { } award && result.SkillPoints is { } points)
            frames.Add(GameExperienceDelivery.Notification(award, points));
        frames.Add(new GameServerNoticeMessage(result.Outcome switch
        {
            GrowthCapsuleWishOutcome.BoxMailed => "请查收胶囊爸爸的勉励袖珍罐。",
            GrowthCapsuleWishOutcome.LevelUp => "许愿成功！角色升了一级。",
            GrowthCapsuleWishOutcome.Ineligible => "只有 Lv50–79 的普通角色可以许愿。",
            GrowthCapsuleWishOutcome.InsufficientShards => "许愿需要同一堆里至少有 2 个神秘的胶囊碎片。",
            _ => "请在成长支援开放时，到暗黑城活动广场找胶囊爸爸。",
        }, GameServerNoticeModes.ChatLine));
        await outbox.RegisterExplicitAsync(connection.ConnectionId, new(frames, []), ct);
        return true;
    }
}

internal static class GrowthCapsuleWishSlice
{
    internal static IServiceCollection AddGrowthCapsuleWishSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<GrowthCapsuleWishDecoder>(ClientMessageType.GameGrowthCapsuleWish);
        services.AddGameCmdMessageEncoder<GrowthCapsuleWishResponse, GrowthCapsuleWishEncoder>();
        services.AddProtocolCommandHandler<GameGrowthCapsuleWishCommand, bool, GameGrowthCapsuleWishCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameGrowthCapsuleWish, typeof(GrowthCapsuleWishRequest)));
        services.RegisterProtocolMessageHandler<GrowthCapsuleWishHandler, GrowthCapsuleWishRequest, GameGrowthCapsuleWishCommand>(
            ClientMessageType.GameGrowthCapsuleWish);
        return services;
    }
}
