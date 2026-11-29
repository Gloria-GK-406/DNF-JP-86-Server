using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.AccountStriker;

public sealed record AccountStrikerSkillInfoRequest(GameMessageMetadata Metadata, ushort? RosterPosition)
    : IClientNetworkMessage
{
    public ClientMessageType MessageType => ClientMessageType.GameAccountStrikerSkillInfo;
}

internal sealed record AccountStrikerSkillInfoResponse(ushort RosterPosition, AccountStrikerSkillPage? Page)
    : IGameCmdMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameAccountStrikerSkillInfo;
}

internal sealed class AccountStrikerSkillInfoDecoder : IGameMessageDecoder
{
    public IClientNetworkMessage Decode(GameMessageMetadata metadata, ReadOnlySpan<byte> body) =>
        new AccountStrikerSkillInfoRequest(metadata, body.Length == sizeof(ushort)
            ? BinaryPrimitives.ReadUInt16LittleEndian(body)
            : null);
}

internal sealed class AccountStrikerSkillInfoEncoder : GameCmdMessageEncoder<AccountStrikerSkillInfoResponse>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(AccountStrikerSkillInfoResponse message)
    {
        if (message.Page is not { } page
            || page.Skills.Count > byte.MaxValue
            || page.Skills.Any(skill => skill.Slot is < 0 or > byte.MaxValue || skill.SkillId is 0 or > ushort.MaxValue))
            return OnePayload(message, GameCmdEnvelope.Refuse(0));

        var payload = new byte[5 + 4 * page.Skills.Count];
        BinaryPrimitives.WriteUInt16LittleEndian(payload, message.RosterPosition);
        payload[2] = page.Career.Job;
        payload[3] = page.Career.PackedGrowType;
        payload[4] = checked((byte)page.Skills.Count);
        var offset = 5;
        foreach (var skill in page.Skills)
        {
            payload[offset] = checked((byte)skill.Slot);
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(offset + 1), checked((ushort)skill.SkillId));
            payload[offset + 3] = skill.Level;
            offset += 4;
        }

        return OnePayload(message, GameCmdEnvelope.Accept(payload));
    }
}

public sealed class AccountStrikerSkillInfoHandler(ICommandBus commands)
    : ClientMessageHandler<AccountStrikerSkillInfoRequest>, IProtocolCommandMessageHandler<GameAccountStrikerSkillInfoCommand>
{
    protected override async ValueTask HandleMessageAsync(
        NetworkDispatchContext context, AccountStrikerSkillInfoRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new GameAccountStrikerSkillInfoCommand(context, message), ct).ConfigureAwait(false);
}

internal static class AccountStrikerRegistration
{
    internal static void AddAccountStrikerSlice(this IServiceCollection services)
    {
        services.AddAccountStrikerSelect();
        services.AddGameCmdMessageDecoder<AccountStrikerSkillInfoDecoder>(ClientMessageType.GameAccountStrikerSkillInfo);
        services.AddGameCmdMessageEncoder<AccountStrikerSkillInfoResponse, AccountStrikerSkillInfoEncoder>();
        services.AddProtocolCommandHandler<GameAccountStrikerSkillInfoCommand, bool, GameAccountStrikerSkillInfoCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameAccountStrikerSkillInfo, typeof(AccountStrikerSkillInfoRequest)));
        services.RegisterProtocolMessageHandler<AccountStrikerSkillInfoHandler, AccountStrikerSkillInfoRequest, GameAccountStrikerSkillInfoCommand>(
            ClientMessageType.GameAccountStrikerSkillInfo);
    }
}
