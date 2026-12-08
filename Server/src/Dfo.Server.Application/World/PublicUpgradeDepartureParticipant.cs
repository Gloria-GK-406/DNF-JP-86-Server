using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.World;

/// <summary>Ends the exact leaving session's public upgrade room or spectator membership.</summary>
internal sealed class PublicUpgradeDepartureParticipant(IPublicUpgradeRoomDomainService rooms,
    ITownAreaDomainService towns, ISelectedSessionDomainService sessions) : ISessionDepartureParticipant
{
    public SessionDepartureSlot Slot => SessionDepartureSlots.GeneralRuntime;

    public ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken)
    {
        var actor = capture.Session;
        if (!rooms.Enabled || rooms.Find(actor) is not { } room)
            return ValueTask.FromResult<ISessionDepartureAction?>(null);
        SelectedSessionIdentity[] audience = room.Host.Session == actor
            ? [.. TownPeers.Of(towns, sessions, room.Host.Area, actor)]
            : [];
        return ValueTask.FromResult<ISessionDepartureAction?>(new Leave(rooms, audience));
    }

    private sealed class Leave(IPublicUpgradeRoomDomainService rooms, IReadOnlyList<SelectedSessionIdentity> audience)
        : ISessionDepartureAction
    {
        public ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken)
        {
            if (rooms.Leave(context.Session) is { } departure)
                context.Notify(new PublicUpgradeSessionDepartureNotice(departure, audience));
            return ValueTask.CompletedTask;
        }
    }
}
