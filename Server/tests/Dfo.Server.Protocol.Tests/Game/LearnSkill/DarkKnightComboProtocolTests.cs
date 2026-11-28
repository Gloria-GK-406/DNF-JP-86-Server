using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.DarkKnightCombo;

namespace Dfo.Server.Protocol.Tests.Game.LearnSkill;

[Trait("Category", "Unit")]
public sealed class DarkKnightComboProtocolTests
{
    [Fact]
    public void Edit_accepts_the_native_count_upper_bound_and_keeps_empty_columns()
    {
        var decoder = new SaveDarkKnightComboDecoder();
        var body = Convert.FromHexString("010376000202000800770000");
        var message = Assert.IsType<SaveDarkKnightComboRequest>(decoder.Decode(GameMessageMetadata.Empty, body));
        Assert.Equal((byte)1, message.PageIndex);
        Assert.Collection(message.Sequences,
            root =>
            {
                Assert.Equal((ushort)118, root.RootSkillId);
                Assert.Equal(new ushort[] { 2, 8 }, root.ChildSkillIds);
            },
            root =>
            {
                Assert.Equal((ushort)119, root.RootSkillId);
                Assert.Empty(root.ChildSkillIds);
            });
    }

    [Theory]
    [InlineData("")]
    [InlineData("0200")]
    [InlineData("0000760000")]
    [InlineData("00017600020200")]
    [InlineData("0002760000760000")]
    [InlineData("000276000001")]
    public void Edit_rejects_invalid_page_truncated_or_excess_records_and_duplicate_roots(string body)
    {
        var decoder = new SaveDarkKnightComboDecoder();
        Assert.Throws<InvalidDataException>(() =>
            decoder.Decode(GameMessageMetadata.Empty, Convert.FromHexString(body)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("02")]
    [InlineData("0100")]
    public void Extension_reset_requires_exactly_one_supported_page_byte(string body)
    {
        var decoder = new ResetDarkKnightExtensionDecoder();
        Assert.Throws<InvalidDataException>(() =>
            decoder.Decode(GameMessageMetadata.Empty, Convert.FromHexString(body)));
    }
}
