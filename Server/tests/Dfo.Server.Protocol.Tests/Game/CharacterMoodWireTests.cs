using System.Buffers.Binary;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.CharacterMood;

namespace Dfo.Server.Protocol.Tests.Game;

public sealed class CharacterMoodWireTests
{
    [Fact]
    public void Request_and_success_preserve_the_u16_id()
    {
        var request = Assert.IsType<CharacterMoodRequest>(new CharacterMoodDecoder()
            .Decode(GameMessageMetadata.Empty, new byte[] { 0xE8, 0x03 }));
        Assert.Equal(1000, request.Mood);
        IServerMessageEncoder encoder = new CharacterMoodEncoder();
        var frame = Assert.Single(encoder.Encode(new CharacterMoodResponse(request.Mood, CharacterMoodChange.Applied)));
        Assert.Equal(1, frame[0]);
        Assert.Equal(0x00FE, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)));
        Assert.Equal(new byte[] { 1, 0xE8, 0x03 }, frame[15..]);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(3)]
    public void Request_rejects_any_other_length(int length) =>
        Assert.Throws<InvalidDataException>(() => new CharacterMoodDecoder().Decode(GameMessageMetadata.Empty, new byte[length]));
}
