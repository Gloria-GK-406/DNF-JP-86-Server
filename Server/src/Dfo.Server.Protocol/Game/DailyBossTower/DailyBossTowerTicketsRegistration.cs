using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.DomainEvents;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.DailyBossTower;

internal static class DailyBossTowerTicketsRegistration
{
    internal static IServiceCollection AddDailyBossTowerTicketsSlice(this IServiceCollection services)
    {
        const ClientMessageType type = ClientMessageType.GameDailyBossTowerTicketClaim;
        services.RegisterProtocolMessageHandler<DailyBossTowerTicketClaimHandler, DailyBossTowerTicketClaimRequest, GameDailyBossTowerTicketClaimCommand>(type);
        services.AddProtocolCommandHandler<GameDailyBossTowerTicketClaimCommand, bool, GameDailyBossTowerTicketClaimHandler>(
            new ProtocolCommandMessageBinding(type, typeof(DailyBossTowerTicketClaimRequest)));
        services.AddGameCmdMessageDecoder<DailyBossTowerTicketClaimDecoder>(type);
        services.AddGameCmdMessageEncoder<DailyBossTowerTicketClaimResponse, DailyBossTowerTicketClaimEncoder>();
        services.AddGameNotiMessageEncoder<DailyBossTowerTicketProgressMessage, GameNotiStateSynchronizationEncoder<DailyBossTowerTicketProgressMessage>>();
        services.AddManagedEventClientParticipant<DailyBossTowerTicketClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 25),
            new(ManagedEventClientAnchor.RefreshAfterInformation, 25),
            new(ManagedEventClientAnchor.AfterTownReturn, 25));
        services.AddDomainSubscriber<DailyBossTowerTicketProgressChanged, DailyBossTowerTicketProgressSubscriber>(
            "daily-boss-tower.ticket-progress", DomainEventDeliveryPolicy.LiveOnly);
        services.AddNotificationHandler<DailyBossTowerTicketUpdate, DailyBossTowerTicketUpdateHandler>();
        return services;
    }
}
