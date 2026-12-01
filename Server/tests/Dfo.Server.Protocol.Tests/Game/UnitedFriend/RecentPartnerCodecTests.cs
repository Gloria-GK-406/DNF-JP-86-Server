using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.UnitedFriend;

namespace Dfo.Server.Protocol.Tests.Game.UnitedFriend;

[Trait("Category", "Unit")]
public sealed class RecentPartnerCodecTests
{
    [Fact]
    public void The_query_requires_an_empty_body_and_has_an_empty_success()
    {
        var decoder = new RecentPartnerListDecoder();
        Assert.True(Assert.IsType<RecentPartnerListRequest>(decoder.Decode(GameMessageMetadata.Empty, [])).IsEmpty);
        Assert.False(Assert.IsType<RecentPartnerListRequest>(decoder.Decode(GameMessageMetadata.Empty, [0])).IsEmpty);
        Assert.Equal(Convert.FromHexString("0100000000"), RecentPartnerListEncoder.EncodeBody(new([])));
    }

    [Fact]
    public void The_list_carries_the_dungeon_and_play_time_and_the_notice_only_changes_the_channel()
    {
        byte[] name = "Beta"u8.ToArray();
        var list = new RecentPartnerListResponse([new(name, 11, 20, 2, 0x21, 144, 1_800_000_000)]);
        Assert.Equal(Convert.FromHexString("0101000000010B0004000000426574611402000000219000000000D2496B"),
            RecentPartnerListEncoder.EncodeBody(list));
        Assert.Equal(Convert.FromHexString("010000000104000000426574610000"),
            RecentPartnerPresenceEncoder.EncodeBody(new(name, 0)));
        Assert.Equal(Convert.FromHexString("010000000104000000426574610A00"),
            RecentPartnerPresenceEncoder.EncodeBody(new(name, 10)));
    }
}
