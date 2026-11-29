using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Tests.Game.CargoTransport;

[Trait("Category", "Unit")]
public sealed class CargoTransportProtocolTests
{
    [Fact]
    public void Native_confirmation_enters_the_game_message_registry()
    {
        var services = new ServiceCollection();
        new ProtocolModule().ConfigureServices(services, new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var registration = Assert.Single(provider.GetServices<GameMessageDecoderRegistration>(),
            item => item.Selector == 1 && item.Type == 0x022E);
        var decoder = (IGameMessageDecoder)provider.GetRequiredService(registration.DecoderType);
        var message = decoder.Decode(GameMessageMetadata.Empty, Convert.FromHexString("410003000102000000"));
        Assert.NotNull(message);
        Assert.Equal((ClientMessageType)0x0001_022E, message.MessageType);
    }
}
