using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.World;

internal sealed class CaptureObjectMissionDomainService(IEnumerable<ICaptureObjectMissionSource> sources)
    : ICaptureObjectMissionDomainService
{
    private readonly ICaptureObjectMissionSource? source = sources.ToArray() switch
    {
        [] => null,
        [var only] => only,
        _ => throw new InvalidOperationException("The client configures one capture-object mission; register at most one source."),
    };

    public async ValueTask<DungeonLayout> PrepareAsync(DungeonLayout layout, IReadOnlyList<DungeonRunParticipant> participants,
        DateTimeOffset startedAt, CancellationToken ct) =>
        source is not null && await source.PlanAsync(layout, participants, startedAt, ct).ConfigureAwait(false) is { } plan
            ? layout with { CaptureMission = plan }
            : layout;

    public async ValueTask<CaptureObjectMissionResult?> SettleAsync(DungeonRunState run, CharacterId recipient, DateTimeOffset now,
        CancellationToken ct)
    {
        if (source is null || run.Layout.CaptureMission is not { } plan || run.ClearedAt is not { } clearedAt
            || !run.ClearParticipants.Any(member => member.CharacterId == recipient))
            return null;

        var captured = run.Kills.Any(kill => kill.IsCaptureMissionTarget && kill.Actor.Cell == plan.Cell);
        var succeeded = captured && (plan.Deadline is null || clearedAt <= plan.Deadline.Value);
        if (succeeded)
            await source.RewardAsync(run, plan, recipient, now, ct).ConfigureAwait(false);
        return new(captured, succeeded, plan.RewardRow);
    }
}
