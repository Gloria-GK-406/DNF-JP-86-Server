using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Protocol.Game.SessionDeparture;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Networking;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.PublicUpgrade;

internal static class PublicUpgradeRegistration
{
    internal static void AddPublicUpgradeSlice(this IServiceCollection services, IConfiguration configuration)
    {
        ClientMessageType[] requests =
        [
            ClientMessageType.GamePublicUpgradeOpen, ClientMessageType.GamePublicUpgradeClose,
            ClientMessageType.GamePublicUpgradeJoin, ClientMessageType.GamePublicUpgradeLeave,
            ClientMessageType.GamePublicUpgradeDonate, ClientMessageType.GamePublicUpgradeSelect,
            ClientMessageType.GamePublicUpgradeStart, ClientMessageType.GamePublicUpgradeCancel,
            ClientMessageType.GamePublicUpgradeTitle,
        ];
        foreach (var type in requests)
        {
            services.AddGameCmdMessageDecoder<PublicUpgradeDecoder>(type);
            services.RegisterProtocolMessageHandler<PublicUpgradeRequestHandler, PublicUpgradeRequest, PublicUpgradeCommand>(type);
        }
        services.AddProtocolCommandHandler<PublicUpgradeCommand, bool, PublicUpgradeCommandHandler>(
            [.. requests.Select(type => new ProtocolCommandMessageBinding(type, typeof(PublicUpgradeRequest)))]);
        services.AddGameCmdMessageEncoder<PublicUpgradeReply, PublicUpgradeReplyEncoder>();
        services.AddGameNotiMessageEncoder<PublicUpgradeNotice, PublicUpgradeNoticeEncoder>();
        services.AddNotificationHandler<PublicUpgradeArrival, PublicUpgradeArrivalHandler>();
        services.AddSingleton<PublicUpgradeProjection>();
        services.AddSessionDepartureNoticeProjection<PublicUpgradeSessionDepartureNotice, PublicUpgradeDepartureNoticeProjection>();
        if (configuration.GetValue("PublicUpgrade:Enabled", false))
        {
            services.AddScoped<PublicUpgradeSweepTask>();
            services.AddScheduledTask(new("public-upgrade.sweep", new IntervalTaskSchedule(TimeSpan.FromSeconds(1)),
                typeof(PublicUpgradeSweepTask)));
        }
    }
}
