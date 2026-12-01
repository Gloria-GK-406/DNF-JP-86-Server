using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.PrivateStore;

/// <summary>
/// A leaving seller's stall comes down: its visitors and its town area are told as when the seller closes it.
/// </summary>
/// <remarks>
/// The stall is taken down in memory only. Its goods stay in custody and are mailed back by the return task, which
/// is what protects them across a crash or a restart as well; taking them out here would make the departure a second,
/// partial owner of that return. The visitors are the sessions looking at the stall while its seller was still there.
/// </remarks>
internal sealed class PrivateStoreDepartureParticipant(IPrivateStoreDomainService stores, IPrivateStoreQueryDomainService query)
    : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralRuntime;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken) =>
        ValueTask.FromResult<ISessionDepartureAction?>(query.Find(capture.Session.CharacterId) is { } stall && stall.Owner == capture.Session
            ? new TakeDown(stores, query.VisitorsOf(capture.Session))
            : null);

    private sealed class TakeDown(IPrivateStoreDomainService stores, IReadOnlyList<SelectedSessionIdentity> visitors)
        : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            if (stores.Withdraw(context.Session) is { } stall)
                context.Notify(new PrivateStoreDepartureNotice(stall, visitors));
            return ValueTask.CompletedTask;
        }
    }
}
