using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.MarriageTravel;

internal static class MarriageTravelRegistration
{
    internal static IServiceCollection AddMarriageTravelSlice(this IServiceCollection services)
    {
        const ClientMessageType locate = ClientMessageType.GameCheckMoveToPartner;
        const ClientMessageType travel = ClientMessageType.GameMoveToPartner;
        services.AddGameCmdMessageDecoder<SpouseLocationDecoder>(locate);
        services.AddGameCmdMessageDecoder<SpouseTravelDecoder>(travel);
        services.AddGameCmdMessageEncoder<SpouseLocationReply, SpouseLocationEncoder>();
        services.AddProtocolCommandHandler<SpouseLocationCommand, bool, MarriageTravelCommandHandler>(
            new ProtocolCommandMessageBinding(locate, typeof(SpouseLocationRequest)));
        services.AddProtocolCommandHandler<SpouseTravelCommand, bool, MarriageTravelCommandHandler>(
            new ProtocolCommandMessageBinding(travel, typeof(SpouseTravelRequest)));
        services.RegisterProtocolMessageHandler<SpouseLocationHandler, SpouseLocationRequest, SpouseLocationCommand>(locate);
        services.RegisterProtocolMessageHandler<SpouseTravelHandler, SpouseTravelRequest, SpouseTravelCommand>(travel);
        return services;
    }
}
