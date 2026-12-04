using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.World;
using Dfo.Server.Protocol.Game.DungeonClear;
using Dfo.Server.Protocol.Game.Dungeons;

namespace Dfo.Server.Protocol.Game.DungeonEntry;

internal sealed record ScanMoroLaboratoryDefenses : ICommand<IReadOnlyList<MoroLaboratoryDefenseDeadline>>;
internal sealed record FinishMoroLaboratoryDefense(MoroLaboratoryDefenseDeadline Deadline) : ICommand<bool>;

internal sealed class MoroLaboratoryDefenseCommands(IDungeonRunTimerDomainService runs, DungeonRunDeliveryRegistry registry,
    ISelectedSessionDomainService sessions, IOnlineUserQueryDomainService users, ICommandWorkUnits units,
    IMoroLaboratoryDefenseDomainService defenses, IGameCommandOutbox outbox)
    : ICommandHandler<ScanMoroLaboratoryDefenses, IReadOnlyList<MoroLaboratoryDefenseDeadline>>,
        ICommandHandler<FinishMoroLaboratoryDefense, bool>
{
    public ValueTask<IReadOnlyList<MoroLaboratoryDefenseDeadline>> HandleAsync(CommandExecutionContext context,
        ScanMoroLaboratoryDefenses command, CancellationToken ct) => ValueTask.FromResult(defenses.PendingDefenses());

    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, FinishMoroLaboratoryDefense command, CancellationToken ct)
    {
        var deadline = command.Deadline;
        var run = runs.Find(deadline.RunId);
        if (run?.Layout.Mode is not DungeonRunMode.MoroLaboratory || run.RoomVersion != deadline.RoomVersion)
            return false;

        var recipients = registry.Find(deadline.RunId).Where(session => sessions.IsInWorld(session)
            && run.ReadyParticipants.Contains(session.CharacterId)).ToArray();
        var result = await units.WriteAsync(context, new("moro-laboratory.defense",
            recipients.Select(session => GameParticipantCapture.Capture(users, session)).ToArray()),
            (_, token) => defenses.FinishAsync(deadline, recipients, token), ct).ConfigureAwait(false);

        if (result.Won is not { } victory) return false;
        foreach (var session in recipients)
        {
            if (!sessions.IsInWorld(session) || runs.Find(session.CharacterId)?.RunId != deadline.RunId) continue;
            await outbox.RegisterSessionNotiAsync(session, new GameServerNoticeMessage(victory
                ? $"疫苗实验塔防守成功，{result.RewardFragments} 个实验体碎片已寄出。"
                : "疫苗实验塔防守失败。"), ct).ConfigureAwait(false);
            if (victory)
                await outbox.RegisterSessionNotiAsync(session, new EnableClearDungeonNotification(), ct).ConfigureAwait(false);
        }
        return true;
    }
}

internal sealed class MoroLaboratoryDeadlineSource(TimeProvider clock) : DungeonDeadlineSource
{
    public override DungeonDeadlineKind Kind => DungeonDeadlineKind.MoroLaboratory;

    public override async ValueTask<DateTimeOffset?> RunAsync(DungeonDeadlineRound round, CancellationToken ct)
    {
        var pending = await round.SubmitAsync(new ScanMoroLaboratoryDefenses(), ct).ConfigureAwait(false);
        var now = clock.GetUtcNow();
        foreach (var defense in pending.Where(defense => defense.At <= now))
            await round.ItemAsync(new FinishMoroLaboratoryDefense(defense), "defense", ct).ConfigureAwait(false);
        var remaining = await round.SubmitAsync(new ScanMoroLaboratoryDefenses(), ct).ConfigureAwait(false);
        var next = remaining.Select(defense => (DateTimeOffset?)defense.At).Min();
        return next <= now ? now.AddSeconds(1) : next;
    }
}
