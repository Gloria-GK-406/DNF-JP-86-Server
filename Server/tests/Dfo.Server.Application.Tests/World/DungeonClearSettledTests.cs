using System.Text.Json;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Tests.World;

[Trait("Category", "Unit")]
public sealed class DungeonClearSettledTests
{
    private static readonly DungeonClearSettled Clear = new(new AccountId(1), new CharacterId(10),
        new DungeonRunId(Guid.Parse("3d4b2f43-0f3b-4c7c-9d64-0d8d0c0e4f11")), 501, DungeonDifficulty.Tier2,
        DungeonRunKind.Ordinary, 60, new DateTimeOffset(2026, 12, 11, 3, 0, 0, TimeSpan.Zero))
    {
        ClearOpen = true,
        ClearedAt = new DateTimeOffset(2026, 12, 11, 2, 59, 0, TimeSpan.Zero),
        ConsumesFatigue = true,
        Participated = true,
        Awarded = true,
        PartySize = 2,
        ElapsedSeconds = 300,
        ClientRankPoint = 99,
        AllRoomsCleared = true,
    };

    public static TheoryData<string, DungeonClearSettled, bool> OrdinaryRule => new()
    {
        { "verified ordinary clear", Clear, true },
        { "clear not open", Clear with { ClearOpen = false }, false },
        { "practice run", Clear with { IsPractice = true }, false },
        { "special kind", Clear with { Kind = DungeonRunKind.Hell }, false },
        // Participation, fatigue and timestamps are observers' own conditions, not part of the base rule.
        { "not a participant", Clear with { Participated = false }, true },
        { "no fatigue", Clear with { ConsumesFatigue = false }, true },
        { "no recorded clear time", Clear with { ClearedAt = null }, true },
    };

    [Theory]
    [MemberData(nameof(OrdinaryRule))]
    public void The_base_rule_is_a_verified_non_practice_ordinary_clear(string _, DungeonClearSettled clear, bool expected) =>
        Assert.Equal(expected, clear.IsOrdinaryClear);

    [Fact]
    public void The_fact_survives_its_stored_form()
    {
        var json = JsonSerializer.Serialize(Clear);

        Assert.Equal(Clear, JsonSerializer.Deserialize<DungeonClearSettled>(json));
        Assert.DoesNotContain(nameof(DungeonClearSettled.IsOrdinaryClear), json);
    }
}
