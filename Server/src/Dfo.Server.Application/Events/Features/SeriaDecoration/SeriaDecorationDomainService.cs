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
    IBusinessInventorySlotDomainService slots, IItemPlacementRuleService placements,
    IMaterialConsumptionDomainService materials, IItemDeliveryDomainService delivery) : ISeriaDecorationDomainService
{
    private const int MaterialId = SeriaDecorationEvent.MaterialId;
    private const int MaxStage = SeriaDecorationEvent.MaxStage;
    private static ManagedEventDefinition Definition => SeriaDecorationEvent.Definition;

    public async ValueTask<int?> ProjectionAsync(CharacterId character, byte town, byte area, DateTimeOffset now, CancellationToken ct)
    {
        var configuration = await configurations.ReadAsync(Definition, ct).ConfigureAwait(false);
        if (configuration.Revision == 0 || !await rooms.IsSeriaRoomAsync(town, area, ct).ConfigureAwait(false)) return null;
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

    public async ValueTask IssueLoginMaterialAsync(SelectedSessionIdentity session, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (!sessions.IsInWorld(session)) return;
        var configuration = await configurations.ReadAsync(Definition, ct).ConfigureAwait(false);
        if (!await AcceptsDecorationsAsync(configuration, now, ct).ConfigureAwait(false)) return;
        var progress = await ProgressAsync(session.CharacterId, configuration, ct).ConfigureAwait(false);

        var day = daily.PeriodStart(now).ToUnixTimeSeconds();
        if (progress.LastGrantDay >= day) return;
        var receipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId, [new(MaterialId, 1)],
            "赛丽亚房间装饰材料", ct,
            new(configuration.EndsAt, $"seria-decoration:{configuration.SeasonId}:material:{day}")).ConfigureAwait(false);
        if (receipt.MailedCount != 1 || receipt.MailIds.Count != 1)
            throw new InvalidOperationException("Decoration materials were not mailed in full.");
        await store.SaveAsync(session.CharacterId, configuration.SeasonId,
            progress with { Issued = Math.Min(MaxStage, progress.Issued + 1), LastGrantDay = day }, ct).ConfigureAwait(false);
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

        var deadline = configuration.EndsAt!.Value.ToUnixTimeSeconds();
        slot ??= await FindMaterialSlotAsync(session.CharacterId, deadline, ct).ConfigureAwait(false);
        if (slot is not { Space: BusinessInventorySpace.Consumable or BusinessInventorySpace.Material or BusinessInventorySpace.QuickSlot } source
            || slots.Find(session.CharacterId, source) is not { } bound
            || !bound.Container.StorageId.TryGetCharacterOwner(out var owner, out _) || owner != session.CharacterId
            || await bound.Container.GetAsync(source.Index, ct).ConfigureAwait(false) is not { } item
            || !IsMaterial(item, deadline))
            return new(SeriaDecorationOutcome.MissingMaterial, progress.Stage);

        var stage = progress.Stage + 1;
        (int Limited, int Permanent) reward = default;
        if (stage == MaxStage
            && (await characters.Get(session.CharacterId).IdentityAsync(ct).ConfigureAwait(false) is not { } identity
                || !SeriaDecorationRewards.ByFamily.TryGetValue(CharacterJobFamilies.Resolve(identity.Job), out reward)))
            return new(SeriaDecorationOutcome.RewardUnavailable, progress.Stage);

        var debit = await materials.ConsumeAsync(session, [new(source, MaterialId, 1)], ct).ConfigureAwait(false);
        if (!debit.Success) return new(SeriaDecorationOutcome.MissingMaterial, progress.Stage);
        await store.SaveAsync(session.CharacterId, configuration.SeasonId, progress with { Stage = stage }, ct).ConfigureAwait(false);
        if (stage == MaxStage)
        {
            var receipt = await delivery.GrantByMailAsync(session.AccountId, session.CharacterId,
                [new(reward.Limited, 1), new(reward.Permanent, 1)], "赛丽亚房间装饰完成", ct,
                new(MailDeliveryKey: $"seria-decoration:{configuration.SeasonId}:completion")
                {
                    MailBody = "九个阶段已完成，请领取限时和永久蛋糕帽。",
                    MailExpiresAt = now.AddDays(30),
                }).ConfigureAwait(false);
            if (receipt.MailedCount != 2 || receipt.MailIds.Count != 1)
                throw new InvalidOperationException("Both decoration completion rewards must be mailed together.");
        }
        return new(SeriaDecorationOutcome.Decorated, stage, debit.Debits.Single(), RewardMailed: stage == MaxStage);
    }

    private async ValueTask<BusinessSlot?> FindMaterialSlotAsync(CharacterId character, long deadline, CancellationToken ct)
    {
        var placement = await placements.PlacementForAsync(MaterialId, ct).ConfigureAwait(false);
        if (placement is null) return null;
        foreach (var space in new[] { placement.Destination.Space, BusinessInventorySpace.QuickSlot })
        {
            var bound = slots.Find(character, new(space, 0));
            if (bound is null) continue;
            var items = await bound.Container.GetAllAsync(ct).ConfigureAwait(false);
            var item = items.FirstOrDefault(item => IsMaterial(item, deadline));
            if (item is not null) return new(space, item.SlotIndex);
        }
        return null;
    }

    private static bool IsMaterial(ItemReference item, long deadline) =>
        item is { ItemId: MaterialId, IsPile: true, Count: > 0 } && !item.Snapshot.IsMirror
        && item.Snapshot.Lifetime.Deadline == deadline && item.Snapshot.EquipmentLockId == 0;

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
