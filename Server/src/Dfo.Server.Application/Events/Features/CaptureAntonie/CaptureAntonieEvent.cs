using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Application.Events;

internal sealed class CaptureAntonieEvent(CaptureAntonieRuleService rules) : IManagedEventDeclaration, IManagedEventDynamicSurface
{
    // This ID is for server administration. The A21 HUD has its own start and result notifications.
    internal const int EventId = 10500;

    public static ManagedEventDefinition Definition { get; } = new(EventId, "capture-antonie",
        new(0, "permanent", false, "抓住安图妮", "抓住安图妮", "在推荐地下城寻找指定颜色的安图妮。", "", "",
            null, null), SupportsNewSeason: false)
    {
        TownNpcsAwaitConfiguration = true,
    };

    public async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        await rules.ResolveEggJarAsync(townId, areaId, ct).ConfigureAwait(false) is { } jar ? [jar] : [];
}
