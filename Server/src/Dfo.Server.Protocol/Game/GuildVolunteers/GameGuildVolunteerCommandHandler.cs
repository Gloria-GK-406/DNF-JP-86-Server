using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Guilds;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Guilds;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.GuildVolunteers;

internal sealed class GameGuildVolunteerCommandHandler(
    IGuildVolunteerDomainService volunteers, ISelectedSessionDomainService sessions,
    IDungeonRunQueryDomainService runs,
    ICommandWorkUnits units, IGameCommandOutbox outbox, ICommandProjections projections, TimeProvider clock)
    : ICommandHandler<GameGuildVolunteerCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, GameGuildVolunteerCommand command,
        CancellationToken ct)
    {
        var request = command.Request;
        if (GameRequestFreshness.IsStale(request.Metadata))
            return false;
        var connection = command.Dispatch.Connection;
        var replyType = (ServerMessageType)request.MessageType;
        if (!request.Valid || !sessions.TryGetInWorld(connection.ConnectionId, out var actor))
            return await RefuseAsync(0x22).ConfigureAwait(false);

        var recipient = new SelectedSessionRecipient(actor, connection, request.Metadata);
        var operation = new CommandWorkUnitDeclaration("guild-volunteer", [recipient]);
        var result = request.MessageType switch
        {
            ClientMessageType.GameGuildVolunteerDetail =>
                await units.WriteAsync(execution, operation,
                    (_, token) => ReadDetailAsync(actor.CharacterId, new GuildId(request.Argument), request.Target, token), ct)
                    .ConfigureAwait(false),
            // Using a rental requires the run it is used in: a precondition, not an admission.
            ClientMessageType.GameGuildVolunteerUse when runs.Find(actor.CharacterId) is { } run =>
                await units.WriteAsync(execution, operation,
                    (_, token) => volunteers.UseAsync(actor.CharacterId, run, token), ct).ConfigureAwait(false),
            ClientMessageType.GameGuildVolunteerRegister or ClientMessageType.GameGuildVolunteerRemove
                or ClientMessageType.GameGuildVolunteerRent or ClientMessageType.GameGuildVolunteerCancel
                when volunteers.ChangeConflict(actor) is null =>
                await units.WriteAsync(execution, operation, (_, token) => MutateAsync(actor.CharacterId, request, token), ct)
                    .ConfigureAwait(false),
            _ => new GuildVolunteerResult(GuildVolunteerStatus.Unavailable),
        };
        if (result.Status != GuildVolunteerStatus.Success)
            return await RefuseAsync(result.Status == GuildVolunteerStatus.InsufficientGold ? (byte)0x07 : (byte)0x22)
                .ConfigureAwait(false);

        var now = clock.GetUtcNow();
        var reply = request.MessageType switch
        {
            ClientMessageType.GameGuildVolunteerRemove => RemovedReply(actor.CharacterId, result.Removed!.Value),
            ClientMessageType.GameGuildVolunteerRent =>
                GuildVolunteerPayloadCodec.RentReply(actor.WireUserId, result.Actor!, result.Lease!.Skill, now),
            ClientMessageType.GameGuildVolunteerDetail =>
                GuildVolunteerPayloadCodec.DetailReply(actor.WireUserId, result.Actor!, result.Actor!.AvailableSkills[0], now),
            ClientMessageType.GameGuildVolunteerUse => [1, result.RemainingUses!.Value],
            _ => new byte[] { 1 },
        };
        var direct = new List<IGameServerMessage> { new GuildVolunteerReply(replyType, reply) };
        if (result.BuyerGold is { } gold)
            direct.Add(GameInventoryDelivery.CarriedGoldNotification(gold, now));
        await outbox.RegisterBatchAsync(connection, direct, ct).ConfigureAwait(false);

        if (result.SellerGold is { } sellerGold && result.Actor is { } seller)
            await projections.ProjectAsync(new NotificationAudience.TheseCharacters([seller.Member.Membership.Character]),
                new GuildVolunteerSellerPaid(sellerGold, now), ct).ConfigureAwait(false);
        if (result.Panel is { } panel)
        {
            var updatesGuild = request.MessageType != ClientMessageType.GameGuildVolunteerCancel;
            var recipients = updatesGuild
                ? new NotificationAudience.TheseCharacters(panel.Members)
                : new NotificationAudience.TheseCharacters([actor.CharacterId]);
            var rentalRecipients = request.MessageType is ClientMessageType.GameGuildVolunteerRent or ClientMessageType.GameGuildVolunteerCancel
                ? [actor.CharacterId] : result.InvalidatedRenters ?? Array.Empty<CharacterId>();
            await projections.ProjectAsync(recipients, new GuildVolunteerUpdate(panel, now, updatesGuild, result.Removed, rentalRecipients),
                ct).ConfigureAwait(false);
        }
        return true;

        async ValueTask<bool> RefuseAsync(byte error)
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId, new GuildVolunteerReply(replyType, [0, error]), ct)
                .ConfigureAwait(false);
            return false;
        }
    }

    private static byte[] RemovedReply(CharacterId requester, CharacterId removed)
    {
        var reply = new byte[6];
        reply[0] = 1;
        reply[1] = requester == removed ? (byte)0 : (byte)1;
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(reply.AsSpan(2), removed.Value);
        return reply;
    }

    private async ValueTask<GuildVolunteerResult> ReadDetailAsync(CharacterId viewer, GuildId guild, CharacterId target,
        CancellationToken ct)
    {
        var panel = await volunteers.ReadAsync(viewer, ct).ConfigureAwait(false);
        return panel.Actors.FirstOrDefault(candidate => candidate.Member.Membership.Guild == guild
                && candidate.Member.Membership.Character == target
                && candidate.AvailableSkills.Count > 0) is { } actor
            ? new(GuildVolunteerStatus.Success, Actor: actor)
            : new(GuildVolunteerStatus.Unavailable);
    }

    private ValueTask<GuildVolunteerResult> MutateAsync(CharacterId actor, GuildVolunteerRequest request, CancellationToken ct) =>
        request.MessageType switch
        {
            ClientMessageType.GameGuildVolunteerRegister => volunteers.RegisterAsync(actor, ct),
            ClientMessageType.GameGuildVolunteerRemove =>
                volunteers.RemoveAsync(actor, request.Target.Value == 0 ? null : request.Target, ct),
            ClientMessageType.GameGuildVolunteerRent => volunteers.RentAsync(actor, request.Target, (ushort)request.Argument, ct),
            ClientMessageType.GameGuildVolunteerCancel => volunteers.CancelAsync(actor, ct),
            _ => ValueTask.FromResult(new GuildVolunteerResult(GuildVolunteerStatus.Unavailable)),
        };
}

