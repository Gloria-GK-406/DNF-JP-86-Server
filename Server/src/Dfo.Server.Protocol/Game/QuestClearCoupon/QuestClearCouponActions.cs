using System.Collections.Frozen;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Effects;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Notifications;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.QuestClearCoupon;

/// <summary>One accepted stackable action request, as a registered action owner sees it.</summary>
internal sealed record QuestClearCouponLine(CommandExecutionContext Execution, NetworkDispatchContext Dispatch,
    QuestClearCouponRequest Request, SelectedSessionRecipient Recipient)
{
    public SelectedSessionIdentity Session => Recipient.Session;

    public BusinessSlot Source => OpeningWireSlots.FromMain(Request.SourceSlot);

    /// <summary>The success reply that answers this request.</summary>
    public QuestClearCouponResponse Accepted => new(true, Request.SourceSlot, Request.Container) { Action = Request.Action };

    /// <summary>The settled receipt behind the success reply, then the owner's own frames.</summary>
    public OpeningCompleted Completed(OpeningInventoryReceipt receipt, IReadOnlyList<IServerNetworkMessage>? following = null) =>
        new(receipt, [Accepted], FollowingMessages: following ?? []);

    /// <summary>Projects <see cref="Completed"/> to this request's own session.</summary>
    public async ValueTask CompleteAsync(ICommandProjections projections, OpeningInventoryReceipt receipt,
        IReadOnlyList<IServerNetworkMessage>? following, CancellationToken ct) =>
        await projections.ProjectAsync(new NotificationAudience.TheseSessions([Session]), Completed(receipt, following), ct)
            .ConfigureAwait(false);
}

/// <summary>What an action owner settled inside the command's write unit, carried to its own projection.</summary>
internal abstract record QuestClearCouponSettlement;

/// <summary>A settlement that is only the inventory receipt.</summary>
internal sealed record QuestClearCouponReceipt(OpeningInventoryReceipt Inventory) : QuestClearCouponSettlement;

/// <summary>A feature that owns what one or more stackable action codes do.</summary>
/// <remarks>
/// The action code names the owner. A feature that shares a code with its owner claims its own source items on
/// that code instead, and the item claim wins. The trunk's own action codes stay in the command; a registered code
/// that collides with one is unreachable, which the registration test refuses.
/// </remarks>
internal interface IQuestClearCouponAction
{
    /// <summary>The name of the action's write unit and log lines.</summary>
    string Name { get; }

    IReadOnlyCollection<uint> Actions { get; }

    /// <summary>The source items this owner claims on <see cref="Actions"/> ahead of each code's owner; empty to own the codes outright.</summary>
    IReadOnlyCollection<int> SourceItemIds => [];

    /// <summary>Whether the two operand fields are well formed for this owner's codes; anything else is refused before the session is read.</summary>
    bool AcceptsOperands(uint reserved2, uint reserved3) => reserved2 == 0 && reserved3 == 0;

    /// <summary>The error code the refusal carries when the write unit failed.</summary>
    byte RefusalCode(Exception failure) => QuestClearCouponPayloadCodec.SilentFailure;

    /// <summary>Settles the action inside the command's write unit.</summary>
    ValueTask<QuestClearCouponSettlement> UseAsync(QuestClearCouponLine line, IEffectFootprintRecorder footprint, CancellationToken ct);

    /// <summary>Replies to a committed settlement; false when the reply could not be made.</summary>
    ValueTask<bool> ProjectAsync(QuestClearCouponLine line, QuestClearCouponSettlement settled, CancellationToken ct);
}

/// <summary>The action-code table of <see cref="IQuestClearCouponAction"/>.</summary>
internal sealed class QuestClearCouponActions
{
    private readonly FrozenDictionary<uint, IQuestClearCouponAction> byAction;
    private readonly FrozenDictionary<(uint Action, int ItemId), IQuestClearCouponAction> byItem;

    public QuestClearCouponActions(IEnumerable<IQuestClearCouponAction> owners)
    {
        var actions = new Dictionary<uint, IQuestClearCouponAction>();
        var items = new Dictionary<(uint, int), IQuestClearCouponAction>();
        foreach (var owner in owners)
            foreach (var action in owner.Actions)
            {
                if (owner.SourceItemIds.Count == 0)
                {
                    if (!actions.TryAdd(action, owner))
                        throw new InvalidOperationException(
                            $"Stackable action {action} is owned by both {actions[action].Name} and {owner.Name}.");
                    continue;
                }
                foreach (var itemId in owner.SourceItemIds)
                    if (!items.TryAdd((action, itemId), owner))
                        throw new InvalidOperationException(
                            $"Item {itemId} on stackable action {action} is claimed by both {items[(action, itemId)].Name} and {owner.Name}.");
            }
        byAction = actions.ToFrozenDictionary();
        byItem = items.ToFrozenDictionary();
    }

    /// <summary>The owner of a code outright, for checks made before the source item is read.</summary>
    public IQuestClearCouponAction? OwnerOf(uint action) => byAction.GetValueOrDefault(action);

    /// <summary>The owner of a code for one source item: an item claim first, then the code's owner.</summary>
    public IQuestClearCouponAction? OwnerOf(uint action, int? sourceItemId) =>
        sourceItemId is { } itemId && byItem.TryGetValue((action, itemId), out var claimed) ? claimed : OwnerOf(action);

    public IEnumerable<uint> RegisteredActions => byAction.Keys.Concat(byItem.Keys.Select(key => key.Action)).Distinct();
}

internal static class QuestClearCouponActionRegistration
{
    internal static IServiceCollection AddQuestClearCouponAction<TOwner>(this IServiceCollection services)
        where TOwner : class, IQuestClearCouponAction
    {
        services.AddScoped<IQuestClearCouponAction, TOwner>();
        return services;
    }
}
