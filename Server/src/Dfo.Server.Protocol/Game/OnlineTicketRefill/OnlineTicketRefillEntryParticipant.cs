using System.Collections.Immutable;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.OnlineTicketRefill;

/// <summary>Runs every registered online ticket refill once the selected character is published.</summary>
/// <remarks>
/// Selection can straddle 06:00 while the scheduled snapshot sees it as unpublished. Recheck the current period
/// after publication using the same durable ticket claim. Each registration is a step in a unit of its own, named
/// by the registration, in the registrations' selection order; a refill answering false does not stop the ones
/// after it, a refill that fails does.
/// </remarks>
internal sealed class OnlineTicketRefillEntryParticipant : ISessionEntryParticipant
{
    private readonly ImmutableArray<OnlineTicketRefillRegistration> refills;

    public OnlineTicketRefillEntryParticipant(IEnumerable<OnlineTicketRefillRegistration> refills)
    {
        this.refills = refills.OrderBy(refill => refill.SelectionOrder).ToImmutableArray();
        if (this.refills.Select(refill => refill.SelectionOrder).Distinct().Count() != this.refills.Length)
            throw new InvalidOperationException("Selected-character ticket refill orders must be unique.");
    }

    public SessionEntrySlot Slot => SessionEntrySlots.TicketRefill;

    public ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken)
    {
        foreach (var refill in refills)
            context.Then(new Refill(refill));
        return ValueTask.CompletedTask;
    }

    private sealed class Refill(OnlineTicketRefillRegistration registration) : ISessionEntryStep
    {
        public string UnitName => registration.SelectionWorkUnitName;

        public async ValueTask EnterAsync(ISessionEntryContext context, CancellationToken cancellationToken) =>
            _ = await registration.Service.RefillOnlineTicketAsync(context.Session, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>What the online ticket refill slice registers; called once from <see cref="Dfo.Server.Protocol.ProtocolModule"/>.</summary>
internal static class OnlineTicketRefillProtocolRegistration
{
    internal static IServiceCollection AddOnlineTicketRefillSlice(this IServiceCollection services)
    {
        services.AddDomainSubscriber<KronosTicketsRefilled, KronosTicketNotificationSubscriber>(
            "kronos.ticket-notifications", DomainEventDeliveryPolicy.LiveOnly);
        services.AddNotificationHandler<TicketRefillInventoryRefresh, TicketRefillInventoryRefreshHandler>();
        return services.AddSessionEntryParticipant<OnlineTicketRefillEntryParticipant>();
    }
}
