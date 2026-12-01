using System.Buffers.Binary;
using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.CharacterBuffs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Tests.Game;

[Trait("Category", "Unit")]
public sealed class GiantDragonBuffProjectionTests
{
    [Fact]
    public void Settlement_removes_the_spent_card_then_registers_the_next_card_before_showing_it()
    {
        var cell = new MazeCell(0, 0);
        var owner = new CharacterId(1);
        var layout = new DungeonLayout(3200, 0, 1, 1, cell, cell, 38119, 1,
            new Dictionary<MazeCell, DungeonCellDefinition> { [cell] = DungeonCellDefinition.Fixed(38119) })
        {
            Mode = new DungeonRunMode.GiantDragon(null),
            GiantDragonCardsAtEntry = ImmutableDictionary<CharacterId, GiantDragonEntryCard>.Empty.Add(owner, new(110, true)),
        };
        var run = new DungeonRunState(layout, cell, 38119, new HashSet<MazeCell> { cell }, DateTimeOffset.UnixEpoch,
            CurrentCellState: new(cell, 38119, 0, 1, [], []));
        Assert.Equal(110, DungeonBuffProjection.ActiveGiantDragonCard(run, owner));
        Assert.Equal(new CharacterBuffRemoved(110), DungeonBuffProjection.GiantDragonEntry(run, owner));
        Assert.Collection(DungeonBuffProjection.GiantDragonClear(run, owner, 110),
            message => Assert.Equal(new CharacterBuffRemoved(110), message),
            message => Assert.Equal(new CharacterBuffAdded(110, State1: 0), message),
            message => Assert.Equal(new GiantDragonClearCard(110), message));
        var inactive = run with
        {
            Layout = layout with { GiantDragonCardsAtEntry = layout.GiantDragonCardsAtEntry.SetItem(owner, new(110, false)) },
        };
        Assert.Null(DungeonBuffProjection.ActiveGiantDragonCard(inactive, owner));
        Assert.Equal(new CharacterBuffRemoved(110), DungeonBuffProjection.GiantDragonEntry(inactive, owner));
    }

    [Fact]
    public void Registered_clear_card_encoder_writes_the_A21_flag_and_card_id()
    {
        var services = new ServiceCollection();
        new ProtocolModule().ConfigureServices(services, new ConfigurationBuilder().Build());
        using var provider = services.BuildServiceProvider();
        var registration = provider.GetServices<ServerMessageEncoderRegistration>()
            .Single(value => value.MessageType == typeof(GiantDragonClearCard));
        var encoder = (IServerMessageEncoder)provider.GetRequiredService(registration.EncoderType);
        var frame = Assert.Single(encoder.Encode(new GiantDragonClearCard(115)));
        Assert.Equal(0, frame[0]);
        Assert.Equal((ushort)0x0268, BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)));
        Assert.Equal(new byte[] { 1, 115, 0, 0, 0 }, frame[15..]);
    }
}
