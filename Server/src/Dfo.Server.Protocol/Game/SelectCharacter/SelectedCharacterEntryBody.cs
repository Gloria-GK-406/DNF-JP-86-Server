using System.Runtime.CompilerServices;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.SelectCharacter;

/// <summary>The selected character's own entry frames at the body slots of <see cref="SessionEntrySlots"/>.</summary>
/// <remarks>
/// The entry batch is composed from the snapshot before the daily refill. The supplement reads the refilled
/// snapshot and the premium service state reads it after the quest synchronization
/// and pet revival replaced it, while the trailing equipment lock reads it before them. Every frame is encoded when it
/// is handed over, inside the pre-publication transaction, so a frame that cannot be encoded rolls the entry back
/// before anything of it is registered. The batch goes out whatever the delivery options say; the supplement, the
/// trailing equipment lock and the premium service state only when the frames after the completion marker are sent.
/// </remarks>
internal sealed class SelectedCharacterEntryBody(ManagedEventClientProjection managedEvents, ICraneMinigameDomainService crane) : ISessionEntryBody
{
    private readonly ConditionalWeakTable<SessionEntryState, CachedBatch> batches = new();

    public async ValueTask WriteAsync(SessionEntrySlot slot, SessionEntryState entry, ISessionEntryFrames frames,
        CancellationToken cancellationToken)
    {
        if (BatchSegment(slot) is { } segment)
        {
            if (ReferenceEquals(slot, SessionEntrySlots.BatchOpening)) ValidatePrePublication(entry);
            var snapshot = entry.Snapshot;
            if (!batches.TryGetValue(entry, out var cached) || !ReferenceEquals(cached.Snapshot, snapshot))
            {
                var batch = await ComposeBatchAsync(snapshot, entry.Session, cancellationToken).ConfigureAwait(false);
                cached = new CachedBatch(snapshot, batch);
                batches.AddOrUpdate(entry, cached);
            }

            foreach (var message in ValidateBatchSegment(segment(cached.Batch)))
                await frames.RegisterAsync(message, cancellationToken).ConfigureAwait(false);
            if (ReferenceEquals(slot, SessionEntrySlots.BatchClosing)) batches.Remove(entry);
            return;
        }

        if (ReferenceEquals(slot, SessionEntrySlots.PrePublicationSupplement))
        {
            if (!entry.SendsTrailingFrames) return;
            // Built here, not before the refill: the refill replaces the snapshot, and a message set
            // composed from the older value would be stale by construction. None of these
            // frames reads anything the refill touches today, so this is not a fix -- it is the
            // difference between that being guaranteed and it being a coincidence. They are also
            // validated once at the batch's opening, before anything is sent, so a malformed set still
            // fails before the first frame goes out rather than halfway through.
            await frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(
                    PrePublicationMessages(entry.Session, entry.Snapshot, entry.RefreshesRoster), []),
                cancellationToken).ConfigureAwait(false);
            return;
        }

