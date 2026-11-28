using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfCharacterMoodContentSourceTests
{
    [SkippableFact]
    public void Archive_separates_neutral_direct_locked_and_special_moods()
    {
        Skip.IfNot(ContentArchive.Available, ContentArchive.SkipReason);
        using var provider = ContentArchive.CreateProvider();
        var moods = new PvfCharacterMoodContentSource(provider).Definitions;

        Assert.Equal(new(0, false), moods[0]);
        Assert.Equal(new(1, false), moods[1]);
        Assert.Equal(new(3, false), moods[10]);
        Assert.Equal(new(5, true), moods[1000]);
        Assert.Equal(new(300, true), moods[1001]);
        Assert.False(moods.ContainsKey(ushort.MaxValue));
    }
}
