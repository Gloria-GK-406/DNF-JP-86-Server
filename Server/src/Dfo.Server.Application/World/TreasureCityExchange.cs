using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

internal sealed class TreasureCityEvent(TreasureCityRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck, IManagedEventDynamicSurface
{
    public static ManagedEventDefinition Definition { get; } = new(10532, "treasure-city-exchange",
        new(0, "initial", false, "壕罐的财宝之城", "财宝之城",
            "单人携邀请函从暗黑城山麓进入财宝之城。击败首领获得神秘袋子，可在暗黑城活动广场向壕罐兑换。",
            "", "", null, null),
        SupportsNewSeason: false);

    public async ValueTask<IReadOnlyList<TownNpcPlacement>> ReadTownNpcsAsync(byte townId, byte areaId, CancellationToken ct) =>
        await rules.ReadExchangePlacementAsync(townId, areaId, ct).ConfigureAwait(false) is { } exchange ? [exchange] : [];

    public EventInfo[] ProjectInfo(EventConfiguration configuration) => [Definition.DetailedInfo(configuration, "")];

    public ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration configuration,
        bool prepareState, CancellationToken ct) => ValueTask.FromResult(
            new ManagedEventAvailability(rules.Enabled ? null : "此服务端未启用财宝之城。"));
}

internal sealed class TreasureCityExchange(IEventManagementDomainService events,
    IOnlineCharacterRuntimeDomainService onlineCharacters)
{
    internal async ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity session, int npcId, int? shopId,
        DateTimeOffset now, CancellationToken ct) => !TreasureCityRuleService.UsesExchangeShop(npcId, shopId)
        || (TreasureCityRuleService.MatchesExchangeShop(npcId, shopId)
            && onlineCharacters.StandingOf(session)?.Position is { } position
            && TreasureCityRuleService.IsExchangeArea(position.TownId, position.AreaId)
            && await events.IsOpenAsync<TreasureCityEvent>(now, ct).ConfigureAwait(false));
}
