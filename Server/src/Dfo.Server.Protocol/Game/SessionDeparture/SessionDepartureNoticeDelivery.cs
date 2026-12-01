using System.Collections.Frozen;
using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Sessions.Lifecycle;

namespace Dfo.Server.Protocol.Game.SessionDeparture;

/// <summary>Turns every notice of one departure notice type into its frames.</summary>
/// <remarks>
/// Registered by the protocol slice that owns those frames, through
/// <see cref="SessionDepartureRegistration.AddSessionDepartureNoticeProjection{TNotice, TProjection}"/>. It registers
/// what it projects in the running job and does nothing else: no transaction, no domain change.
/// </remarks>
internal interface ISessionDepartureNoticeProjection
{
    /// <summary>The exact notice type this projection owns; one projection per type.</summary>
    Type NoticeType { get; }

    SessionDepartureNoticeSegment Segment { get; }

    /// <param name="notices">Every notice of <see cref="NoticeType"/> the departure handed over, in order; never empty.</param>
    ValueTask ProjectAsync(IReadOnlyList<ISessionDepartureNotice> notices, CancellationToken cancellationToken);
}

/// <summary>A projection typed by the notice it owns.</summary>
internal abstract class SessionDepartureNoticeProjection<TNotice> : ISessionDepartureNoticeProjection
    where TNotice : ISessionDepartureNotice
{
    public Type NoticeType => typeof(TNotice);

    public abstract SessionDepartureNoticeSegment Segment { get; }

    /// <param name="notices">Every notice of this type the departure handed over, in order; never empty.</param>
    protected abstract ValueTask ProjectAsync(IReadOnlyList<TNotice> notices, CancellationToken cancellationToken);

    ValueTask ISessionDepartureNoticeProjection.ProjectAsync(
        IReadOnlyList<ISessionDepartureNotice> notices, CancellationToken cancellationToken) =>
        ProjectAsync([.. notices.Cast<TNotice>()], cancellationToken);
}

/// <summary>The one delivery of a departure's notices: one ordered group, segment by segment.</summary>
/// <remarks>
/// The order is the segments', not the order the participants ran in: the coordinator settles domains in the
/// order their state depends on, and the client is told in the order it has always been told. Within a segment
/// projections run in their registration order, each once with all the notices of its type.
/// </remarks>
internal sealed class SessionDepartureNoticeDelivery : ISessionDepartureNoticeDelivery
{
    private readonly FrozenDictionary<Type, ISessionDepartureNoticeProjection> byNotice;
    private readonly IReadOnlyList<ISessionDepartureNoticeProjection> inOrder;
    private readonly IOutboundOrdering ordering;

    public SessionDepartureNoticeDelivery(IEnumerable<ISessionDepartureNoticeProjection> projections, IOutboundOrdering ordering)
    {
        var listed = projections.ToArray();
        foreach (var projection in listed)
        {
            if (OrderOf(projection.Segment) < 0)
                throw new InvalidOperationException(
                    $"Session departure projection '{projection.GetType().FullName}' names segment '{projection.Segment?.Name}', " +
                    $"which is not one of {nameof(SessionDepartureNoticeSegments)}.{nameof(SessionDepartureNoticeSegments.Ordered)}.");
        }

        var duplicate = listed.GroupBy(projection => projection.NoticeType).FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
            throw new InvalidOperationException(
                $"Session departure notice '{duplicate.Key.FullName}' has more than one projection: " +
                string.Join(", ", duplicate.Select(projection => projection.GetType().Name)) + ".");

        byNotice = listed.ToFrozenDictionary(projection => projection.NoticeType);
        // OrderBy is stable: registration order stands within a segment.
        inOrder = [.. listed.OrderBy(projection => OrderOf(projection.Segment))];
        this.ordering = ordering;
    }

    public async ValueTask DeliverAsync(IReadOnlyList<ISessionDepartureNotice> notices, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notices);
        if (notices.Count == 0) return;
        // Every type is checked before anything is registered: a notice nobody projects is a programming error,
        // and announcing half a departure would hide it.
        foreach (var notice in notices)
        {
            ArgumentNullException.ThrowIfNull(notice, nameof(notices));
            if (!byNotice.ContainsKey(notice.GetType()))
                throw new InvalidOperationException(
                    $"No projection is registered for session departure notice '{notice.GetType().FullName}'.");
        }

        var owner = SessionDepartureNoticeSegments.Ordered[0];
        var ownerHasNotices = notices.Any(notice => ReferenceEquals(byNotice[notice.GetType()].Segment, owner));
        // XO-5 / DR-10: a failed Required owner delivery skips everything registered after it in this group.
        using var order = ordering.Begin("XO-5 session cleanup",
            ownerHasNotices ? OutboundDelivery.Required : OutboundDelivery.BestEffort);
        foreach (var projection in inOrder)
        {
            if (!ReferenceEquals(projection.Segment, owner)) order.Delivery = OutboundDelivery.BestEffort;
            ISessionDepartureNotice[] owned = [.. notices.Where(notice => notice.GetType() == projection.NoticeType)];
            if (owned.Length > 0)
                await projection.ProjectAsync(owned, cancellationToken).ConfigureAwait(false);
        }
    }

    private static int OrderOf(SessionDepartureNoticeSegment? segment)
    {
        var ordered = SessionDepartureNoticeSegments.Ordered;
        for (var index = 0; index < ordered.Count; index++)
            if (ReferenceEquals(ordered[index], segment)) return index;
        return -1;
    }
}
