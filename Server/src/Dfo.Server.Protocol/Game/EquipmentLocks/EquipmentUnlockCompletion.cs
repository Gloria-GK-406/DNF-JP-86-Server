using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Execution;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Dfo.Server.Protocol.Game.EquipmentLocks;

internal sealed record EquipmentUnlockedNotice(GameSlot Slot) : IGameNotiMessage
{
    public ServerMessageType MessageType => ServerMessageType.GameEquipmentUnlocked;
}

internal sealed class EquipmentUnlockedNoticeEncoder : GameNotiMessageEncoder<EquipmentUnlockedNotice>
{
    protected override IReadOnlyList<GameMessagePayload> EncodePayloads(EquipmentUnlockedNotice message)
    {
        var body = new byte[3];
        EquipmentLockReplyEncoder.WriteSlot(body, message.Slot);
        return OnePayload(GameProtocol.EquipmentUnlockedType, body);
    }
}

internal sealed record FindDueEquipmentUnlocksCommand : ICommand<IReadOnlyList<DueEquipmentUnlock>>;
internal sealed record CompleteEquipmentUnlockCommand(DueEquipmentUnlock Due) : ICommand<bool>;

internal sealed class EquipmentUnlockCompletionHandler(IEquipmentLockDomainService locks, ICommandWorkUnits units,
    ISelectedSessionDomainService sessions, IOnlineUserQueryDomainService users, IGameCommandOutbox outbox)
    : ICommandHandler<FindDueEquipmentUnlocksCommand, IReadOnlyList<DueEquipmentUnlock>>,
      ICommandHandler<CompleteEquipmentUnlockCommand, bool>
{
    public ValueTask<IReadOnlyList<DueEquipmentUnlock>> HandleAsync(CommandExecutionContext context,
        FindDueEquipmentUnlocksCommand command, CancellationToken ct) =>
        units.ReadOnlyAsync(context, new("inventory.equipment-unlock.find-due", []),
            (_, token) => locks.FindDueAsync(token), ct);

    public async ValueTask<bool> HandleAsync(CommandExecutionContext context, CompleteEquipmentUnlockCommand command,
        CancellationToken ct)
    {
        var actor = sessions.FindByCharacter(command.Due.Character);
        var recipients = actor is not null && sessions.IsInWorld(actor)
            ? TimerRecipientCapture.Capture([actor], users) : [];
        var result = await units.WriteAsync(context, new("inventory.equipment-unlock.complete", recipients),
            (_, token) => locks.CompleteAsync(command.Due, token), ct).ConfigureAwait(false);

        if (result.VisibleSlot is { } current && actor is not null && sessions.IsInWorld(actor))
            await outbox.RegisterNotiAsync(actor.ConnectionId,
                new EquipmentUnlockedNotice(A21InventoryLayout.ToGameSlot(current)), ct).ConfigureAwait(false);
        return result.Completed;
    }
}

internal sealed class EquipmentUnlockTimer(ICommandBus commands, TimeProvider clock, ILogger<EquipmentUnlockTimer> logger)
    : TypedGameplayTimerSource(commands, logger)
{
    protected override string SourceName => "timer:EquipmentUnlock";

    protected override async Task RunRoundAsync(GameplayCallChain root, CancellationToken token)
    {
        var due = await SubmitAsync(new FindDueEquipmentUnlocksCommand(), root, "find due equipment unlocks", token)
            .ConfigureAwait(false);
        foreach (var item in due)
            await ItemAsync(new CompleteEquipmentUnlockCommand(item), root, "complete equipment unlock", token)
                .ConfigureAwait(false);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            await HostedAsync(stoppingToken).ConfigureAwait(false);
    }
}

internal static class EquipmentUnlockCompletionRegistration
{
    internal static void AddEquipmentUnlockCompletion(this IServiceCollection services)
    {
        services.AddGameNotiMessageEncoder<EquipmentUnlockedNotice, EquipmentUnlockedNoticeEncoder>();
        services.AddInternalCommandHandler<FindDueEquipmentUnlocksCommand, IReadOnlyList<DueEquipmentUnlock>,
            EquipmentUnlockCompletionHandler>();
        services.AddInternalCommandHandler<CompleteEquipmentUnlockCommand, bool, EquipmentUnlockCompletionHandler>();
        services.AddTypedGameplayTimer<EquipmentUnlockTimer>();
    }
}
