using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.LearnSkill;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
namespace Dfo.Server.Protocol.Tests.Game.LearnSkill;
public sealed class ChangeSkillSlotTests
{
    [Fact]
    public void Captured_request_is_registered_and_decodes_slots()
    {
        var services=new ServiceCollection();
        new ProtocolModule().ConfigureServices(services,new ConfigurationBuilder().Build());
        using var provider=services.BuildServiceProvider();
        var registration=Assert.Single(provider.GetServices<GameMessageDecoderRegistration>(),r=>r.Selector==1&&r.Type==0x001C);
        var decoder=(IGameMessageDecoder)provider.GetRequiredService(registration.DecoderType);
        var result=Assert.IsType<ChangeSkillSlotRequest>(decoder.Decode(GameMessageMetadata.Empty,Convert.FromHexString("000500FFFFFFFFD74132E1")));
        Assert.Equal((byte)0,result.Page); Assert.Equal((byte)5,result.First); Assert.Equal((byte)0,result.Second);
    }
    [Fact]
    public void Swap_uses_the_three_client_coordinates_without_validating_the_suffix()
    {
        var decoder = new ChangeSkillSlotDecoder();
        foreach (var body in new byte[][] { [7, 255, 204], [7, 255, 204, 0, 0, 0, 0, 0, 0, 0, 0] })
        {
            var request = Assert.IsType<ChangeSkillSlotRequest>(decoder.Decode(GameMessageMetadata.Empty, body));
            Assert.Equal((7, 255, 204), ((int)request.Page, (int)request.First, (int)request.Second));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Truncated_coordinates_cannot_be_read(int length) =>
        Assert.Throws<InvalidDataException>(() =>
            new ChangeSkillSlotDecoder().Decode(GameMessageMetadata.Empty, new byte[length]));
}
