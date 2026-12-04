using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class MoroLaboratoryDefenseDomainService(DungeonRunStore.TimerService runs,
    IItemDeliveryDomainService delivery, ISelectedSessionDomainService sessions, TimeProvider clock)
    : IMoroLaboratoryDefenseDomainService
{
    public IReadOnlyList<MoroLaboratoryDefenseDeadline> PendingDefenses() => runs.PendingMoroLaboratoryDefenses();

    public async ValueTask<MoroLaboratoryDefenseResult> FinishAsync(MoroLaboratoryDefenseDeadline deadline,
        IReadOnlyList<SelectedSessionIdentity> recipients, CancellationToken ct)
    {
        var run = runs.Find(deadline.RunId);
        if (run?.Layout.Mode is not DungeonRunMode.MoroLaboratory plan
            || recipients.Select(session => session.CharacterId).Distinct().Count() != recipients.Count
            || recipients.Any(session => !sessions.IsInWorld(session)
                || !run.ReadyParticipants.Contains(session.CharacterId)
                || !run.Participants.Any(member => member.CharacterId == session.CharacterId && member.AccountId == session.AccountId)))
            return new(null);

        var won = runs.StageMoroLaboratoryDefense(deadline, clock.GetUtcNow());
        if (won == true)
            foreach (var session in recipients)
                await delivery.DeliverAsync(session.AccountId, session.CharacterId,
                    [new(MoroLaboratory.FragmentItemId, plan.RewardFragments)], "疯狂实验室守塔奖励", ct,
                    ItemDeliveryMode.MailOnly).ConfigureAwait(false);
        return new(won, plan.RewardFragments);
    }
}
