using System.Buffers.Binary;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Guilds;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.GuildVolunteers;

public sealed record GuildVolunteerRequest(GameMessageMetadata Metadata, ClientMessageType MessageType,
    bool Valid, CharacterId Target, uint Argument) : IClientNetworkMessage;

internal sealed class GuildVolunteerDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        var type = (ClientMessageType)(0x0001_0000u | metadata.Type);
        var expected = type switch
        {
            ClientMessageType.GameGuildVolunteerRemove => 4,
            ClientMessageType.GameGuildVolunteerRent or ClientMessageType.GameGuildVolunteerDetail => 8,
            _ => 0,
        };
        if (body.Length != expected)
            return new GuildVolunteerRequest(metadata, type, false, default, 0);

        var first = expected >= 4 ? BinaryPrimitives.ReadUInt32LittleEndian(body) : 0;
        var second = expected == 8 ? BinaryPrimitives.ReadUInt32LittleEndian(body[4..]) : 0;
        var target = type == ClientMessageType.GameGuildVolunteerDetail ? second : first;
        var argument = type == ClientMessageType.GameGuildVolunteerDetail ? first : second;
        var valid = target <= int.MaxValue
            && (type != ClientMessageType.GameGuildVolunteerRent || target > 0 && argument is > 0 and <= ushort.MaxValue)
            && (type != ClientMessageType.GameGuildVolunteerDetail || target > 0 && argument > 0);
        return new GuildVolunteerRequest(metadata, type, valid, valid ? new CharacterId((int)target) : default, argument);
    }
}

public sealed record GameGuildVolunteerCommand(NetworkDispatchContext Dispatch, GuildVolunteerRequest Request)
    : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

public sealed class GuildVolunteerRequestHandler(ICommandBus commands)
    : ClientMessageHandler<GuildVolunteerRequest>, IProtocolCommandMessageHandler<GameGuildVolunteerCommand>
{
    protected override async ValueTask HandleMessageAsync(
        NetworkDispatchContext context, GuildVolunteerRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameGuildVolunteerCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed record GuildVolunteerReply(ServerMessageType MessageType, byte[] Body) : IGameCmdMessage;
internal sealed record GuildVolunteerNotice(ServerMessageType MessageType, byte[] Body) : IGameNotiMessage;

internal sealed class GuildVolunteerReplyEncoder : GameCmdMessageEncoder<GuildVolunteerReply>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(GuildVolunteerReply message) =>
        OnePayload(message, message.Body);
}

internal sealed class GuildVolunteerNoticeEncoder : GameNotiMessageEncoder<GuildVolunteerNotice>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(GuildVolunteerNotice message) =>
        OnePayload(message, message.Body);
}

internal static class GuildVolunteerRegistration
{
    internal static void AddGuildVolunteerSlice(this IServiceCollection services)
    {
        services.AddSessionEntryParticipant<GuildVolunteerEntryParticipant>();
        ClientMessageType[] types =
        [
            ClientMessageType.GameGuildVolunteerRegister,
            ClientMessageType.GameGuildVolunteerRemove,
            ClientMessageType.GameGuildVolunteerRent,
            ClientMessageType.GameGuildVolunteerCancel,
            ClientMessageType.GameGuildVolunteerDetail,
            ClientMessageType.GameGuildVolunteerUse,
        ];
        foreach (var type in types)
        {
            services.AddGameCmdMessageDecoder<GuildVolunteerDecoder>(type);
            services.RegisterProtocolMessageHandler<GuildVolunteerRequestHandler, GuildVolunteerRequest, GameGuildVolunteerCommand>(type);
        }
        services.AddProtocolCommandHandler<GameGuildVolunteerCommand, bool, GameGuildVolunteerCommandHandler>(
            types.Select(type => new ProtocolCommandMessageBinding(type, typeof(GuildVolunteerRequest))).ToArray());
        services.AddGameCmdMessageEncoder<GuildVolunteerReply, GuildVolunteerReplyEncoder>();
        services.AddGameNotiMessageEncoder<GuildVolunteerNotice, GuildVolunteerNoticeEncoder>();
        services.AddNotificationHandler<GuildVolunteerUpdate, GuildVolunteerUpdateHandler>();
        services.AddNotificationHandler<GuildVolunteerSellerPaid, GuildVolunteerSellerPaidHandler>();
        services.AddNotificationHandler<GuildVolunteerInvalidation, GuildVolunteerInvalidationHandler>();
    }
}
