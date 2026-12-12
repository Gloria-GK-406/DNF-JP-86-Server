using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>The box joins right after the monster's own drops, ahead of independent and world-table drops.</summary>
internal sealed class LuckyBalloonWorldDrop(ILuckyBalloonDomainService balloons) : IWorldDropContribution
{
    public WorldDropPosition Position => WorldDropPosition.AfterMonsterDrops;

    public async ValueTask<IReadOnlyList<RolledDrop>> DrawAsync(MonsterDropRequest request, CancellationToken ct) =>
        await balloons.DrawBoxAsync(request.Context, ct).ConfigureAwait(false) is { } box ? [box] : [];
}
