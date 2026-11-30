using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.Party;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Dfo.Server.Protocol.Game.TownProjection;

namespace Dfo.Server.Protocol.Game.MarriageTravel;

internal sealed record SpouseLocationCommand(NetworkDispatchContext Dispatch, SpouseLocationRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed record SpouseTravelCommand(NetworkDispatchContext Dispatch, SpouseTravelRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class SpouseLocationHandler(ICommandBus commands)
    : ClientMessageHandler<SpouseLocationRequest>, IProtocolCommandMessageHandler<SpouseLocationCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, SpouseLocationRequest request, CancellationToken ct) =>
        _ = await commands.SendAsync(new SpouseLocationCommand(context, request), ct).ConfigureAwait(false);
}

internal sealed class SpouseTravelHandler(ICommandBus commands)
    : ClientMessageHandler<SpouseTravelRequest>, IProtocolCommandMessageHandler<SpouseTravelCommand>
{
    protected override async ValueTask HandleMessageAsync(NetworkDispatchContext context, SpouseTravelRequest request, CancellationToken ct) =>
        _ = await commands.SendAsync(new SpouseTravelCommand(context, request), ct).ConfigureAwait(false);
}

internal sealed class MarriageTravelCommandHandler(
    ISelectedSessionDomainService sessions, IMarriageTravelDomainService travel, ICommandWorkUnits units,
    IGameCommandOutbox outbox, ITownAreaDomainService areas, ICommandProjections projections,
    IPartyService parties, IPartyProjectionStateDomainService partyState, ISelectedCharacterCurrentViewDomainService views,
    IMarriageHousingQueryDomainService housing)
    : ICommandHandler<SpouseLocationCommand, bool>, ICommandHandler<SpouseTravelCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, SpouseLocationCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        var reply = new SpouseLocationReply(null);
        if (sessions.TryGetInWorld(connection.ConnectionId, out var actor))
        {
            var recipient = new SelectedSessionRecipient(actor, connection, command.Input.Metadata);
            // The offer is transient, but reading the bound containers enlists their runtime participant.
            reply = await units.WriteAsync(execution, new("spouse-travel-offer", [recipient]),
                async (_, token) => new SpouseLocationReply(await travel.LocateAsync(actor, command.Input.PartnerId, command.Input.Ticket, token)
                    .ConfigureAwait(false)), ct).ConfigureAwait(false);
        }

        await outbox.RegisterCmdAsync(connection.ConnectionId, reply, ct).ConfigureAwait(false);
        return reply.Location is not null;
    }

    public async ValueTask<bool> HandleAsync(CommandExecutionContext execution, SpouseTravelCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (execution.Request is not CommandRequestContext.ProtocolEffectSelected selected
            || !sessions.TryGetInWorld(connection.ConnectionId, out var actor) || actor != selected.Recipient.Session)
            return false;

        var view = await views.TryLoadAsync(actor, ct).ConfigureAwait(false);
        if (view is null) return false;

        var input = command.Input;
        var result = await units.WriteAsync(execution, new("spouse-travel", [selected.Recipient], CommandWorkUnitKind.MainSettlement),
            async (unit, token) =>
            {
                try
                {
                    return await travel.TravelAsync(actor, input.Ticket, input.Town, input.Area, input.X, input.Y,
                        unit.Footprint, token).ConfigureAwait(false);
                }
                catch (OpeningRejectedException error)
                {
                    unit.RequireRollback(error);
                    return new SpouseTravelResult();
                }
            }, ct).ConfigureAwait(false);
        if (result.Receipt is not { } receipt)
        {
            await outbox.RegisterNotiAsync(connection.ConnectionId, new GameServerNoticeMessage("当前无法传送到配偶身边，请重新使用守护券。"), ct)
                .ConfigureAwait(false);
            return false;
        }

        var inventory = receipt.Inventory;
        var updates = inventory.Updates.GroupBy(item => A21InventoryLayout.ToGameSlot(item.Slot).Space)
            .Select(group => new CommittedInventoryUpdateState(group.Key, group.Select(item =>
                new InventoryItemState(item.Identity, A21InventoryLayout.ToGameSlot(item.Slot).Index, item.Core.ToCore())).ToArray(),
                inventory.PreparedAt)).ToArray();
        var messages = new List<IGameServerMessage>(GameInventoryDelivery.Notifications(updates,
            [], inventory.Cleared.Select(A21InventoryLayout.ToGameSlot), inventory.PreparedAt));
        if (receipt.Cooldown > TimeSpan.Zero)
            messages.Add(new ItemCooldownStateMessage([new(0, receipt.ItemId, ItemUsageCooldownProjection.WireSeconds(receipt.Cooldown))]));
        await outbox.RegisterBatchAsync(connection, messages, ct).ConfigureAwait(false);

        var current = areas.Find(actor.CharacterId);
        if (current?.Session != actor) return true;
        if (receipt.Origin.Area != current.Area)
        {
            var partyTown = new PartyTownProjectionDelivery(parties, areas, sessions, projections, partyState);
            await TownMovementProjection.TownProjectTransferAsync(sessions, areas, projections, partyTown, views, housing,
                outbox, connection.ConnectionId, actor, view, receipt.Origin, ct, receipt.Movement.Crossing?.Change?.ClosedExpertStore)
                .ConfigureAwait(false);
        }
        else
        {
            var position = current.Position;
            var frame = new ForcedTownPositionNotification(actor.WireUserId, position.X, position.Y, position.Direction);
            var targets = areas.Find(current.Area)!.VisibleTo(actor.CharacterId)
                .Where(member => member.Session != actor)
                .Select(member => TownArrivalProjection.TownExactSession(sessions, member))
                .OfType<Dfo.Server.Data.World.SelectedSessionIdentity>()
                .Select(session => new GameExplicitMessageTarget(session.ConnectionId, [frame])).ToArray();
            await outbox.RegisterExplicitAsync(connection.ConnectionId, new([frame], targets), ct).ConfigureAwait(false);
        }
        return true;
    }
}
