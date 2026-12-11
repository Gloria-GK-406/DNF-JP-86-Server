using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

/// <summary>Counts experience earned in an ordinary, non-practice run the character is still in.</summary>
internal sealed class FourDayChallengeExperience(IDungeonRunQueryDomainService runs, IFourDayChallengeDomainService challenge)
    : IExperienceAwardObserver
{
    public async ValueTask ObserveAsync(ExperienceOccasion occasion, ExperienceAward award, DateTimeOffset at,
        CancellationToken ct)
    {
        if (occasion is { Event: ExperienceEvent.MonsterKill or ExperienceEvent.DungeonClear, RunId: { } runId }
            && runs.Find(occasion.Character) is { Layout: { IsPractice: false, Mode.Kind: DungeonRunKind.Ordinary } } run
            && run.RunId == runId)
            await challenge.RecordExperienceAsync(occasion.Account, award.Gained, at, ct).ConfigureAwait(false);
    }
}
