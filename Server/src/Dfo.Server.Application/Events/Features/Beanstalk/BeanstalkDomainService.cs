using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class BeanstalkDomainService(IEventPersistence events, IEventPeriodRuleService periods,
    IBeanstalkPersistence state, ISelectedSessionDomainService sessions,
    IOnlineCharacterRuntimeDomainService online, IEntryPlacementRuleService placement,
    ICharacterActivityAdmission admission, IMaterialConsumptionDomainService materials,
    IItemDeliveryDomainService delivery, BeanstalkRuleService rules, TimeProvider clock) : IBeanstalkDomainService
{
    internal async ValueTask<EventConfiguration?> ActiveAsync(DateTimeOffset at, CancellationToken ct)
    {
        var configuration = await events.ConfigurationAsync(BeanstalkEvent.Definition.EventId, ct).ConfigureAwait(false);
        return configuration is not null && periods.IsActive(configuration, at) ? configuration : null;
    }

    public async ValueTask<int?> ReadStageAsync(CharacterId character, DateTimeOffset at, CancellationToken ct) =>
        await ActiveAsync(at, ct).ConfigureAwait(false) is { } active
            ? await state.ReadStageAsync(active.SeasonId, character, ct).ConfigureAwait(false) : null;

    public async ValueTask<bool> CanUseNpcAsync(SelectedSessionIdentity session, CancellationToken ct) =>
        await InSeriaRoomAsync(session, standing: true, ct).ConfigureAwait(false)
        && await ActiveAsync(clock.GetUtcNow(), ct).ConfigureAwait(false) is not null;

    internal async ValueTask<bool> InSeriaRoomAsync(SelectedSessionIdentity session, bool standing, CancellationToken ct) =>
        sessions.IsInWorld(session)
        && (!standing || online.StandingOf(session) is not null)
        && online.PositionOf(session) is { } position
        && await placement.IsSeriaRoomAsync(position.TownId, position.AreaId, ct).ConfigureAwait(false);

    public async ValueTask<BeanstalkFeedResult?> FeedAsync(SelectedSessionIdentity session, BusinessSlot slot, CancellationToken ct,
        bool fromInventory = false)
    {
        if (!sessions.IsInWorld(session) || online.StandingOf(session) is null
            || admission.Conflict(ActivityAdmission.TownItemAction, session) is not null
            || (!fromInventory && !await InSeriaRoomAsync(session, standing: false, ct).ConfigureAwait(false))
            || await ActiveAsync(clock.GetUtcNow(), ct).ConfigureAwait(false) is not { } active)
            return null;
        var stage = await state.ReadStageAsync(active.SeasonId, session.CharacterId, ct).ConfigureAwait(false);
        if (stage >= BeanstalkRuleService.MatureStage) return null;
        var debit = await materials.ConsumeAsync(session, [new(slot, BeanstalkRuleService.PotionId, 1)], ct).ConfigureAwait(false);
        if (!debit.Success) return null;
        await state.SaveStageAsync(active.SeasonId, session.CharacterId, stage + 1, ct).ConfigureAwait(false);
        return new(stage + 1, debit.Debits.Single());
    }

    public async ValueTask AwardLeavesAsync(AccountId account, CharacterId character, DungeonRunState run, int level,
        DateTimeOffset at, CancellationToken ct)
    {
        if (await ActiveAsync(at, ct).ConfigureAwait(false) is null) return;
        var count = await rules.LeafRewardAsync(run, level, ct).ConfigureAwait(false);
        if (count > 0)
            await delivery.DeliverAsync(account, character, [new(BeanstalkRuleService.LeafId, count)], "魔豆藤叶",
                ct, ItemDeliveryMode.MailOnly, new(null, $"beanstalk-leaves:{run.RunId.Value:N}:{character.Value}")).ConfigureAwait(false);
    }
}
