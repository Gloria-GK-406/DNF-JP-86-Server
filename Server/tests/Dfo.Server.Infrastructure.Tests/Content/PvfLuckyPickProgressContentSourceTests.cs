using Dfo.Pvf.Tests.Support;
using Dfo.Server.Infrastructure.Content;

namespace Dfo.Server.Infrastructure.Tests.Content;

public sealed class PvfLuckyPickProgressContentSourceTests
{
    [Theory]
    [InlineData(0, false)]
    [InlineData(2, true)]
    [InlineData(4, false)]
    public void Only_matching_two_clear_milestones_enable_the_projection(int step, bool expected)
    {
        var builder = new PvfArchiveBuilder();
        var script = builder.AddScript("event", "kingofpickevent.evt").Tag("[min level]").Int(1)
            .Tag("[condition reward bonus]");
        for (var i = 1; i <= 10 && step > 0; i++)
            script.Int(i * step).Int(1);
        script.Tag("[/condition reward bonus]").End();

        var path = Path.Combine(Path.GetTempPath(), $"lucky-pick-progress-{Guid.NewGuid():N}.pvf");
        try
        {
            File.WriteAllBytes(path, builder.Build());
            using var provider = new PvfArchiveProvider(new() { ArchivePath = path });
            Assert.Equal(expected, new PvfLuckyPickProgressContentSource(provider).HasRecommendedClearMilestones);
        }
        finally { File.Delete(path); }
    }
}
