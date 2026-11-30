using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Tests.Game;

public sealed class EquipmentLockProtocolTests
{
    [Fact]
    public void Lock_list_always_writes_the_countdown_field_for_pending_entries()
    {
        var encoded = Dfo.Server.Protocol.Game.GameInventorySnapshotCodec.EncodeEquipmentLocks(
            [new(1, Dfo.Server.Data.Inventory.InventoryContainerType.Main, 9, 2, 0)], []);
        Assert.Equal(Convert.FromHexString("01000009000200000000"), encoded);
    }

    [Theory]
    [InlineData(0x010B)]
    [InlineData(0x010C)]
    [InlineData(0x010D)]
    public void Equipment_lock_commands_accept_only_the_native_slot_coordinate(ushort type)
    {
        var services = new ServiceCollection();
        new ProtocolModule().ConfigureServices(services, new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var registration = Assert.Single(provider.GetServices<GameMessageDecoderRegistration>(),
            value => value.Selector == 1 && value.Type == type);
        var decoder = (IGameMessageDecoder)provider.GetRequiredService(registration.DecoderType);

        var request = decoder.Decode(GameMessageMetadata.Empty, [3, 12, 0]);
        Assert.Equal((ClientMessageType)(0x0001_0000 | type), Assert.IsAssignableFrom<IClientNetworkMessage>(request).MessageType);
        Assert.Throws<InvalidDataException>(() => decoder.Decode(GameMessageMetadata.Empty, [3, 12]));
        Assert.Throws<InvalidDataException>(() => decoder.Decode(GameMessageMetadata.Empty, [3, 12, 0, 0]));
    }
}
