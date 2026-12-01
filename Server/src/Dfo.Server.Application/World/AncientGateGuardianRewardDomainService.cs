using System.Collections.Immutable;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.UsageQuotas;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.World;

internal sealed class AncientGateGuardianRewardDomainService(IDailyResetRuleService days,
    IUsageQuotaDomainService quotas, IEventService events, IIndependentDropRuleService independentDrops) : IAncientGateGuardianRewardDomainService
{
    public async ValueTask<IReadOnlyList<RolledDrop>> PrepareAsync(DungeonActorDeathClaim death,
        IReadOnlyDictionary<CharacterId, byte> levels, CancellationToken ct)
    {
        var run = death.Run;
        var guardian = death.ActorState?.Actor ?? throw new InvalidOperationException("Guardian actor was not captured.");
        var day = days.PeriodDay(death.OccurredAt ?? throw new InvalidOperationException("A death must have a timestamp."));
        var key = UsageQuotaKey.AncientGate(day);
        var attempted = ImmutableArray.CreateBuilder<CharacterId>();
        var result = new List<RolledDrop>();
        foreach (var member in run.Participants.OrderBy(member => member.Slot))
        {
            if (!levels.TryGetValue(member.CharacterId, out var level)
                || await quotas.ReadAsync(member.CharacterId, key, ct).ConfigureAwait(false) is not null)
                continue;
            attempted.Add(member.CharacterId);
            // The PVF trial count is one per player. Use the participant's seat to isolate
            // rolls while preserving the same distribution from the single-player PVF row.
            var context = new MonsterDropContext(run.RunId, run.Layout.DungeonId, run.Layout.Seed, death.Actor.Cell,
                run.CurrentRoomMapId, run.Difficulty, death.Actor.Sequence, run.Layout.LevelOf(guardian.Level),
                guardian.ActorType, member.CharacterId, [new(member.AccountId, member.CharacterId)], DropDrawMultipliers.Default);
            var request = new MonsterDropRequest(guardian.Code, context)
            {
                Draw = new(DropDrawEntry.IndependentMonster, member.Slot),
            };
            foreach (var drop in independentDrops.Draw(request, level, growthBonusPercent: 0))
                result.Add(drop with { OwnerCharacterId = member.CharacterId });
        }
        if (attempted.Count > 0)
            await events.DirectAsync(new AncientGateEquipmentAttemptRecorded(day, attempted.ToImmutable()), ct).ConfigureAwait(false);
        return result;
    }
}
