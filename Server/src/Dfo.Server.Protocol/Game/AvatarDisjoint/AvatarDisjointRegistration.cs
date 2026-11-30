using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.AvatarDisjoint;

internal static class AvatarDisjointRegistration
{
    internal static IServiceCollection AddAvatarDisjointSlice(this IServiceCollection services)
    {
        services.AddNotificationHandler<AvatarDisjointCompleted, AvatarDisjointCompletedHandler>();
        services.AddGameCmdMessageDecoder<AvatarDisjointDecoder>(ClientMessageType.GameAvatarDisjoint);
        services.AddGameCmdMessageEncoder<AvatarDisjointResponse, AvatarDisjointEncoder>();
        services.AddProtocolCommandHandler<GameAvatarDisjointCommand, AvatarDisjointResult, GameAvatarDisjointCommandHandler>(
            [CommandRegistrationExit.CommittedReplayCurrentStateBatch],
            new ProtocolCommandMessageBinding(ClientMessageType.GameAvatarDisjoint, typeof(AvatarDisjointRequest)));
        services.RegisterProtocolMessageHandler<AvatarDisjointHandler, AvatarDisjointRequest, GameAvatarDisjointCommand>(
            ClientMessageType.GameAvatarDisjoint);
        return services;
    }
}
