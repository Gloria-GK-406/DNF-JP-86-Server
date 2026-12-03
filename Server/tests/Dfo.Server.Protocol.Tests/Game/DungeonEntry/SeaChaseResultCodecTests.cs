using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SeaChase;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Tests.Game.DungeonEntry;

public sealed class SeaChaseResultCodecTests
{
    [Fact]
    public void Sea_chase_results_reach_the_gameplay_command_on_the_native_key()
    {
        var services = new ServiceCollection();
        new ProtocolModule().ConfigureServices(services, new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var registration = Assert.Single(provider.GetServices<GameMessageDecoderRegistration>(),
            candidate => candidate.Selector == 1 && candidate.Type == 0x026D);
        var decoder = (IGameMessageDecoder)provider.GetRequiredService(registration.DecoderType);
        var metadata = new GameMessageMetadata(1, 0x026D, 0, 12) { InboundOrdinal = 17 };

        foreach (var count in new byte[] { 0, 1, 8 })
        {
            var message = Assert.IsType<SeaChaseResultReport>(decoder.Decode(metadata, [count, 0, 0, 0]));
            Assert.Equal((uint)count, message.ParticipantCount);
            Assert.Same(metadata, message.Metadata);
            var route = Assert.Single(provider.GetServices<MessageHandlerRegistration>(),
                candidate => candidate.MessageType == message.MessageType);
            Assert.Equal(MessageHandlerRouteKind.ProtocolCommand, route.Route);
            Assert.Equal(typeof(GameSeaChaseResultCommand), route.ProtocolCommandType);
        }

        var raw = Assert.IsType<SeaChaseResultReport>(decoder.Decode(metadata, [1, 2, 3, 4]));
        Assert.Equal(0x04030201U, raw.ParticipantCount);
        Assert.Null(decoder.Decode(metadata, [1, 0, 0]));
        Assert.Null(decoder.Decode(metadata, [1, 0, 0, 0, 0]));
    }
}
