using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;
using Dfo.Server.Networking.Runtime;
using Dfo.Server.Protocol;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Networking.Tests.Integration;

public sealed class AvatarTreatmentRegistrationTests
{
    [Theory]
    [InlineData(0x01CC, "4100C69928000500A6C70D0603")]
    [InlineData(0x01F3, "41000500")]
    public void Game_endpoint_recognizes_native_avatar_treatment_frames(ushort type, string hex)
    {
        var services = new ServiceCollection().AddLogging();
        var configuration = new ConfigurationBuilder().Build();
        new NetworkingModule().ConfigureServices(services, configuration);
        new ProtocolModule().ConfigureServices(services, configuration);
        using var provider = services.BuildServiceProvider();
        var registrations = provider.GetServices<GameMessageDecoderRegistration>()
            .Where(registration => registration.Selector == 1 && registration.Type == type);
        var decoder = new GameMessageDecoderRegistry(registrations, provider).Find(1, type);

        Assert.NotNull(decoder);
        var message = decoder.Decode(GameMessageMetadata.Empty, Convert.FromHexString(hex));
        Assert.NotNull(message);
        Assert.Equal((ClientMessageType)(0x0001_0000 | type), message.MessageType);
    }
}
