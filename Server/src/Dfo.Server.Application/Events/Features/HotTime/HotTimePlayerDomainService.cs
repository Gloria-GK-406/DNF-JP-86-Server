using Dfo.Server.Abstractions.Benefits;
using Dfo.Server.Abstractions.Channel;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events.Features.HotTime;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Application.World;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dfo.Server.Application.Events.Features.HotTime;

internal sealed class HotTimePlayerDomainService(HotTimeProgressService progress, IChannelEntryDomainService channels,
    IDungeonRunQueryDomainService runs, HotTimeRuleService rules) : IHotTimePlayerDomainService
{
    public ValueTask<HotTimePlayerState> ReadAsync(CharacterId character, DateTimeOffset at, CancellationToken ct) =>
        progress.ReadAsync(character, at, ct);

    public async ValueTask<HotTimeBuffState> ReadBuffAsync(SelectedSessionIdentity session, DateTimeOffset at,
        CancellationToken ct, bool returningToTown = false)
    {
        var state = await progress.ReadAsync(session.CharacterId, at, ct).ConfigureAwait(false);
        if (!state.HasAttributeProgress) return default;
        var channel = await channels.ResolveAsync(session.ListenerPort, ct).ConfigureAwait(false);
        var layout = channel.IsPvp || returningToTown || state.AttributeStage == 0
            ? null : runs.Find(session.CharacterId)?.Layout;
        return rules.AttributeBuffFor(state, channel.IsPvp, returningToTown, layout);
    }
}

internal static class HotTimeRegistration
{
    public static void AddHotTime(this IServiceCollection services)
    {
        services.AddManagedEvent<HotTimeEvent>();
        services.TryAddSingleton<HotTimeRuleService>();
        services.TryAddSingleton<HotTimeProgressService>();
        services.TryAddSingleton<IHotTimePlayerDomainService, HotTimePlayerDomainService>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IFatigueSpendParticipant, HotTimeFatigue>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameplayBenefitSource<DungeonExperienceBenefitContext>, HotTimeExperienceBenefits>());
    }
}
