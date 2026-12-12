using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Characters;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class SeriaDecorationDomainService(ManagedEventConfigurationDomainService configurations,
    ISeriaDecorationPersistence store, IDailyResetRuleService daily, TimeProvider clock,
    ISelectedSessionDomainService sessions, ITownAreaDomainService areas, ICharacterItemUseDomainService itemUse,
    IEntryPlacementRuleService rooms, ICharacterDomainService characters,
    IBusinessInventorySlotDomainService slots, SeriaDecorationRuleService rules,
    IMaterialConsumptionDomainService materials, IItemDeliveryDomainService delivery) : ISeriaDecorationDomainService
{
    private static ManagedEventDefinition Definition => SeriaDecorationEvent.Definition;

    public async ValueTask<int?> ProjectionAsync(CharacterId character, byte town, byte area, DateTimeOffset now, CancellationToken ct)
    {
        var configuration = await configurations.ReadAsync(Definition, ct).ConfigureAwait(false);
        if (configuration.Revision == 0 || !await rooms.IsSeriaRoomAsync(town, area, ct).ConfigureAwait(false)) return null;
        if (!await AcceptsDecorationsAsync(configuration, now, ct).ConfigureAwait(false)) return 0;
        return (await ProgressAsync(character, configuration, ct).ConfigureAwait(false)).Stage;
    }

    public async ValueTask IssueLoginMaterialAsync(SelectedSessionIdentity session, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (!sessions.IsInWorld(session)) return;
        var configuration = await configurations.ReadAsync(Definition, ct).ConfigureAwait(false);
        if (!await AcceptsDecorationsAsync(configuration, now, ct).ConfigureAwait(false)) return;
        var progress = await ProgressAsync(session.CharacterId, configuration, ct).ConfigureAwait(false);

        var day = daily.PeriodStart(now).ToUnixTimeSeconds();
        if (rules.PlanDailyGrant(progress, day) is not { } grant) return;
        var receipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [grant.Item],
            "赛丽亚房间装饰材料", ct,
            new(configuration.EndsAt, $"seria-decoration:{configuration.SeasonId}:material:{day}")).ConfigureAwait(false);
        if (receipt.MailedCount != grant.Item.Count || receipt.MailIds.Count != 1)
            throw new InvalidOperationException("Decoration materials were not mailed in full.");
        await store.SaveAsync(session.CharacterId, configuration.SeasonId, grant.Progress, ct).ConfigureAwait(false);
    }

    public async ValueTask<SeriaDecorationResult> DecorateAsync(SelectedSessionIdentity session, BusinessSlot slot,
        CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var scope = await OpenInRoomAsync(session, now, ct).ConfigureAwait(false);
        if (scope.Configuration is not { } configuration) return new(scope.Refusal);
        var progress = await ProgressAsync(session.CharacterId, configuration, ct).ConfigureAwait(false);
        var (step, refusal) = rules.PlanStep(progress);
        if (step is null) return refusal!;

        var deadline = configuration.EndsAt!.Value.ToUnixTimeSeconds();
        if (slot is not { Space: BusinessInventorySpace.Consumable or BusinessInventorySpace.Material or BusinessInventorySpace.QuickSlot } source
            || slots.Find(session.CharacterId, source) is not { } bound
            || !bound.Container.StorageId.TryGetCharacterOwner(out var owner, out _) || owner != session.CharacterId
            || await bound.Container.GetAsync(source.Index, ct).ConfigureAwait(false) is not { } item
            || !rules.IsMaterial(item, deadline))
            return new(SeriaDecorationOutcome.MissingMaterial, progress.Stage);

        SeriaDecorationRewardMail? reward = null;
        if (step.Completes)
        {
            var identity = await characters.Get(session.CharacterId).IdentityAsync(ct).ConfigureAwait(false);
            reward = rules.PlanReward(identity?.Job, now);
            if (reward is null) return new(SeriaDecorationOutcome.RewardUnavailable, progress.Stage);
        }

        var debit = await materials.ConsumeAsync(session, [rules.MaterialCost(source)], ct).ConfigureAwait(false);
        if (!debit.Success) return new(SeriaDecorationOutcome.MissingMaterial, progress.Stage);
        await store.SaveAsync(session.CharacterId, configuration.SeasonId, progress with { Stage = step.Stage }, ct).ConfigureAwait(false);
        if (reward is not null)
        {
            var receipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId,
                reward.Items, "赛丽亚房间装饰完成", ct,
                new(MailDeliveryKey: $"seria-decoration:{configuration.SeasonId}:completion")
                {
                    MailBody = "九个阶段已完成，请领取限时和永久蛋糕帽。",
                    MailExpiresAt = reward.ExpiresAt,
                }).ConfigureAwait(false);
            if (receipt.MailedCount != reward.Items.Sum(item => item.Count) || receipt.MailIds.Count != 1)
                throw new InvalidOperationException("Both decoration completion rewards must be mailed together.");
        }
        return new(SeriaDecorationOutcome.Decorated, step.Stage, debit.Debits.Single());
    }

    private async ValueTask<(EventConfiguration? Configuration, SeriaDecorationOutcome Refusal)> OpenInRoomAsync(
        SelectedSessionIdentity session, DateTimeOffset now, CancellationToken ct)
    {
        var configuration = await configurations.ReadAsync(Definition, ct).ConfigureAwait(false);
        if (!await AcceptsDecorationsAsync(configuration, now, ct).ConfigureAwait(false)) return (null, SeriaDecorationOutcome.Closed);
        if (!sessions.IsInWorld(session) || areas.Find(session.CharacterId)?.Session != session
            || await itemUse.PlaceAsync(session.CharacterId, ct).ConfigureAwait(false) != ItemUsePlace.SeriaRoom)
            return (null, SeriaDecorationOutcome.WrongRoom);
        return (configuration, default);
    }

    private ValueTask<bool> AcceptsDecorationsAsync(EventConfiguration configuration, DateTimeOffset now, CancellationToken ct) =>
        configurations.IsOpenAsync(configurations.Find(Definition.EventId)!, configuration, now, ct);

    private async ValueTask<SeriaDecorationProgress> ProgressAsync(CharacterId character, EventConfiguration configuration, CancellationToken ct) =>
        await store.ReadAsync(character, configuration.SeasonId, ct).ConfigureAwait(false) ?? new();
}
