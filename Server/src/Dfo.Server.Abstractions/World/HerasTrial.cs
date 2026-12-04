using System.Collections.Immutable;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.World;

public sealed record HerasTrialGate(MazeCell Exit, MazeCell Target, int ExperienceBonusPercent);

public sealed record HerasTrapResult(long RoomVersion, HerasTrialGate Gate, bool IsShortRoute);

public sealed record HerasTrialPlan(
    MazeCell MidBossCell,
    ImmutableDictionary<MazeCell, HerasTrialGate> Gates,
    TimeSpan BuffDuration)
{
    public MazeCell? ResolveMove(DungeonRunState run, MazeCell requested)
    {
        if (!run.MayLeaveCurrentRoom || !run.IsCleared) return null;
        var state = run.ModeState as DungeonRunModeState.HerasTrial;
        if (!Gates.TryGetValue(run.CurrentCell, out var gate) || state?.UsedGates.Contains(run.CurrentCell) == true)
            return run.Layout.CanTraverse(run.CurrentCell, requested) ? requested : null;
        if (state?.Pending is not { } pending || pending.RoomVersion != run.RoomVersion
            || (requested != gate.Exit && requested != gate.Target))
            return null;
        return run.Layout.Cells.ContainsKey(gate.Target) ? gate.Target : null;
    }
}

public interface IHerasTrapDomainService
{
    HerasTrapResult? StageActivation(CharacterId character, DungeonRunId run, long roomVersion);
}
