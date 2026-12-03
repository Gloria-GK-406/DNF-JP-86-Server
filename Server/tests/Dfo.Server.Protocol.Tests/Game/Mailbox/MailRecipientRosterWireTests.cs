using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.MailRecipientRoster;
using Dfo.Server.Networking.Framing;

namespace Dfo.Server.Protocol.Tests.Game.Mailbox;

public sealed class MailRecipientRosterWireTests
{
    [Fact]
    public void Empty_request_retains_metadata_and_does_not_take_a_group_from_the_body()
    {
        var decoder = new MailRecipientRosterDecoder();
        var metadata = new GameMessageMetadata(1, 0x0314, 0x12345678, 0x3412)
        {
            Reserved = 7,
            InboundOrdinal = 51,
            SequenceIsFresh = true,
        }.WithRawBody([]);
        var request = Assert.IsType<MailRecipientRosterRequest>(decoder.Decode(metadata, []));
        Assert.Same(metadata, request.Metadata);
        Assert.Equal(7, request.ServerGroup);
        Assert.Throws<InvalidDataException>(() => decoder.Decode(metadata, [7]));
    }

    [Fact]
    public void Notice_keeps_raw_name_bytes_within_the_client_buffer()
    {
        var largest = Enumerable.Repeat((byte)'A', 29).ToArray();
        var notice = new MailRecipientRosterNotice(1, [[], [0x41, 0], new byte[30], largest, [0xE6, 0x9C, 0x88]]);
        byte[] expected =
        [
            1, 2,
            0, 0, 0, 0, 29, 0, 0, 0, .. largest,
            0, 0, 0, 0, 3, 0, 0, 0, 0xE6, 0x9C, 0x88,
        ];
        Assert.Equal(GameServerFrameEncoder.Encode(0, 0x02CE, expected),
            Assert.Single(new MailRecipientRosterNoticeEncoder().Encode(notice)));
    }

    [Fact]
    public void Notice_bounds_the_number_of_entries_to_the_unsigned_byte_count()
    {
        var names = Enumerable.Repeat(new byte[] { 0x41 }, 256).ToArray();
        var notice = new MailRecipientRosterNotice(1, names);
        var frame = Assert.Single(new MailRecipientRosterNoticeEncoder().Encode(notice)).AsSpan();
        var body = frame[GameServerFrameEncoder.HeaderLength..];
        Assert.Equal(1, body[0]);
        Assert.Equal(255, body[1]);
        Assert.Equal(2 + 255 * 9, body.Length);
    }
}
