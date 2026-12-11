using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Testing;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class ManagedContentGateTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = Start.AddDays(7);

    [Fact]
    public async Task Content_no_event_controls_is_always_open()
    {
        var gate = Create();
        Assert.True(await gate.IsAvailableAsync(GatedContent.Dungeon(999), Start.AddYears(-1), default));
        Assert.True(await gate.IsAvailableAsync(GatedContent.Town(999), End.AddYears(1), default));
    }

    [Fact]
    public async Task Controlled_content_follows_the_owning_event_period()
    {
        var gate = Create();
        Assert.False(await gate.IsAvailableAsync(GatedContent.Dungeon(700), Start.AddTicks(-1), default));
        Assert.True(await gate.IsAvailableAsync(GatedContent.Dungeon(700), Start, default));
        Assert.True(await gate.IsAvailableAsync(GatedContent.Quest(70), End.AddTicks(-1), default));
        Assert.False(await gate.IsAvailableAsync(GatedContent.Town(7), End, default));
    }

    [Fact]
    public async Task Kinds_keep_their_id_spaces_apart()
    {
        var gate = Create();
        Assert.False(await gate.IsAvailableAsync(GatedContent.Dungeon(700), End, default));
        Assert.True(await gate.IsAvailableAsync(GatedContent.Quest(700), End, default));
        Assert.True(await gate.IsAvailableAsync(GatedContent.Town(700), End, default));
    }

    private static ManagedContentGate Create()
    {
        var owner = new RegisteredManagedEvent(typeof(object),
            new(9200, "gate-owner", new(0, "initial", true, "Owner", "Owner", "", "", "", Start, End), false)
            {
                ControlledContent = new() { Dungeons = [700, 701], Quests = [70], Towns = [7] },
            }, new object());
        return new(new([owner], TestRequired.Absent<IEventPersistence>((_, _) => ValueTask.FromResult<EventConfiguration?>(null)),
            new EventPeriodRuleService(), TestRequired.TransactionScope()));
    }
}
