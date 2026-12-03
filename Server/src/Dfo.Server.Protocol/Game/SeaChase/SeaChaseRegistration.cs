using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.SeaChase;

internal static class SeaChaseRegistration
{
    internal static IServiceCollection AddSeaChaseSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<SeaChaseResultDecoder>(ClientMessageType.GameSeaChaseResult);
        services.RegisterTelemetryMessageHandler<SeaChaseResultHandler>(ClientMessageType.GameSeaChaseResult);
        return services;
    }
}
