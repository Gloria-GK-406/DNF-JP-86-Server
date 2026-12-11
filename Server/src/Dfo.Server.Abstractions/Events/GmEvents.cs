using Dfo.Server.Data.Events;
using Dfo.Server.Abstractions.Notifications;
namespace Dfo.Server.Abstractions.Events;
public interface IGmEventsDomainService
{
    ValueTask<ManagedEventList> ListAsync(string secret,CancellationToken ct);
    ValueTask<ManagedEventList> ChangeAsync(string secret,EventChange change,CancellationToken ct);
}
public sealed record EventsChanged(EventRefreshReason Reason) : INotification<EventsChanged>;

public abstract record EventRefreshReason
{
    private EventRefreshReason() { }

    public abstract record ManagedEventChanged(int EventId) : EventRefreshReason;
    public sealed record ConfigurationChanged(int EventId) : ManagedEventChanged(EventId);
    public sealed record ActivationChanged(int EventId) : ManagedEventChanged(EventId);
    /// <summary>An activity's own refresh; <paramref name="Kind"/> tells its participants what changed.</summary>
    public sealed record EventSignal(int EventId, string Kind) : EventRefreshReason
    {
        /// <summary>The daily reset passed and the activity's per-day state rolled over.</summary>
        public const string DayResetKind = "day-reset";
    }
}
