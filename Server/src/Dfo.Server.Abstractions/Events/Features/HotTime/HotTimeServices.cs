using System.Collections.Immutable;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Events.Features.HotTime;

public sealed record HotTimeProgress(string Season, DateOnly Day, int Consumed, bool HasAttributeProgress);

public interface IHotTimeProgressStore
{
    ValueTask<HotTimeProgress?> ReadAsync(CharacterId character, CancellationToken ct);
    ValueTask SaveAsync(CharacterId character, HotTimeProgress progress, CancellationToken ct);
}

public interface IHotTimeNativeContentSource
{
    bool Matches(IReadOnlyList<int> thresholds, IReadOnlyList<int> experiencePercents, int limit);
}

public readonly record struct HotTimePlayerState(int Stage, int ExperiencePercent, int AttributeStage, bool HasAttributeProgress);

public readonly record struct HotTimeBuffState(int ActiveBuffId, ImmutableArray<int> RemovedBuffIds);

public interface IHotTimePlayerDomainService
{
    ValueTask<HotTimePlayerState> ReadAsync(CharacterId character, DateTimeOffset at, CancellationToken ct);
    ValueTask<HotTimeBuffState> ReadBuffAsync(SelectedSessionIdentity session, DateTimeOffset at, CancellationToken ct,
        bool returningToTown = false);
}
