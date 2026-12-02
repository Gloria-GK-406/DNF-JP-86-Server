using System.Reflection;
using System.Runtime.ExceptionServices;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dfo.Server.Testing;

/// <summary>
/// What the selection's preparation once did in one call: the writes before the snapshot that used to be the
/// preparation service's own, then the snapshot read.
/// </summary>
/// <remarks>
/// The writes are the production participants of the slots from <see cref="SessionEntrySlots.DungeonEffectRecovery"/>
/// on, each built over <c>collaborators</c> the way <see cref="ProtocolAlgorithmFixture.Create{T}"/> builds any component,
/// and they run through the production coordinator in slot order, in one transaction with the read. The writes before
/// that slot -- expired items, contract puppets, housing -- were never the preparation's and are left out.
/// </remarks>
internal static class EntryPreparationDriver
{
    /// <remarks>A selection is a request, and a request begins on a gameplay job: off one, the stage runs on its own.</remarks>
    public static async ValueTask<SelectCharacterResult> PrepareAsync(ISelectCharacterPreparationDomainService preparation,
        AccountId accountId, ActiveCharacterState selected, ChannelEntryIdentity channel, CancellationToken cancellationToken,
        params object[] collaborators) =>
        Dfo.Server.Abstractions.Execution.GameplayJob.Current is null
            ? await TestGameplay.RunAsync(async () => await RunAsync(preparation, accountId, selected, channel,
                cancellationToken, collaborators)).ConfigureAwait(false)
            : await RunAsync(preparation, accountId, selected, channel, cancellationToken, collaborators).ConfigureAwait(false);

    private static async ValueTask<SelectCharacterResult> RunAsync(ISelectCharacterPreparationDomainService preparation,
        AccountId accountId, ActiveCharacterState selected, ChannelEntryIdentity channel, CancellationToken cancellationToken,
        object[] collaborators)
    {
        var first = SessionEntrySlots.OrderOf(SessionEntrySlots.DungeonEffectRecovery);
        var participants = ProtocolAlgorithmFixture.EntryParticipantTypes
            .Select(type => Create(type, collaborators))
            .Where(participant => participant.Slot.Stage == SessionEntryStage.BeforeSnapshot
                && SessionEntrySlots.OrderOf(participant.Slot) >= first)
            .ToArray();
        var coordinator = new SessionEntryCoordinator(participants, new ProtocolAlgorithmFixture.Units(),
            TestRequired.TransactionScope(), TestRequired.Absent<IOnlineUserQueryDomainService>(),
            TestRequired.Absent<ISelectedSessionDomainService>((method, _) =>
                method.Name == nameof(ISelectedSessionDomainService.IsSelected) ? true : null),
            TestRequired.Absent<IGameCommandOutbox>(), TestRequired.Absent<ICommandProjections>(),
            TestRequired.Absent<Dfo.Server.Abstractions.Channel.IChannelEntryDomainService>(), TestRequired.Absent<Dfo.Server.Application.Commands.ICommandSessionDeparture>(),
            TestRequired.Absent<Dfo.Server.Abstractions.Networking.ICommandConnectionClosures>(), TestRequired.Absent<Dfo.Server.Abstractions.Characters.ISelectCharacterPreparationDomainService>(),
            TestRequired.Absent<Dfo.Server.Abstractions.Sessions.ISelectCharacterSessionEntryDomainService>(), TestRequired.Absent<Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryBody>(),
            Dfo.Server.Protocol.Game.SelectCharacter.SelectCharacterDeliveryOptions.Everything, NullLogger<SessionEntryCoordinator>.Instance);

        var connection = new NetworkConnectionContext(new NetworkConnectionId("Game:entry-preparation"),
            NetworkEndpointKind.Game, channel.ListenerPort);
        var session = SelectedSessionIdentity.Create(accountId, selected.Identity.CharacterId, connection.ConnectionId, 1,
            channel.ListenerPort);
        var entry = new SessionEntryState(connection, accountId, selected.Identity.SlotIndex, channel, sendsTrailingFrames: false);
        entry.Select(session, selected);
        var request = new CommandRequestContext.ProtocolNonEffect(new NetworkDispatchContext(connection),
            new SelectCharacterRequest(GameMessageMetadata.Empty, selected.Identity.SlotIndex),
            new ProtocolFrameMetadata.Game(GameMessageMetadata.Empty), () => true);
        var execution = new CommandExecutionContext(Guid.NewGuid(), typeof(GameSelectCharacterCommand),
            typeof(EntryPreparationDriver)) { Request = request };
        await coordinator.RunPrePublicationAsync(execution, entry,
            (character, token) => preparation.ReadSnapshotAsync(character, accountId, channel, token),
            new NoBody(), cancellationToken).ConfigureAwait(false);
        return entry.Snapshot;
    }

    private static ISessionEntryParticipant Create(Type type, object[] collaborators)
    {
        var create = typeof(ProtocolAlgorithmFixture).GetMethod(nameof(ProtocolAlgorithmFixture.Create),
            BindingFlags.Static | BindingFlags.NonPublic)!;
        try { return (ISessionEntryParticipant)create.MakeGenericMethod(type).Invoke(null, [collaborators])!; }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }

    /// <summary>The preparation never sent anything; the body's frames are not this driver's subject.</summary>
    private sealed class NoBody : ISessionEntryBody
    {
        public ValueTask WriteAsync(SessionEntrySlot slot, SessionEntryState entry, ISessionEntryFrames frames,
            CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
