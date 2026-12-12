using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.World;

namespace Dfo.Server.Application.Events.Features.HotTime;

internal sealed class HotTimeExperienceBenefits(IDungeonRunQueryDomainService runs, HotTimeProgressService hotTime)
    : IGameplayBenefitSource<DungeonExperienceBenefitContext>
{
    public async ValueTask<GameplayBenefitBatch> DescribeAsync(
        DungeonExperienceBenefitContext context, DateTimeOffset at, CancellationToken ct)
    {
        var occasion = context.Occasion;
        var percent = 0;
        if (occasion.Event == ExperienceEvent.DungeonClear && occasion.RunId is { } runId
            && runs.Find(occasion.Character) is { } run && run.RunId == runId
            && run.Layout.DungeonId == occasion.DungeonId && HotTimeRuleService.AppliesTo(run.Layout))
            percent = (await hotTime.ReadAsync(occasion.Character, at, ct).ConfigureAwait(false)).ExperiencePercent;
        return new("hot-time", GameplayBenefitScope.For(occasion.Character),
            percent == 0 ? [] : [DungeonExperienceBenefits.Entry("experience", "疲劳燃烧", 710,
                ExperienceEvent.DungeonClear, percent / 100d, ExperienceBonusKind.FatigueBurn)]);
    }
}
