using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.MercenaryInfo;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.MercenaryInfo;

/// <summary>What the MercenaryInfo slice registers; called once from <see cref="Dfo.Server.Protocol.ProtocolModule"/>.</summary>
internal static class MercenaryInfoRegistration
{
    internal static IServiceCollection AddMercenaryInfoSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<MercenaryInfoMessageDecoder>(ClientMessageType.GameMercenaryInfo);
        services.AddGameCmdMessageEncoder<MercenaryInfoResponse, MercenaryInfoResponseEncoder>();
        services.AddProtocolCommandHandler<GameMercenaryInfoCommand, bool, GameMercenaryInfoCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameMercenaryInfo, typeof(MercenaryInfoRequest)));
        services.RegisterProtocolMessageHandler<MercenaryInfoHandler, MercenaryInfoRequest, GameMercenaryInfoCommand>(ClientMessageType.GameMercenaryInfo);
        services.AddGameCmdMessageDecoder<MercenaryDispatchDecoder>(ClientMessageType.GameMercenaryDispatch);
        services.AddGameCmdMessageEncoder<MercenaryDispatchResponse, MercenaryDispatchEncoder>();
        services.AddProtocolCommandHandler<GameMercenaryDispatchCommand, bool, GameMercenaryDispatchCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameMercenaryDispatch, typeof(MercenaryDispatchRequest)));
        services.RegisterProtocolMessageHandler<MercenaryDispatchHandler, MercenaryDispatchRequest, GameMercenaryDispatchCommand>(
            ClientMessageType.GameMercenaryDispatch);
        services.AddGameCmdMessageDecoder<MercenaryReturnDecoder>(ClientMessageType.GameMercenaryReturn);
        services.AddGameCmdMessageEncoder<MercenaryReturnResponse, MercenaryReturnEncoder>();
        services.AddProtocolCommandHandler<GameMercenaryReturnCommand, bool, GameMercenaryReturnCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameMercenaryReturn, typeof(MercenaryReturnRequest)));
        services.RegisterProtocolMessageHandler<MercenaryReturnHandler, MercenaryReturnRequest, GameMercenaryReturnCommand>(
            ClientMessageType.GameMercenaryReturn);
        return services;
    }
}
