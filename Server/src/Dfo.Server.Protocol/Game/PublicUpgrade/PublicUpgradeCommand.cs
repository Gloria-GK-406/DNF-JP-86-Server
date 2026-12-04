using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Abstractions.Trade;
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
    ITownAreaDomainService towns, ISelectedSessionDomainService sessions, IOnlineUserQueryDomainService online,
    IBusinessInventorySlotDomainService slots, IPlayerGiftDomainService assets, ICharacterDomainService characters,
    ICharacterIdentityQueryDomainService identities, IAccountInventoryEntryDomainService accountInventory,
    ICommandWorkUnits units, PublicUpgradeProjection projection, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<PublicUpgradeCommand, bool>
{
    private static readonly AccountMaterialDefinition Cube = AccountMaterialCatalog.Definitions.Single(x => x.Kind == AccountMaterialKind.ClearCube);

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
                await ReplyAsync(actor, replyType, picked is not null, ct).ConfigureAwait(false);
                if (picked is null) return false;
                room.Selection = picked;
                room.LastResult = null;
                await projection.AreaAsync(room, PublicUpgradePackets.Selected(room, picked), ct).ConfigureAwait(false);
                await projection.MembersAsync(room, PublicUpgradePackets.Preview(picked, clock.GetUtcNow()), ct).ConfigureAwait(false);
                return true;
            case ClientMessageType.GamePublicUpgradeStart when isHost:
                var started = rooms.TryStart(room);
                await ReplyAsync(actor, replyType, started, ct).ConfigureAwait(false);
                if (started)
                    await projection.MembersAsync(room, new PublicUpgradeNotice(ServerMessageType.GamePublicUpgradeStarted, []), ct).ConfigureAwait(false);
                return started;
            case ClientMessageType.GamePublicUpgradeCancel when isHost:
                rooms.Cancel(room);
                room.LastResult = null;
                await ReplyAsync(actor, replyType, true, ct).ConfigureAwait(false);
                await projection.CancelAsync(room, ct).ConfigureAwait(false);
                return true;
            case ClientMessageType.GamePublicUpgradeTitle when isHost:
                room.Title = request.Title!;
                await ReplyAsync(actor, replyType, true, ct).ConfigureAwait(false);
                await projection.MembersAsync(room, PublicUpgradePackets.Title(room), ct).ConfigureAwait(false);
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
        return new((short)request.First, item.Snapshot);
    }

    private async ValueTask<bool> DonateAsync(CommandExecutionContext context, SelectedSessionRecipient donor, PublicUpgradeRoom room,
        PublicUpgradeRequest request, ServerMessageType replyType, CancellationToken ct)
    {
        var host = room.Host.Session;
        if (host.AccountId == donor.Session.AccountId || !rooms.CanDonate(room, request.Gold, request.Cubes)
            || !rooms.IsHere(room.Host) || sessions.StandingOf(host) is not { Fenced: false })
        {
            await ReplyAsync(donor.Session, replyType, false, ct).ConfigureAwait(false);
            return false;
        }
        var cubeSlot = A21InventoryLayout.ToBusinessSlot(new GameSlot(InventoryContainerType.Main, Cube.VirtualSlotIndex));
        var receiver = GameParticipantCapture.Capture(online, host);
        var receipt = (await units.WriteAsync<ValueTuple<GiftReceipt?>>(context, new("public-upgrade-gift", [donor, receiver]),
            async (unit, token) =>
            {
                try
                {
                    if (await assets.GiftAsync(donor.Session, host, request.Gold, new(cubeSlot, Cube.ItemId), request.Cubes, token)
                        .ConfigureAwait(false))
                    {
                        var names = await identities.ReadAsync([donor.Session.CharacterId], token).ConfigureAwait(false);
                        return ValueTuple.Create<GiftReceipt?>(new(names[donor.Session.CharacterId].Name,
                            await WalletAsync(donor.Session, request, token).ConfigureAwait(false),
                            await WalletAsync(host, request, token).ConfigureAwait(false)));
                    }
                }
                catch (ContainerAdditionException) { }
                unit.RequireRollback();
                return ValueTuple.Create<GiftReceipt?>(null);
            }, ct).ConfigureAwait(false)).Item1;
        if (receipt is not null)
        {
            room.Gold += request.Gold;
            room.Cubes += request.Cubes;
        }
        await ReplyAsync(donor.Session, replyType, receipt is not null, ct).ConfigureAwait(false);
        if (receipt is null) return false;

        await outbox.RegisterSessionExplicitAsync(donor.Session, new(receipt.DonorChanges, []), ct).ConfigureAwait(false);
        await outbox.RegisterSessionExplicitAsync(host, new(receipt.HostChanges, []), ct).ConfigureAwait(false);
        if (request.Gold > 0)
            await projection.MembersAsync(room, PublicUpgradePackets.Gift(room.Id, receipt.Name, 0, request.Gold), ct).ConfigureAwait(false);
        if (request.Cubes > 0)
            await projection.MembersAsync(room, PublicUpgradePackets.Gift(room.Id, receipt.Name, Cube.ItemId, request.Cubes), ct).ConfigureAwait(false);
        await projection.MembersAsync(room, PublicUpgradePackets.Totals(room), ct).ConfigureAwait(false);
        return true;
    }

    private async ValueTask<IReadOnlyList<IGameServerMessage>> WalletAsync(SelectedSessionIdentity actor, PublicUpgradeRequest request,
        CancellationToken ct)
    {
        var updates = new List<IGameServerMessage>(2);
        var now = clock.GetUtcNow();
        if (request.Gold > 0)
            updates.Add(GameInventoryDelivery.CarriedGoldNotification(
                await characters.Get(actor.CharacterId).GoldAsync(ct).ConfigureAwait(false), now));
        if (request.Cubes > 0)
        {
            var inventory = await accountInventory.LoadAsync(actor.AccountId, actor.CharacterId, ct).ConfigureAwait(false);
            var remaining = inventory.VirtualResources.FirstOrDefault(resource => resource.SlotIndex == Cube.VirtualSlotIndex);
            updates.Add(remaining is { Value: > 0 }
                ? GameInventoryDelivery.VirtualResourceNotification([remaining], now)
                : GameInventoryDelivery.ClearedSlotNotification(InventoryContainerType.Main, Cube.VirtualSlotIndex, now));
        }
        return updates;
    }

    private ValueTask ReplyAsync(SelectedSessionIdentity actor, ServerMessageType type, bool ok, CancellationToken ct) =>
        outbox.RegisterSessionCmdAsync(actor, new PublicUpgradeReply(type, ok ? (byte)0 : (byte)3), ct);

    private sealed record GiftReceipt(byte[] Name, IReadOnlyList<IGameServerMessage> DonorChanges,
        IReadOnlyList<IGameServerMessage> HostChanges);
}
