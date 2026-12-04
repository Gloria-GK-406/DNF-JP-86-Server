using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;

namespace Dfo.Server.Protocol.Game.JewelryBattle;

internal sealed record GameJewelryBattleStartCommand(NetworkDispatchContext Dispatch, JewelryBattleStartRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed record GameJewelryBattleCheckCommand(NetworkDispatchContext Dispatch, JewelryBattleCheckRequest Input) : IProtocolCommand<bool>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

internal sealed class JewelryBattleCommands(ISelectedSessionDomainService sessions, IJewelryBattleDomainService battle,
    ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<GameJewelryBattleStartCommand, bool>, ICommandHandler<GameJewelryBattleCheckCommand, bool>
{
    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameJewelryBattleStartCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (sessions.FindByConnection(connection.ConnectionId) is not { } session) return false;
        var input = command.Input;
        var actor = new SelectedSessionRecipient(session, connection, input.Metadata);
        var now = clock.GetUtcNow();
        var result = input.Difficulty is { } difficulty && !GameRequestFreshness.IsStale(input.Metadata)
            ? await units.WriteAsync(context, new("JewelryBattleStart", [actor], Footprint: CommandFootprintMode.NonRequest),
                (_, token) => battle.StartAsync(session, difficulty, now, token), ct).ConfigureAwait(false)
            : new JewelryBattleAdmission(JewelryBattleStartStatus.Unavailable);

        var frames = new List<IGameServerMessage> { new JewelryBattleStartResponse(result.Status) };
        if (result.Debit is { } debit) frames.Add(TicketUpdate(debit, now));
        if (result.View is { } view) frames.Add(new JewelryBattleProgressMessage(view));
        await outbox.RegisterSessionExplicitAsync(session, new(frames, []), ct).ConfigureAwait(false);
        return result.Status == JewelryBattleStartStatus.Started;
    }

    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, GameJewelryBattleCheckCommand command, CancellationToken ct)
    {
        var connection = command.Dispatch.Connection;
        if (GameRequestFreshness.IsStale(command.Input.Metadata) || sessions.FindByConnection(connection.ConnectionId) is not { } session)
            return false;
        var input = command.Input;
        var actor = new SelectedSessionRecipient(session, connection, input.Metadata);
        var result = await units.WriteAsync(context, new("JewelryBattleCheck", [actor], Footprint: CommandFootprintMode.NonRequest),
            (_, token) => battle.ReportAsync(session, input.Finish, input.Partial, input.Total, clock.GetUtcNow(), token), ct).ConfigureAwait(false);
        if (result.View is not { } view) return false;

        var progress = new JewelryBattleProgressMessage(view);
        IReadOnlyList<IGameServerMessage> frames = result.Score is { } score
            ? [new JewelryBattleStopMessage(score, result.Coins), progress] : [progress];
        await outbox.RegisterSessionExplicitAsync(session, new(frames, []), ct).ConfigureAwait(false);
        return result.Score.HasValue;
    }

    private static IGameNotiMessage TicketUpdate(MaterialDebit debit, DateTimeOffset now)
    {
        var slot = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
        return debit.Remaining is null ? GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, now)
            : GameInventoryDelivery.Notification(new(slot.Space, [new InventoryItemState(null, slot.Index, debit.Remaining)], now));
    }
}
