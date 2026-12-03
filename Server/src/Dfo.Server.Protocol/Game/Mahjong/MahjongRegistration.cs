using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.Mahjong;

internal static class MahjongRegistration
{
    internal static void AddMahjongSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<MahjongDecoder>(ClientMessageType.GameMahjongStart);
        services.AddGameCmdFamilyDecoder<MahjongDecoder>(MahjongWire.Draw, ClientMessageType.GameMahjongStart);
        services.AddGameCmdFamilyDecoder<MahjongDecoder>(MahjongWire.Discard, ClientMessageType.GameMahjongStart);
        services.RegisterProtocolMessageHandler<MahjongHandler, MahjongRequest, MahjongCommand>(ClientMessageType.GameMahjongStart);
        services.AddProtocolCommandHandler<MahjongCommand, bool, MahjongCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameMahjongStart, typeof(MahjongRequest)));
        services.AddGameCmdMessageEncoder<MahjongResponse, MahjongResponseEncoder>();
        services.AddGameNotiMessageEncoder<MahjongCountMessage, GameNotiStateSynchronizationEncoder<MahjongCountMessage>>();
        services.AddGameNotiMessageEncoder<MahjongHandMessage, GameNotiStateSynchronizationEncoder<MahjongHandMessage>>();
        services.AddNotificationHandler<MahjongMoveApplied, MahjongMoveAppliedHandler>();
        services.AddManagedEventClientParticipant<MahjongClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 55),
            new(ManagedEventClientAnchor.RefreshTail, 55),
            new(ManagedEventClientAnchor.AfterTownReturn, 55));
    }
}
