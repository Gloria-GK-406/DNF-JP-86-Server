using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Tests.Game.SelectCharacter;

namespace Dfo.Server.Protocol.Tests.Game;

[Trait("Category", "Unit")]
public sealed class CraneEntryProjectionTests
{
    [Theory]
    [InlineData(null, 4)]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    public void Enabled_crane_projects_the_exchange_index_and_disabled_retains_the_entry_byte(int? exchange, byte expected)
    {
        var seed = SelectCharacterPayloadTestData.CreateComplete();
        seed = seed with { Account = seed.Account with { Relations = seed.Account.Relations with { PcRoomPlayTimeState = 4 } } };
        var batch = SelectedCharacterStateMessageFactory.Create(seed, ManagedEventClientFrames.Empty, (byte?)exchange);
        var notice = Assert.Single(batch.Events.OfType<PcRoomPlayTimeStateMessage>());
        Assert.Equal(0x01A8, notice.Type);
        Assert.Equal(new byte[] { expected }, notice.EncodeBody());
    }
}
