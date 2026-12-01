using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.CeraShopRecipient;

internal sealed record CeraShopRecipientRequest(GameMessageMetadata Metadata, byte[]? Name) : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameCeraShopRecipient;
}

internal enum CeraShopRecipientError : byte
{
    Unavailable = 0x02,
    Self = 0x07,
    NotFound = 0x15,
}

internal sealed record CeraShopRecipientResponse(CharacterPublicIdentity? Identity, CeraShopRecipientError Error = default) : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCeraShopRecipient;
}

internal sealed class CeraShopRecipientDecoder : IGameMessageDecoder
{
    // A21's successful response reads the name into a 20-byte DString buffer, including its terminator.
    private const int MaximumNameBytes = 19;

    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body)
    {
        var byteCount = body.Length - CharacterNameField.LengthPrefixSize;
        return new CeraShopRecipientRequest(metadata,
            byteCount is > 0 and <= MaximumNameBytes
            && CharacterNameField.TryRead(body, 0, out var name)
            && name.Length == byteCount && !name.AsSpan().Contains((byte)0)
                ? name : null);
    }
}

internal sealed class CeraShopRecipientEncoder : GameCmdMessageEncoder<CeraShopRecipientResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CeraShopRecipientResponse message)
    {
        if (message.Identity is not { } target)
            return OnePayload(message, GameCmdEnvelope.Refuse((byte)message.Error));

        Span<byte> payload = stackalloc byte[CharacterNameField.LengthPrefixSize + target.Name.Length + 8];
        BinaryPrimitives.WriteInt32LittleEndian(payload, target.Name.Length);
        target.Name.CopyTo(payload[CharacterNameField.LengthPrefixSize..]);
        var details = payload[(CharacterNameField.LengthPrefixSize + target.Name.Length)..];
        BinaryPrimitives.WriteInt16LittleEndian(details, checked((short)target.Level));
        details[2] = checked((byte)target.Job);
        details[3] = checked((byte)target.GrowType);
        details[4] = 1; // The client initializes this flag to true and uses it when formatting the career name.
        details[5] = 0; // Received gifts on this server, where gift settlement is unavailable.
        details[6] = 0; // Local lookup has no regional server label to project.
        details[7] = 0; // Use the client's ordinary recipient display route.
        return OnePayload(message, GameCmdEnvelope.Accept(payload));
    }
}

internal sealed class CeraShopRecipientHandler(ICommandBus commands)
    : ClientMessageHandler<CeraShopRecipientRequest>, IProtocolCommandMessageHandler<GameCeraShopRecipientCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context,
        CeraShopRecipientRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameCeraShopRecipientCommand(context, message), ct).ConfigureAwait(false);
}

internal static class CeraShopRecipientRegistration
{
    internal static IServiceCollection AddCeraShopRecipientSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<CeraShopRecipientDecoder>(ClientMessageType.GameCeraShopRecipient);
        services.AddGameCmdMessageEncoder<CeraShopRecipientResponse, CeraShopRecipientEncoder>();
        services.AddProtocolCommandHandler<GameCeraShopRecipientCommand, CeraShopRecipientResponse, GameCeraShopRecipientCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameCeraShopRecipient, typeof(CeraShopRecipientRequest)));
        services.RegisterProtocolMessageHandler<CeraShopRecipientHandler, CeraShopRecipientRequest, GameCeraShopRecipientCommand>(
            ClientMessageType.GameCeraShopRecipient);
        return services;
    }
}
