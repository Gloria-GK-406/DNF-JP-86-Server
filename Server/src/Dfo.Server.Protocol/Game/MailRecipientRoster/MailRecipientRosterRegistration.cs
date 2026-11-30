using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.MailRecipientRoster;

internal static class MailRecipientRosterRegistration
{
    internal static IServiceCollection AddMailRecipientRosterSlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<MailRecipientRosterDecoder>(ClientMessageType.GameMailRecipientRoster);
        services.AddGameNotiMessageEncoder<MailRecipientRosterNotice, MailRecipientRosterNoticeEncoder>();
        services.AddProtocolCommandHandler<GameMailRecipientRosterCommand, bool, GameMailRecipientRosterCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameMailRecipientRoster, typeof(MailRecipientRosterRequest)));
        services.RegisterProtocolMessageHandler<MailRecipientRosterHandler, MailRecipientRosterRequest, GameMailRecipientRosterCommand>(
            ClientMessageType.GameMailRecipientRoster);
        return services;
    }
}
