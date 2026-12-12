using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class BingoDomainService(IEventPersistence events, IEventPeriodRuleService periods, BingoRuleService rules,
    BingoNativeDomainService native, BingoTownNpcRuleService npcRules, ITownAreaDomainService location,
    IEventManagementDomainService management)
    : IBingoDomainService
{
    private static int EventId => BingoEvent.Definition.EventId;

    public async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npcId, DateTimeOffset at,
        CancellationToken ct)
    {
        if (!npcRules.IsGuide(npcId)) return true;
        if (location.Find(player.CharacterId) is not { } member || member.Session != player)
            return false;
        var eventOpen = await management.IsOpenAsync<BingoEvent>(at, ct).ConfigureAwait(false);
        return await npcRules.AllowsShopAsync(member.Area.TownId, member.Area.AreaId, eventOpen, ct).ConfigureAwait(false);
    }

    public async ValueTask RecordClearAsync(DungeonClearSettled clear, CancellationToken ct)
    {
        if (!rules.IsEligibleClear(clear)) return;
        var (account, at) = (clear.Account, clear.SettledAt);
        await events.AcquireWriteAsync(ct);
        var configuration = await events.ConfigurationAsync(EventId, ct);
        if (configuration is null || !periods.IsActive(configuration, at)
            || !await rules.IsRecommendedAsync(clear.DungeonId, clear.SettlementLevel, ct)
            || !await events.TryRecordConsumedRunAsync(EventId, configuration.SeasonId, account, clear.RunId.Value, ct))
            return;
        await native.RecordClearAsync(account, configuration, at, ct).ConfigureAwait(false);
    }
}