internal sealed record GuildVolunteerUpdate(GuildVolunteerPanel Panel, DateTimeOffset PreparedAt, bool IncludeRoster,
    CharacterId? Removed = null, IReadOnlyList<CharacterId>? RentalRecipients = null) : INotification<GuildVolunteerUpdate>;

internal sealed record GuildVolunteerSellerPaid(int Gold, DateTimeOffset PreparedAt) : INotification<GuildVolunteerSellerPaid>;

internal sealed class GuildVolunteerSellerPaidHandler : INotificationHandler<GuildVolunteerSellerPaid>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(
        NotificationRecipient recipient, GuildVolunteerSellerPaid paid, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>([GameInventoryDelivery.CarriedGoldNotification(paid.Gold, paid.PreparedAt)]);
}

internal sealed class GuildVolunteerUpdateHandler : INotificationHandler<GuildVolunteerUpdate>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(
        NotificationRecipient recipient, GuildVolunteerUpdate update, CancellationToken ct) =>
        ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>(ForCharacter(
            recipient.CharacterId, recipient.ExpectedSession?.WireUserId ?? SelectedSessionIdentity.ToWireUserId(recipient.CharacterId),
            update));

    public static IReadOnlyList<IGameServerMessage> ForCharacter(CharacterId character, ushort wireUserId, GuildVolunteerUpdate update)
    {
        var messages = new List<IGameServerMessage>();
        if (update.Removed is { } removed)
            messages.Add(GuildVolunteerPayloadCodec.Removed(removed));
        if (update.IncludeRoster)
            messages.AddRange(GuildVolunteerPayloadCodec.Roster(update.Panel));
        if (update.RentalRecipients is null || update.RentalRecipients.Contains(character))
            messages.Add(GuildVolunteerPayloadCodec.Rental(wireUserId, update.Panel, character, update.PreparedAt));
        return messages;
    }
}

internal sealed class GuildVolunteerInvalidationHandler : INotificationHandler<GuildVolunteerInvalidation>
{
    public ValueTask<IReadOnlyList<IServerNetworkMessage>> ComposeAsync(
        NotificationRecipient recipient, GuildVolunteerInvalidation invalidated, CancellationToken ct)
    {
        var packets = new List<IServerNetworkMessage>();
        foreach (var character in invalidated.Removed)
            packets.Add(GuildVolunteerPayloadCodec.Removed(character));
        if (invalidated.ClearRental)
            packets.Add(new GuildVolunteerNotice(ServerMessageType.GameGuildVolunteerRental, [1, 0]));
        return ValueTask.FromResult<IReadOnlyList<IServerNetworkMessage>>(packets);
    }
}
