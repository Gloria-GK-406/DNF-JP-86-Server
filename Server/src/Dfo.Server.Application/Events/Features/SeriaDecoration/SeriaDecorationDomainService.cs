using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Configuration;
using Dfo.Server.Abstractions.Content;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Events;

internal sealed class SeriaDecorationDomainService(ManagedEventConfigurationDomainService configurations,
    ISeriaDecorationPersistence store, IDailyResetRuleService daily, TimeProvider clock,
    ISelectedSessionDomainService sessions, ITownAreaDomainService areas, ICharacterItemUseDomainService itemUse,
    IBusinessInventorySlotDomainService slots, IItemPlacementRuleService placements,
    IMaterialConsumptionDomainService materials, IItemDeliveryDomainService delivery,
    IMailboxDomainService mailbox, SeriaDecorationOptions options) : ISeriaDecorationDomainService
{
    private const int MaterialId = SeriaDecorationEvent.MaterialId;
    private const int MaxStage = SeriaDecorationEvent.MaxStage;
    private static ManagedEventDefinition Definition => SeriaDecorationEvent.Definition;

    public async ValueTask<int?> ProjectionAsync(CharacterId character, DateTimeOffset now, CancellationToken ct)
    {
        var configuration = await configurations.ReadAsync(Definition, ct).ConfigureAwait(false);
        if (configuration.Revision == 0) return null;
        if (!await AcceptsDecorationsAsync(configuration, now, ct).ConfigureAwait(false)) return 0;
        return (await ProgressAsync(character, configuration, ct).ConfigureAwait(false)).Stage;
    }

    public async ValueTask<SeriaDecorationResult> ViewAsync(SelectedSessionIdentity session, CancellationToken ct)
    {
        var scope = await OpenInRoomAsync(session, clock.GetUtcNow(), ct).ConfigureAwait(false);
        if (scope.Configuration is not { } configuration) return new(scope.Refusal);
        var progress = await ProgressAsync(session.CharacterId, configuration, ct).ConfigureAwait(false);
        return new(SeriaDecorationOutcome.Viewed, progress.Stage);
    }

    public async ValueTask<SeriaDecorationResult> ClaimAsync(SelectedSessionIdentity session, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var scope = await OpenInRoomAsync(session, now, ct).ConfigureAwait(false);
        if (scope.Configuration is not { } configuration) return new(scope.Refusal);
        var progress = await ProgressAsync(session.CharacterId, configuration, ct).ConfigureAwait(false);
        if (progress.Issued == MaxStage) return new(SeriaDecorationOutcome.AllMaterialsIssued, progress.Stage);

        var day = daily.PeriodStart(now).ToUnixTimeSeconds();
        if (progress.LastGrantDay == day) return new(SeriaDecorationOutcome.AlreadyClaimed, progress.Stage);
        var count = Math.Min(options.DailyMaterials, MaxStage - progress.Issued);
        await delivery.DeliverAsync(session.AccountId, session.CharacterId, [new(MaterialId, count)],
            "赛丽亚房间装饰材料", ct, ItemDeliveryMode.MailOnly,
            new(configuration.EndsAt, $"seria-decoration:{configuration.SeasonId}:material:{day}")).ConfigureAwait(false);
        await store.SaveAsync(session.CharacterId, configuration.SeasonId,
            progress with { Issued = progress.Issued + count, LastGrantDay = day }, ct).ConfigureAwait(false);
        return new(SeriaDecorationOutcome.Mailed, progress.Stage, MaterialCount: count);
    }

    public async ValueTask<SeriaDecorationResult> DecorateAsync(SelectedSessionIdentity session, BusinessSlot? slot,
        int? expectedStage, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var scope = await OpenInRoomAsync(session, now, ct).ConfigureAwait(false);
        if (scope.Configuration is not { } configuration) return new(scope.Refusal);
        var progress = await ProgressAsync(session.CharacterId, configuration, ct).ConfigureAwait(false);
        if (progress.Stage == MaxStage) return new(SeriaDecorationOutcome.Complete, progress.Stage);
        if (expectedStage is { } expected && expected != progress.Stage) return new(SeriaDecorationOutcome.StaleStage, progress.Stage);
        if (progress.Stage >= progress.Issued) return new(SeriaDecorationOutcome.MissingMaterial, progress.Stage);

        slot ??= await FindMaterialSlotAsync(session.CharacterId, now, ct).ConfigureAwait(false);
        if (slot is not { Space: BusinessInventorySpace.Consumable or BusinessInventorySpace.Material or BusinessInventorySpace.QuickSlot } source
            || slots.Find(session.CharacterId, source) is not { } bound
            || !bound.Container.StorageId.TryGetCharacterOwner(out var owner, out _) || owner != session.CharacterId
            || await bound.Container.GetAsync(source.Index, ct).ConfigureAwait(false) is not { } item
            || !IsMaterial(item, now))
            return new(SeriaDecorationOutcome.MissingMaterial, progress.Stage);

        var debit = await materials.ConsumeAsync(session, [new(source, MaterialId, 1)], ct).ConfigureAwait(false);
        if (!debit.Success) return new(SeriaDecorationOutcome.MissingMaterial, progress.Stage);
        var stage = progress.Stage + 1;
        await store.SaveAsync(session.CharacterId, configuration.SeasonId, progress with { Stage = stage }, ct).ConfigureAwait(false);
        var gold = stage == MaxStage ? options.RewardGold : 0;
        if (gold > 0)
        {
            var reward = MailBuilder.FromSystem(session.CharacterId)
                .WithText("赛丽亚房间装饰完成", "九个阶段已完成，请领取奖励。")
                .WithDeliveryKey($"seria-decoration:{configuration.SeasonId}:completion")
                .ExpiresAt(now.AddDays(30)).AddGold(gold).Build();
            await mailbox.SendAsync(reward, ct).ConfigureAwait(false);
        }
        return new(SeriaDecorationOutcome.Decorated, stage, debit.Debits.Single(), RewardGold: gold);
    }

    private async ValueTask<BusinessSlot?> FindMaterialSlotAsync(CharacterId character, DateTimeOffset now, CancellationToken ct)
    {
        var placement = await placements.PlacementForAsync(MaterialId, ct).ConfigureAwait(false);
        if (placement is null) return null;
        foreach (var space in new[] { placement.Destination.Space, BusinessInventorySpace.QuickSlot })
        {
            var bound = slots.Find(character, new(space, 0));
            if (bound is null) continue;
            var items = await bound.Container.GetAllAsync(ct).ConfigureAwait(false);
            var item = items.FirstOrDefault(item => IsMaterial(item, now));
            if (item is not null) return new(space, item.SlotIndex);
        }
        return null;
    }

    private static bool IsMaterial(ItemReference item, DateTimeOffset now) =>
        item is { ItemId: MaterialId, IsPile: true, Count: > 0 } && !item.Snapshot.IsMirror
        && !item.Snapshot.Lifetime.IsExpired(now) && item.Snapshot.EquipmentLockId == 0;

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