        if (ReferenceEquals(slot, SessionEntrySlots.TrailingEquipmentLock))
        {
            if (!entry.SendsTrailingFrames) return;
            var snapshot = entry.Snapshot;
            await frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(
                    [new TrailingEquipmentLockSnapshotMessage(snapshot.CharacterInventory, snapshot.AccountInventory)], []),
                cancellationToken).ConfigureAwait(false);
            return;
        }

        if (ReferenceEquals(slot, SessionEntrySlots.PremiumService))
        {
            if (!entry.SendsTrailingFrames) return;
            var snapshot = entry.Snapshot;
            await frames.RegisterExplicitAsync(new GameExplicitMessageDelivery(
                    [new PremiumServiceStateMessage(snapshot.Account.Entitlements,
                        snapshot.CharacterEntry.Progression.PremiumUsageSlots, snapshot.World.PreparedAt)], []),
                cancellationToken).ConfigureAwait(false);
            return;
        }

        throw new InvalidOperationException($"The selected character entry body has no segment for slot {slot.Name}.");
    }

    /// <summary>
    /// Validates, from the snapshot as it stands before the refill, the supplement and the trailing equipment lock that
    /// go out after the batch, whether or not they will be sent.
    /// </summary>
    internal static void ValidatePrePublication(SessionEntryState entry)
    {
        var snapshot = entry.Snapshot;
        _ = PrePublicationMessages(entry.Session, snapshot, entry.RefreshesRoster);
        Validate([new TrailingEquipmentLockSnapshotMessage(snapshot.CharacterInventory, snapshot.AccountInventory)]);
    }

    internal async ValueTask<SelectedCharacterEntryBatch> ComposeBatchAsync(SelectCharacterResult snapshot,
        SelectedSessionIdentity session, CancellationToken cancellationToken)
    {
        var activityFrames = snapshot.Events is null ? ManagedEventClientFrames.Empty
            : await managedEvents.ComposeAsync(new ManagedEventClientContext.Entry(session, snapshot), cancellationToken).ConfigureAwait(false);
        return SelectedCharacterStateMessageFactory.Create(snapshot, activityFrames, crane.ReadExchangeIndex());
    }

    internal static IReadOnlyList<IGameServerMessage> ValidateBatchSegment(IReadOnlyList<IGameServerMessage> messages)
    {
        // Kept entry frames are registered after commit, so validate their bodies before handing them over.
        foreach (var message in messages.OfType<GameStateSynchronizationMessage>()) _ = message.EncodeBody();
        return messages;
    }

    /// <summary>The batch segment a body slot hands over; null for a body slot outside the batch.</summary>
    internal static Func<SelectedCharacterEntryBatch, IReadOnlyList<IGameServerMessage>>? BatchSegment(
        SessionEntrySlot slot) =>
        ReferenceEquals(slot, SessionEntrySlots.BatchOpening) ? batch => batch.Opening
        : ReferenceEquals(slot, SessionEntrySlots.BatchBody) ? batch => batch.Body
        : ReferenceEquals(slot, SessionEntrySlots.BatchEvents) ? batch => batch.Events
        : ReferenceEquals(slot, SessionEntrySlots.BatchWallet) ? batch => batch.Wallet
        : ReferenceEquals(slot, SessionEntrySlots.BatchClosing) ? batch => batch.Closing
        : null;

    private sealed record CachedBatch(SelectCharacterResult Snapshot, SelectedCharacterEntryBatch Batch);

    private static IReadOnlyList<IGameServerMessage> PrePublicationMessages(
        SelectedSessionIdentity session, SelectCharacterResult result, bool refreshRoster)
    {
        var messages = new List<SupplementalSynchronizationMessage>
        {
            new UserVisibilityMessage(
                session.WireUserId,
                result.CharacterEntry.Public.Display?.VisibilityBits ?? checked((byte)result.CharacterEntry.Public.VisibilityBits)),
            new CloneTitleStateMessage(result.CharacterEntry.Public.Display?.TitleAppearanceItemId ?? result.CharacterEntry.Public.CloneTitleItemId),
        };
        if (refreshRoster)
            messages.Add(new AccountRosterStateMessage(result.RosterEntry
                ?? throw new InvalidDataException("Roster state is unavailable.")));
        // Match the honor fields in the selected character's USERINFO snapshot.
        messages.Add(new HonorProgressStateMessage(
            result.CharacterEntry.Public.Honor.Level,
            result.CharacterEntry.Public.Honor.Experience));
        // NOTI 0x0025 GROWTH CAPSULE is not part of the A21 entry sequence. The reference sends
        // 0x0165, CMD 0x0239, the subtype-0x02 record and 0x0289 here and nothing else, and the
        // client overruns a stack buffer while reading this body -- a 66-thousand-element copy off
        // the end of its own stack -- so its A21 layout is not the one this encoder writes. The
        // encoder and its mirror stay; only the unsolicited entry-time send is withdrawn until the
        // layout is derived from a capture that actually contains it.
        _ = result.CharacterEntry.Skills.ProtocolMirror
            ?? throw new InvalidDataException("Skill protocol mirror is unavailable.");
        Validate(messages);
        // A21 builds the local town actor from the post-entry roster. The USERINFO at
        // the start of selection cannot restore the actor's mood before that actor exists.
        if (refreshRoster && !result.World.Channel.Spawn.IsTransient
            && result.CharacterEntry.Public.Condition.MoodValue != 0)
            return [.. messages, .. CharacterUserStateProjection.Compose(result, publicOnly: true)];
        return messages;
    }

    private static void Validate(IEnumerable<SupplementalSynchronizationMessage> messages)
    {
        foreach (var message in messages)
            _ = message.EncodePayloads();
    }
}
