using Dfo.Server.Data.Events;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfMahjongDefinitionSourceTests
{
    [SkippableFact]
    public async Task Reads_the_four_round_rules_and_ticket_from_the_A21_archive()
    {
        var options = new PvfContentOptions();
        Skip.If(options.ResolveArchivePath() is null, "Script.pvf unavailable; set PVF_ARCHIVE_PATH.");
        using var provider = new PvfArchiveProvider(options);
        var actual = await new PvfMahjongDefinitionSource(provider).ReadAsync(default);

        Assert.Equal((17, 5, 3), (actual.MinimumLevel, actual.MaximumAttempts, actual.ClearsPerAttempt));
        Assert.Equal(new MahjongRoundRules[]
        {
            new(3, 15, 10004875, 1),
            new(3, 10, 10004875, 2),
            new(3, 8, 10004875, 3),
            new(4, 5, 10004875, 4),
        }, actual.Rounds);
        var ticket = await new PvfItemPlacementDefinitionSource(provider).GetAsync(10004875, default);
        Assert.NotNull(ticket);
        Assert.Equal(ItemWorldClass.Interchangeable, ticket.WorldClass);
    }
}
