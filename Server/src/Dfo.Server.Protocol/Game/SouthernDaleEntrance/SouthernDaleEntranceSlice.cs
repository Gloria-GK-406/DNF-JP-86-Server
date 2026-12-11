using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.SouthernDaleEntrance;

/// <summary>What the SouthernDale entrance activity registers on the client side; called once from <see cref="Dfo.Server.Protocol.ProtocolModule"/>.</summary>
internal static class SouthernDaleEntranceSlice
{
    internal static IServiceCollection AddSouthernDaleEntranceSlice(this IServiceCollection services)
    {
        services.AddManagedEventClientParticipant<SouthernDaleEntranceQuestOfferParticipant>(
            new ManagedEventClientPlacement(ManagedEventClientAnchor.RefreshTail, 10));
        return services;
    }
}
