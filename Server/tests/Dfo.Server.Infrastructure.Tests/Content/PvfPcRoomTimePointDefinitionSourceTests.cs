using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfPcRoomTimePointDefinitionSourceTests
{
    [SkippableFact]
    public void Reads_the_native_daily_and_period_rewards()
    {
        var options = new PvfContentOptions();
        Skip.If(options.ResolveArchivePath() is null, "Script.pvf unavailable; set PVF_ARCHIVE_PATH.");
        using var provider = new PvfArchiveProvider(options);
        var definition = new PvfPcRoomTimePointDefinitionSource(provider).Read();
        Assert.Equal([1_800_000, 3_600_000, 7_200_000, 10_800_000], definition.Daily.Select(stage => stage.Required));
        Assert.Equal([5, 10, 15, 20], definition.Period.Select(stage => stage.Required));
        Assert.Equal(490003510, definition.Daily[0].ItemId);
        Assert.Equal(490003518, definition.Period[^1].ItemId);
    }
}
