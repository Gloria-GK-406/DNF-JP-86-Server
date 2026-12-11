using Dfo.Server.Data.Characters;
using Dfo.Server.Application.Characters;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.World;

internal interface ILuckyDungeonEntryBenefits
{
    ValueTask<(IReadOnlyList<DungeonRunParticipant> Participants, LuckyCharacterPeriod Period)> CaptureAsync(
        IReadOnlyList<DungeonRunParticipant> participants,
        DungeonLayout layout, DateTimeOffset now, CancellationToken ct);
}

internal sealed class LuckyDungeonEntryBenefits(ILuckyCharacterPeriodSource events, ILuckyCharacterBurning burning,
    ICharacterDomainService characters, IFatigueConsumptionQuery consumption,
    LuckyCharacterBenefitRuleService rules)
    : ILuckyDungeonEntryBenefits
{
    public async ValueTask<(IReadOnlyList<DungeonRunParticipant> Participants, LuckyCharacterPeriod Period)> CaptureAsync(
        IReadOnlyList<DungeonRunParticipant> participants,
        DungeonLayout layout, DateTimeOffset now, CancellationToken ct)
    {
        if (layout.Mode.Kind is not (DungeonRunKind.Ordinary or DungeonRunKind.AncientGate or DungeonRunKind.SeaChase))
            return (participants, LuckyCharacterPeriod.Closed);
        var period = await events.ReadAtAsync(now, ct).ConfigureAwait(false);
        if (period.Jobs.IsEmpty)
            return (participants, period);

        var canBurn = layout.ConsumesFatigue && (layout.EntryOnlyFatigue ?? 1) > 0
            && await consumption.ShouldConsumeAsync(ct).ConfigureAwait(false);
        var result = new List<DungeonRunParticipant>(participants.Count);
        foreach (var participant in participants)
        {
            var identity = await characters.Get(participant.CharacterId).IdentityAsync(ct).ConfigureAwait(false);
            var lucky = identity is not null && period.Includes(identity.Job);
            var burnsFatigue = lucky && canBurn && burning.IsEnabled(participant.CharacterId, period.Revision)
                && rules.AllowsDungeonBurning(layout.DungeonId);
            result.Add(participant with { IsLuckyCharacter = lucky, BurnsFatigue = burnsFatigue });
        }
        return (result, period);
    }
}
