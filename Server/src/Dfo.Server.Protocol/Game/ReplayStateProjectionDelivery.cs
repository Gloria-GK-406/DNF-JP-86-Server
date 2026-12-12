using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Protocol.Game.TownProjection;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Effects;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.Fatigue;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.MonsterDeath;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game;

/// <summary>Replaces current client state after a committed operation; never repeats the original ACK or reward.</summary>
internal sealed class ReplayStateProjectionDelivery(SelectedSessionSafety safety, IGameCommandOutbox outbox,
    Dfo.Server.Abstractions.Quests.IMirrorAradQuestDomainService mirrorQuests,
    IOnlineCharacterRuntimeDomainService online, ITownAreaDomainService towns,
    ISelectedCharacterCurrentViewDomainService currentViews, TownAreaProjectionDelivery townDelivery,
    ManagedEventReplayFrames eventFrames) : IReplayStateProjectionSink
{
    public async ValueTask ProjectAsync(NetworkConnectionContext originalConnection, SelectedSessionIdentity session,
        GameMessageMetadata? metadata, ReplayStateSnapshot snapshot, Dfo.Server.Abstractions.Networking.ICommandRegistrationAttempt? attempt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(originalConnection);
        var request = snapshot.Request;
        request.Validate();
        var recipient = safety.Capture(session, metadata);
        if (snapshot.Session != session || !ReferenceEquals(recipient.Connection, originalConnection))
            throw new InvalidOperationException("Replay projection requires its exact original connection and snapshot.");
        safety.DemandCurrent(recipient);
        if (snapshot.Quests is { } quests && mirrorQuests is { } mirror)
        {
            var merged = await mirror.MergeAsync(session.CharacterId, new(quests.Carried.Select(x =>
                new Dfo.Server.Abstractions.Quests.CarriedQuest(checked((short)x.Slot), x.QuestId, x.TriggerValue)).ToArray()), ct).ConfigureAwait(false);
            snapshot = snapshot with { Quests = quests with { Carried = merged.Quests.Select(x => new CharacterQuestProgressState(x.Slot, x.QuestId, x.TriggerValue)).ToImmutableArray() } };
        }
        var messages = Create(snapshot, eventFrames);
        safety.DemandCurrent(recipient);
        if (attempt is null) await outbox.RegisterBatchAsync(originalConnection, messages, ct).ConfigureAwait(false);
        else await outbox.RegisterBatchAsync(originalConnection, messages, attempt, ct).ConfigureAwait(false);
        if (request.Needs.HasFlag(ReplayProjectionNeeds.TownLocation))
        {
            // Redraw current location, never the old teleport destination from a receipt.
            var onlineCharacters = online ?? throw new InvalidOperationException("Town replay requires online character runtime.");
            var areas = towns ?? throw new InvalidOperationException("Town replay requires town areas.");
            var views = currentViews ?? throw new InvalidOperationException("Town replay requires current views.");
            var member = areas.Find(session.CharacterId);
            var position = onlineCharacters.PositionOf(session);
            var view = await views.TryLoadAsync(session, ct).ConfigureAwait(false);
            safety.DemandCurrent(recipient);
            if (member is not null && member.Session == session && position is not null && view is not null)
                await townDelivery.ProjectTransferAsync(session.ConnectionId,
                    session, view, member, ct, activityArrivalAt: snapshot.At).ConfigureAwait(false);
            foreach (var area in request.TouchedTownAreas)
                if (area != member?.Area && areas.Find(area) is { } townSnapshot)
                    await townDelivery.PublishRosterAsync(townSnapshot, ct).ConfigureAwait(false);
        }
    }

    internal static ImmutableArray<IGameServerMessage> Create(ReplayStateSnapshot state, ManagedEventReplayFrames? eventFrames = null)
    {
        state.Request.Validate();
        var needs = state.Request.Needs;
        var messages = ImmutableArray.CreateBuilder<IGameServerMessage>();
        // Exact-connection replay: close an initialized compound UI without replaying deductions/rewards.
        // Its temporary material restoration must precede the authoritative current inventory below.
        if (needs.HasFlag(ReplayProjectionNeeds.AvatarCompound))
            messages.Add(new Dfo.Server.Protocol.Game.AvatarCompound.AvatarCompoundResponse(null, Recovery: true));
        if (needs.HasFlag(ReplayProjectionNeeds.AvatarCompoundPlus))
            messages.Add(new Dfo.Server.Protocol.Game.AvatarCompound.AvatarCompoundPlusResponse(null));
        if (needs.HasFlag(ReplayProjectionNeeds.ItemUsage))
        {
            messages.AddRange(ItemUsageCountMessage.FullSnapshot(state.ItemUsage));
            messages.AddRange(ItemUsageCooldownProjection.Snapshot(state.ItemUsage, state.At));
        }
        var inventory = state.Inventory?.Character();
        var account = state.Inventory?.Account();
        if (needs.HasFlag(ReplayProjectionNeeds.Inventory))
        {
            if (inventory is null || account is null) throw Missing("Inventory");
            // A21 draws native tower slots inside Main; the backed-up ordinary quick slots stay hidden until exit.
            if (inventory.Containers.SingleOrDefault(x => x.ContainerType == InventoryContainerType.QuickSlot) is { } tower)
                inventory = inventory with { Containers = inventory.Containers.Select(container =>
                    container.ContainerType == InventoryContainerType.Main
                        ? container with { Items = [.. container.Items.Where(item => item.SlotIndex is < 3 or > 8), .. tower.Items] }
                        : container).ToArray() };
            InventoryContainerType[] order = [InventoryContainerType.Main, InventoryContainerType.Avatar,
                InventoryContainerType.PersonalCargo, InventoryContainerType.Equipment, InventoryContainerType.Pet,
                InventoryContainerType.AccountCargo];
            foreach (var type in order)
            {
                var container = type == InventoryContainerType.AccountCargo ? account.Cargo.Container
                    : inventory.Containers.SingleOrDefault(x => x.ContainerType == type) ?? throw Missing($"Inventory.{type}");
                messages.Add(new InventorySnapshotMessage(container, inventory.VirtualResources, account.VirtualResources,
                    account.Cargo.SelectionKey, account.Cargo.Value32, state.At));
            }
            if (state.Request.TouchedSlots.Any(slot => A21InventoryLayout.ToGameSlot(slot).Space == InventoryContainerType.GuildMedal))
            {
                var medals = inventory.Containers.SingleOrDefault(x => x.ContainerType == InventoryContainerType.GuildMedal)
                    ?? throw Missing("Inventory.GuildMedal");
                messages.Add(new InventorySnapshotMessage(medals, inventory.VirtualResources, account.VirtualResources,
                    account.Cargo.SelectionKey, account.Cargo.Value32, state.At));
            }
            foreach (var slot in state.Request.TouchedSlots.Distinct())
            {
                var physical = A21InventoryLayout.ToGameSlot(slot);
                // A receipt from a finished tower run must not clear the restored ordinary quick slots.
                if (physical.Space == InventoryContainerType.QuickSlot
                    && inventory.Containers.All(x => x.ContainerType != InventoryContainerType.QuickSlot)) continue;
                var container = physical.Space == InventoryContainerType.AccountCargo ? account.Cargo.Container
                    : inventory.Containers.Single(x => x.ContainerType == physical.Space);
                if (slot.Space == BusinessInventorySpace.SharedMaterial
                    ? account.VirtualResources.All(x => x.SlotIndex != physical.Index || x.Value <= 0)
                    : container.Items.All(x => x.SlotIndex != physical.Index))
                    messages.Add(GameInventoryDelivery.ClearedSlotNotification(physical.Space, physical.Index, state.At));
            }
        }
        var pets = state.Pets.Select(x => x.ToState()).ToImmutableArray();
        if (needs.HasFlag(ReplayProjectionNeeds.Pets)) messages.Add(new CreatureListMessage(pets));
        var skills = state.Skills?.ToState();
        if (needs.HasFlag(ReplayProjectionNeeds.Skills))
        {
            if (skills is null) throw Missing("Skills");
            if (skills.Pages.Any(x => x.PageIndex is < 0 or > 1)
                || skills.Pages.GroupBy(x => x.PageIndex).Any(x => x.Count() > 1))
                throw new InvalidDataException("Replay skills must fit the A21 two-page projection.");
            messages.Add(new SkillStateMessage(skills));
        }
        if (needs.HasFlag(ReplayProjectionNeeds.Quests))
        {
            var quests = state.Quests ?? throw Missing("Quests");
            messages.Add(new AcceptedQuestProgressMessage(quests.Carried.Select(x =>
                new AcceptedQuestProgressState(checked((ushort)x.QuestId), unchecked((uint)x.TriggerValue))).ToImmutableArray()));
            messages.Add(new QuestVisibilityMessage(quests.Visibility.ToArray()));
            messages.Add(new AvailableQuestListMessage((state.Progress ?? throw Missing("Progress")).Level, new(quests.Offers)));
        }
        if (needs.HasFlag(ReplayProjectionNeeds.Experience))
        {
            var progress = state.Progress ?? throw Missing("Progress");
            messages.Add(new ExperienceNotification(progress.Level, progress.Experience,
                state.Points ?? throw Missing("Points"), state.Honor, ExperienceBonusLines.None,
                GrowthCapsuleExperience: state.GrowthCapsuleExperience));
        }
        if (needs.HasFlag(ReplayProjectionNeeds.HerasQuota))
        {
            var heras = state.HerasQuota ?? throw Missing("Heras quota");
            messages.Add(new DungeonRemainingEntriesMessage(heras.DungeonId, checked((byte)heras.Remaining)));
        }
        if (needs.HasFlag(ReplayProjectionNeeds.DimensionQuota))
            messages.Add(new DimensionDungeonQuotaMessage(state.DimensionQuota ?? throw Missing("Dimension quota")));
        if (needs.HasFlag(ReplayProjectionNeeds.Fatigue))
            messages.Add(new FatigueNotification(state.Fatigue ?? throw Missing("Fatigue")));
        if (needs.HasFlag(ReplayProjectionNeeds.Premium))
            messages.Add(new PremiumServiceStateMessage(new(state.Premiums), state.PremiumUsage, state.At));
        if (needs.HasFlag(ReplayProjectionNeeds.CharacterAppearance))
        {
            var appearance = state.Appearance ?? throw Missing("Appearance");
            if (inventory is null || skills is null) throw Missing("Appearance inventory/skills");
            var equipment = inventory.Containers.Single(x => x.ContainerType == InventoryContainerType.Equipment).Items;
            messages.AddRange(CharacterUserStateProjection.Compose(appearance.Character(), appearance.Public(), skills, equipment, pets, state.At));
        }
        if (needs.HasFlag(ReplayProjectionNeeds.ManagedEventStates))
            foreach (var eventState in state.EventStates)
                messages.AddRange((eventFrames ?? ManagedEventReplayFrames.None).Compose(eventState));
        if (needs.HasFlag(ReplayProjectionNeeds.EpicBook))
            messages.Add(new EpicBookStateMessage(0, state.EpicPieces.IsDefault ? throw Missing("Epic book") : state.EpicPieces));
        if (needs.HasFlag(ReplayProjectionNeeds.StoryBook))
            messages.Add(new StoryBook.StoryBookInfoMessage(state.StoryBook ?? throw Missing("Story book")));
        if (needs.HasFlag(ReplayProjectionNeeds.CoupleCapsules)) messages.Add(new Dfo.Server.Protocol.Game.MarriageHousing.CapsuleStateMessage(state.Capsules ?? throw Missing("Couple capsules")));
        if (needs.HasFlag(ReplayProjectionNeeds.MarriageLovePoints))
            messages.Add(new WeddingLovePointNotification(state.Session.CharacterId.Value, state.LovePoints ?? throw Missing("Love points")));
        if (needs.HasFlag(ReplayProjectionNeeds.MarriageHousing) || needs.HasFlag(ReplayProjectionNeeds.CharacterAppearance))
        {
            if (state.Housing is { } housing)
            {
                messages.Add(new HousingRoomMessage(housing));
                if (needs.HasFlag(ReplayProjectionNeeds.MarriageHousing)) messages.Add(new HousingStorageMessage(housing));
                messages.Add(new Dfo.Server.Protocol.Game.MarriageProposal.WeddingInfoMessage(state.MarriageInfo));
            }
            else if (needs.HasFlag(ReplayProjectionNeeds.MarriageHousing)) messages.Add(new Dfo.Server.Protocol.Game.MarriageProposal.WeddingInfoMessage(state.MarriageInfo));
        }
        if (needs.HasFlag(ReplayProjectionNeeds.CollectionBox))
            messages.AddRange(Dfo.Server.Protocol.Game.CollectionBox.CollectionBoxContentsMessage.Full(state.CollectionBoxes ?? throw Missing("Collection box")));
        if (needs.HasFlag(ReplayProjectionNeeds.Rental))
            messages.Add(Dfo.Server.Protocol.Game.Rental.RentalPanelProjection.Full(state.Rental ?? throw Missing("Rental"), state.At));
        return messages.ToImmutable();
    }
    private static InvalidDataException Missing(string name) => new($"Required replay projection '{name}' is unavailable.");
}
