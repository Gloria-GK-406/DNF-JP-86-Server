using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.PublicUpgrade;

internal sealed record PublicUpgradeCommand(NetworkDispatchContext Dispatch, PublicUpgradeRequest Request) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Request;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Request.Metadata);
}

internal sealed class PublicUpgradeRequestHandler(ICommandBus commands)
    : ClientMessageHandler<PublicUpgradeRequest>, IProtocolCommandMessageHandler<PublicUpgradeCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, PublicUpgradeRequest message, CancellationToken ct) =>
        _ = await commands.SendAsync(new PublicUpgradeCommand(context, message), ct).ConfigureAwait(false);
}

internal sealed class PublicUpgradeCommandHandler(IPublicUpgradeRoomDomainService rooms,
    ITownAreaDomainService towns, ISelectedSessionDomainService sessions,
    IBusinessInventorySlotDomainService slots, ICharacterIdentityQueryDomainService identities,
    ICommandWorkUnits units, PublicUpgradeProjection projection, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<PublicUpgradeCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, PublicUpgradeCommand command, CancellationToken ct)
    {
        var request = command.Request;
        var connection = command.Dispatch.Connection;
        var replyType = (ServerMessageType)(int)request.MessageType;
        if (GameRequestFreshness.IsStale(request.Metadata)) return false;
        if (!rooms.Enabled || !request.Valid || !sessions.TryGetInWorld(connection.ConnectionId, out var actor)
            || towns.Find(actor.CharacterId) is not { SharesTownPresence: true } member || member.Session != actor)
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId, new PublicUpgradeReply(replyType, 3), ct).ConfigureAwait(false);
            return false;
        }

        await projection.SweepAsync(rooms.RemoveDeparted(), rooms.CancelExpired(), ct).ConfigureAwait(false);
        var recipient = new SelectedSessionRecipient(actor, connection, request.Metadata);
        var room = rooms.Find(actor);
        switch (request.MessageType)
        {
            case ClientMessageType.GamePublicUpgradeOpen:
                var opened = rooms.Open(member, request.First, request.Second);
                await ReplyAsync(actor, replyType, opened is not null, ct).ConfigureAwait(false);
                if (opened is null) return false;
                if (room is null) await projection.AreaAsync(opened, PublicUpgradePackets.Created(opened), ct).ConfigureAwait(false);
                await projection.DetailsAsync(opened, actor, ct).ConfigureAwait(false);
                return true;
            case ClientMessageType.GamePublicUpgradeJoin:
                var joined = rooms.Join(member, request.First, request.Second);
                await ReplyAsync(actor, replyType, joined is not null, ct).ConfigureAwait(false);
                if (joined is null) return false;
                if (room is null)
                    await projection.MembersAsync(joined,
                        PublicUpgradePackets.Member(ServerMessageType.GamePublicUpgradeJoined, actor.WireUserId), ct, actor).ConfigureAwait(false);
                await projection.DetailsAsync(joined, actor, ct).ConfigureAwait(false);
                return true;
        }

        if (room is null)
        {
            await ReplyAsync(actor, replyType, false, ct).ConfigureAwait(false);
            return false;
        }

        var isHost = room.Host.Session == actor;
        switch (request.MessageType)
        {
            case ClientMessageType.GamePublicUpgradeClose when isHost:
            case ClientMessageType.GamePublicUpgradeLeave when !isHost:
                var departure = rooms.Leave(actor)!;
                await ReplyAsync(actor, replyType, true, ct).ConfigureAwait(false);
                await projection.DepartureAsync(departure, ct).ConfigureAwait(false);
                return true;
            case ClientMessageType.GamePublicUpgradeSelect when isHost && room.WaitingUntil is null:
                var picked = (await units.WriteAsync(context, new("public-upgrade-select", [recipient]),
                    async (_, token) => ValueTuple.Create(await ReadSelectionAsync(actor, request, token).ConfigureAwait(false)),
                    ct).ConfigureAwait(false)).Item1;
                var selected = picked is null ? null : rooms.Select(actor, picked);
                await ReplyAsync(actor, replyType, selected is not null, ct).ConfigureAwait(false);
                if (selected?.Selection is not { } selection) return false;
                await projection.AreaAsync(selected, PublicUpgradePackets.Selected(selected, selection), ct).ConfigureAwait(false);
                await projection.MembersAsync(selected, PublicUpgradePackets.Preview(selection, clock.GetUtcNow()), ct).ConfigureAwait(false);
                return true;
            case ClientMessageType.GamePublicUpgradeStart when isHost:
                var started = rooms.Start(actor);
                await ReplyAsync(actor, replyType, started is not null, ct).ConfigureAwait(false);
                if (started is null) return false;
                await projection.MembersAsync(started, new PublicUpgradeNotice(ServerMessageType.GamePublicUpgradeStarted, []), ct).ConfigureAwait(false);
                return true;
            case ClientMessageType.GamePublicUpgradeCancel when isHost:
                var cancelled = rooms.Cancel(actor, clearResult: true);
                await ReplyAsync(actor, replyType, cancelled is not null, ct).ConfigureAwait(false);
                if (cancelled is null) return false;
                await projection.CancelAsync(cancelled, ct).ConfigureAwait(false);
                return true;
            case ClientMessageType.GamePublicUpgradeTitle when isHost:
                var renamed = rooms.Rename(actor, request.Title);
                await ReplyAsync(actor, replyType, renamed is not null, ct).ConfigureAwait(false);
                if (renamed is null) return false;
                await projection.MembersAsync(renamed, PublicUpgradePackets.Title(renamed), ct).ConfigureAwait(false);
                return true;
            case ClientMessageType.GamePublicUpgradeDonate when !isHost:
                return await DonateAsync(context, recipient, room, request, replyType, ct).ConfigureAwait(false);
            default:
                await ReplyAsync(actor, replyType, false, ct).ConfigureAwait(false);
                return false;
        }
    }

    private async ValueTask<PublicUpgradeSelection?> ReadSelectionAsync(SelectedSessionIdentity actor, PublicUpgradeRequest request,
        CancellationToken ct)
    {
        if (request.First is < 9 or > 64 || request.ItemId <= 0) return null;
        var slot = A21InventoryLayout.ToBusinessSlot(new GameSlot(InventoryContainerType.Main, request.First));
        if (slots.Find(actor.CharacterId, slot) is not { } binding
            || await binding.Container.GetAsync(slot.Index, ct).ConfigureAwait(false) is not { } item
            || item.ItemId != request.ItemId || item.Snapshot.IsPile || item.Snapshot.ItemUid is null) return null;
        return new(slot, item.Snapshot);
    }

    private async ValueTask<bool> DonateAsync(CommandExecutionContext context, SelectedSessionRecipient donor, PublicUpgradeRoom room,
        PublicUpgradeRequest request, ServerMessageType replyType, CancellationToken ct)
    {
        var host = room.Host.Session;
        if (sessions.StandingOf(host) is not { Fenced: false })
        {
            await ReplyAsync(donor.Session, replyType, false, ct).ConfigureAwait(false);
            return false;
        }
        var receipt = (await units.WriteAsync<ValueTuple<GiftReceipt?>>(context, new("public-upgrade-donation", [donor]),
            async (unit, token) =>
            {
                var donation = await rooms.DonateAsync(donor.Session, request.Gold, request.Cubes, token).ConfigureAwait(false);
                if (donation is null)
                {
                    unit.RequireRollback();
                    return ValueTuple.Create<GiftReceipt?>(null);
                }
                var names = await identities.ReadAsync([donor.Session.CharacterId], token).ConfigureAwait(false);
                return ValueTuple.Create<GiftReceipt?>(new(names[donor.Session.CharacterId].Name, donation));
            }, ct).ConfigureAwait(false)).Item1;
        await ReplyAsync(donor.Session, replyType, receipt is not null, ct).ConfigureAwait(false);
        if (receipt is null) return false;

        await outbox.RegisterSessionExplicitAsync(donor.Session, new(WalletChanges(receipt.Donation), []), ct).ConfigureAwait(false);
        if (request.Gold > 0)
            await projection.MembersAsync(room, PublicUpgradePackets.Gift(room.Id, receipt.Name, 0, request.Gold), ct).ConfigureAwait(false);
        if (receipt.Donation.Cubes is { Cost: var cost })
            await projection.MembersAsync(room, PublicUpgradePackets.Gift(room.Id, receipt.Name, cost.ItemId, cost.Count), ct).ConfigureAwait(false);
        if (rooms.Find(donor.Session) is { } funded)
            await projection.MembersAsync(funded, PublicUpgradePackets.Totals(funded), ct).ConfigureAwait(false);
        return true;
    }

    private IReadOnlyList<IGameServerMessage> WalletChanges(PublicUpgradeDonationReceipt donation)
    {
        var updates = new List<IGameServerMessage>(2);
        var now = clock.GetUtcNow();
        if (donation.CarriedGold is { } gold)
            updates.Add(GameInventoryDelivery.CarriedGoldNotification(gold, now));
        if (donation.Cubes is { } cubes)
        {
            var slot = A21InventoryLayout.ToGameSlot(cubes.Cost.Slot);
            updates.Add(cubes.Remaining is { } remaining
                ? GameInventoryDelivery.Notification(new(slot.Space, [new(null, slot.Index, remaining)], now))
                : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, now));
        }
        return updates;
    }

    private ValueTask ReplyAsync(SelectedSessionIdentity actor, ServerMessageType type, bool ok, CancellationToken ct) =>
        outbox.RegisterSessionCmdAsync(actor, new PublicUpgradeReply(type, ok ? (byte)0 : (byte)3), ct);

    private sealed record GiftReceipt(byte[] Name, PublicUpgradeDonationReceipt Donation);
}
