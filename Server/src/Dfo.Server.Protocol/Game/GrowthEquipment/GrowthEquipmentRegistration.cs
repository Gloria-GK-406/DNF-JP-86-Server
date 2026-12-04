using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.GrowthEquipment;

internal static class GrowthEquipmentRegistration
{
    internal static IServiceCollection AddGrowthEquipmentSlice(this IServiceCollection services)
    {
        services.AddManagedEventClientParticipant<GrowthEquipmentClientParticipant>(
            new(ManagedEventClientAnchor.EntryAfterInformation, 20), new(ManagedEventClientAnchor.RefreshAfterInformation, 20));
        services.RegisterProtocolMessageHandler<GrowthEquipmentHandler, GrowthEquipmentRequest, GameGrowthEquipmentCommand>(
            ClientMessageType.GameGrowthEquipment);
        services.AddProtocolCommandHandler<GameGrowthEquipmentCommand, bool, GameGrowthEquipmentCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameGrowthEquipment, typeof(GrowthEquipmentRequest)));
        services.AddGameCmdMessageDecoder<GrowthEquipmentDecoder>(ClientMessageType.GameGrowthEquipment);
        services.AddGameCmdMessageEncoder<GrowthEquipmentAcknowledgement, GameCmdStateSynchronizationEncoder<GrowthEquipmentAcknowledgement>>();
        services.AddGameNotiMessageEncoder<GrowthEquipmentStateMessage, GameNotiStateSynchronizationEncoder<GrowthEquipmentStateMessage>>();
        return services;
    }
}
