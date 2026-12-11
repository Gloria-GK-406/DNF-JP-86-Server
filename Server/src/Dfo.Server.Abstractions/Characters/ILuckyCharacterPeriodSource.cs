using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Characters;

/// <summary>
/// Which jobs are lucky now. The lucky character mechanism keeps no schedule of its own; exactly one source, registered by
/// the activity that schedules the jobs, answers. A period with revision 0 has never been configured.
/// </summary>
public interface ILuckyCharacterPeriodSource
{
    ValueTask<LuckyCharacterPeriod> ReadAtAsync(DateTimeOffset at, CancellationToken cancellationToken);
}

public interface ILuckyCharacterBurning
{
    bool IsEnabled(CharacterId character, long revision);
    bool TrySet(SelectedSessionIdentity session, long revision, bool enabled);
}

public interface IFatigueBurningDungeonContentSource
{
    IReadOnlySet<int> LoadProhibitedDungeons();
}
