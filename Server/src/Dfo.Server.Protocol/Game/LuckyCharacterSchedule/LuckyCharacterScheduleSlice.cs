using Dfo.Server.Protocol.Game.ManagedEvents;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.LuckyCharacterSchedule;

/// <summary>What the lucky character schedule registers on the client side; called once from <see cref="Dfo.Server.Protocol.ProtocolModule"/>.</summary>
internal static class LuckyCharacterScheduleSlice
{
    internal static IServiceCollection AddLuckyCharacterScheduleSlice(this IServiceCollection services)
    {
        services.AddManagedEventClientParticipant<LuckyCharacterScheduleRefreshParticipant>(
            new ManagedEventClientPlacement(ManagedEventClientAnchor.RefreshTail, 20));
        return services;
    }
}
