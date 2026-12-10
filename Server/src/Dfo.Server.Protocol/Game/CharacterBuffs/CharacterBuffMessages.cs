using System.Buffers.Binary;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.Dungeons.Departure;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;

namespace Dfo.Server.Protocol.Game.CharacterBuffs;

internal abstract record CharacterBuffStateMessage : GameStateSynchronizationMessage, IGameNotiMessage;

internal sealed record CharacterBuffAdded(int BuffId, int State1) : CharacterBuffStateMessage
{
    public override ServerMessageType MessageType => ServerMessageType.GameCharacterBuffAdded;
    internal override ushort Type => 0x01E8;
    internal override byte[] EncodeBody()
    {
        var body = new byte[17];
        body[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), BuffId);
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(5), State1);
        return body;
    }
}

internal sealed record CharacterBuffRemoved(int BuffId) : CharacterBuffStateMessage
{
    public override ServerMessageType MessageType => ServerMessageType.GameCharacterBuffRemoved;
    internal override ushort Type => 0x01E9;
    internal override byte[] EncodeBody()
    {
        var body = new byte[5];
        body[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), BuffId);
        return body;
    }
}

internal sealed record CharacterDungeonBuffs(IReadOnlyList<int> BuffIds) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameCharacterDungeonBuffs;
}

internal sealed class CharacterBuffAddedEncoder : GameNotiMessageEncoder<CharacterBuffAdded>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CharacterBuffAdded message) =>
        OnePayload(message, message.EncodeBody());
}

internal sealed class CharacterBuffRemovedEncoder : GameNotiMessageEncoder<CharacterBuffRemoved>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CharacterBuffRemoved message) =>
        OnePayload(message, message.EncodeBody());
}

internal sealed class CharacterDungeonBuffsEncoder : GameNotiMessageEncoder<CharacterDungeonBuffs>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(CharacterDungeonBuffs message)
    {
        var body = new byte[sizeof(ushort) + sizeof(int) * message.BuffIds.Count];
        BinaryPrimitives.WriteUInt16LittleEndian(body, checked((ushort)message.BuffIds.Count));
        for (var index = 0; index < message.BuffIds.Count; index++)
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(sizeof(ushort) + sizeof(int) * index), message.BuffIds[index]);
        return OnePayload(message, body);
    }
}

internal sealed record GiantDragonClearCard(int BuffId) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameGiantDragonClearCard;
}

internal sealed class GiantDragonClearCardEncoder : GameNotiMessageEncoder<GiantDragonClearCard>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(GiantDragonClearCard message)
    {
        var body = new byte[5];
        body[0] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(1), message.BuffId);
        return OnePayload(message, body);
    }
}

internal static class CharacterBuffRegistration
{
    internal static void AddCharacterBuffSlice(IServiceCollection services)
    {
        services.AddGameNotiMessageEncoder<CharacterBuffAdded, CharacterBuffAddedEncoder>();
        services.AddGameNotiMessageEncoder<CharacterBuffRemoved, CharacterBuffRemovedEncoder>();
        services.AddGameNotiMessageEncoder<CharacterDungeonBuffs, CharacterDungeonBuffsEncoder>();
        services.AddGameNotiMessageEncoder<GiantDragonClearCard, GiantDragonClearCardEncoder>();
        services.AddDungeonDepartureParticipant<DungeonBuffDepartureParticipant>();
        services.AddSessionEntryParticipant<GuildAttributeBuffEntryParticipant>();
    }
}
