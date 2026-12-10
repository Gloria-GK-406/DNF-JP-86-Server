using System.Buffers.Binary;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.ManagedEvents;

namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

[Trait("Category", "Unit")]
public sealed class EpicRoadEventInfoTests
{
    [Fact]
    public async Task Static_gate_event_and_remaining_count_follow_online_toggle()
    {
        const int id = IEpicRoadDomainService.EventId;
        await using var server = await ManagedEventBaselineHost.StartAsync(
            configureServices: ManagedEventBaselineHost.RegisterIsolatedSelection);

        await Change(new(id, 0, "configure", "Epic Road", "Epic Road", "", "", "",
            server.Now.AddHours(-1), server.Now.AddHours(1)));
        await server.SeedPlayerAsync();
        await server.SelectCharacterAsync();
        Assert.DoesNotContain(Information(), info => info.EventId == id);

        await Change(new(id, 1, "enable"));
        Assert.False(Assert.Single(Information(), info => info.EventId == id).HasDetail);
        Assert.Equal(10, Remaining());

        await Change(new(id, 2, "disable"));
        Assert.DoesNotContain(Information(), info => info.EventId == id);
        Assert.Equal(0, Remaining());

        await Change(new(id, 3, "enable"));
        Assert.False(Assert.Single(Information(), info => info.EventId == id).HasDetail);
        Assert.Equal(10, Remaining());

        EventInfo[] Information() => Assert.Single(server.SelectedMessages.OfType<EventInformationMessage>()).Information;
        byte Remaining() => Assert.Single(server.SelectedFrames, frame => frame[0] == 0
            && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == 0x049A
            && BinaryPrimitives.ReadUInt32LittleEndian(frame.AsSpan(frame.Length - 5)) == IEpicRoadDomainService.DungeonId)[^1];

        async Task Change(EventChange change)
        {
            using var response = await server.ChangeAsGmAsync(change);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
            Assert.Equal(1, await server.DrainConfigurationRefreshAsync());
            Assert.DoesNotContain(server.SelectedFrames, frame => frame[0] == 0
                && BinaryPrimitives.ReadUInt16LittleEndian(frame.AsSpan(1)) == GameProtocol.ActivityNpcDisplayType);
        }
    }
}
