using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfAccountStrikerDefinitionSourceTests
{
    [SkippableFact]
    public void Reads_the_native_roster_limit_whitelist_and_default_costume()
    {
        var options = new PvfContentOptions();
        Skip.If(options.ResolveArchivePath() is null, "Script.pvf unavailable; set PVF_ARCHIVE_PATH.");
        using var provider = new PvfArchiveProvider(options);
        var rules = new PvfAccountStrikerDefinitionSource(provider).Load();
        Assert.Equal(50, rules.MinimumLevel);
        Assert.Equal(1, rules.MaximumSelections);
        Assert.Equal(63, rules.SkillScripts[(0, 1, 73)]);
        Assert.Equal(9, rules.DefaultAvatars[(0, 1)].Count);
    }
}
