using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Application.Scheduling;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SessionDeparture;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.StreetAssault;

internal static class StreetAssaultBattleRegistration
{
    internal static void AddStreetAssaultBattleSlice(this IServiceCollection services, IConfiguration configuration)
    {
        var enabled = bool.TryParse(configuration[IStreetAssaultBattleDomainService.ProbeSetting], out var battles) && battles;
        services.AddSingleton(StreetAssaultTownFlagProbes.From(configuration));
        // A singleton so the departure's projection, which the one delivery holds, can project a battle's end too.
        services.AddSingleton<StreetAssaultBattleProjection>();
        // Registered whatever the probe: with it off no battle is ever opened, so none ends in a departure.
        services.AddSessionDepartureNoticeProjection<StreetAssaultBattleDepartureNotice, StreetAssaultBattleDepartureNoticeProjection>();
        services.AddSingleton<StreetAssaultResultNotices>();
        services.AddSingleton<StreetAssaultTownFlags>();
        services.AddSingleton<IStreetAssaultTownObservationQueryDomainService>(provider => provider.GetRequiredService<StreetAssaultTownFlags>());
        services.AddNotificationHandler<StreetAssaultParticipantFrames, StreetAssaultParticipantFramesHandler>();
        services.AddNotificationHandler<StreetAssaultFlagChanged, StreetAssaultFlagChangedHandler>();
        services.AddNotificationHandler<StreetAssaultObserverHealthChanged, StreetAssaultObserverHealthChangedHandler>();
        services.AddGameNotiMessageEncoder<StreetAssaultOpened, StreetAssaultOpenedEncoder>();
        services.AddGameNotiMessageEncoder<StreetAssaultLoaded, StreetAssaultLoadedEncoder>();
        services.AddGameNotiMessageEncoder<StreetAssaultStarted, StreetAssaultStartedEncoder>();
        services.AddGameNotiMessageEncoder<StreetAssaultFallen, StreetAssaultFallenEncoder>();
        services.AddGameNotiMessageEncoder<StreetAssaultEnded, StreetAssaultEndedEncoder>();
        services.AddGameNotiMessageEncoder<StreetAssaultTownFlag, StreetAssaultTownFlagEncoder>();
        services.AddGameNotiMessageEncoder<StreetAssaultTownHealth, StreetAssaultTownHealthEncoder>();
        services.AddGameNotiMessageEncoder<StreetAssaultClosed, StreetAssaultClosedEncoder>();

        services.AddGameCmdMessageDecoder<StreetAssaultLoadDecoder>(ClientMessageType.GameStreetAssaultLoad);
        services.AddGameCmdMessageDecoder<StreetAssaultDeathDecoder>(ClientMessageType.GameStreetAssaultDeath);
        services.AddGameCmdMessageDecoder<StreetAssaultHealthDecoder>(ClientMessageType.GameStreetAssaultHealth);
        services.AddGameCmdMessageDecoder<StreetAssaultLeaveDecoder>(ClientMessageType.GameStreetAssaultLeave);
        services.AddGameCmdMessageDecoder<StreetAssaultReturnedDecoder>(ClientMessageType.GameStreetAssaultReturned);
        services.AddProtocolCommandHandler<GameStreetAssaultCommand, bool, GameStreetAssaultCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameStreetAssaultLoad, typeof(StreetAssaultReport)),
            new ProtocolCommandMessageBinding(ClientMessageType.GameStreetAssaultDeath, typeof(StreetAssaultReport)),
            new ProtocolCommandMessageBinding(ClientMessageType.GameStreetAssaultHealth, typeof(StreetAssaultReport)),
            new ProtocolCommandMessageBinding(ClientMessageType.GameStreetAssaultLeave, typeof(StreetAssaultReport)),
            new ProtocolCommandMessageBinding(ClientMessageType.GameStreetAssaultReturned, typeof(StreetAssaultReport)));
        services.RegisterProtocolMessageHandler<StreetAssaultReportHandler, StreetAssaultReport, GameStreetAssaultCommand>(ClientMessageType.GameStreetAssaultLoad);
        services.RegisterProtocolMessageHandler<StreetAssaultReportHandler, StreetAssaultReport, GameStreetAssaultCommand>(ClientMessageType.GameStreetAssaultDeath);
        services.RegisterProtocolMessageHandler<StreetAssaultReportHandler, StreetAssaultReport, GameStreetAssaultCommand>(ClientMessageType.GameStreetAssaultHealth);
        services.RegisterProtocolMessageHandler<StreetAssaultReportHandler, StreetAssaultReport, GameStreetAssaultCommand>(ClientMessageType.GameStreetAssaultLeave);
        services.RegisterProtocolMessageHandler<StreetAssaultReportHandler, StreetAssaultReport, GameStreetAssaultCommand>(ClientMessageType.GameStreetAssaultReturned);

        if (enabled)
        {
            services.AddScoped<StreetAssaultBattleExpiryTask>();
            services.AddScheduledTask(new("street-assault.battle-expiry",
                new IntervalTaskSchedule(TimeSpan.FromSeconds(1)), typeof(StreetAssaultBattleExpiryTask)));
        }
    }
}
