using Dfo.Server.Data.Events;
using Dfo.Server.Abstractions.Notifications;
namespace Dfo.Server.Abstractions.Events;
public interface IGmEventsDomainService
{
    ValueTask<ManagedEventList> ListAsync(string secret,CancellationToken ct);
    ValueTask<WeeklyAttendanceSettings> WeeklyAttendanceSettingsAsync(string secret,CancellationToken ct);
    ValueTask<ManagedEventList> ChangeAsync(string secret,EventChange change,CancellationToken ct);
}
public sealed record EventsChanged(EventRefreshReason Reason) : INotification<EventsChanged>;

public abstract record EventRefreshReason
{
    private EventRefreshReason() { }

    public abstract record ActivityChanged(int EventId) : EventRefreshReason;
    public sealed record ConfigurationChanged(int EventId) : ActivityChanged(EventId);
    public sealed record ActivationChanged(int EventId) : ActivityChanged(EventId);
    public sealed record DungeonClear : EventRefreshReason;
    public sealed record AttendanceClaim : EventRefreshReason;
}
