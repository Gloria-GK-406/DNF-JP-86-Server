using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.RoundTableEntrance;

/// <summary>What the RoundTable entrance activity registers on the client side; called once from <see cref="Dfo.Server.Protocol.ProtocolModule"/>.</summary>
internal static class RoundTableEntranceSlice
{
    internal static IServiceCollection AddRoundTableEntranceSlice(this IServiceCollection services)
    {
        services.AddManagedEventClientParticipant<RoundTableEntranceQuestOfferParticipant>(
            new ManagedEventClientPlacement(ManagedEventClientAnchor.RefreshTail, 40));
        return services;
    }
}
