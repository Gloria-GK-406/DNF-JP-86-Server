using Dfo.Server.Protocol.Game.QuestClearCoupon;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.SelectCharacter.Entry;
using Dfo.Server.Protocol.Game.StateSynchronization;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.GrowthEquipment;

internal static class GrowthEquipmentRegistration
{
    internal static IServiceCollection AddGrowthEquipmentSlice(this IServiceCollection services)
    {
        services.AddQuestClearCouponAction<GrowthWeaponDurationCoupon>();
        services.AddManagedEventClientParticipant<GrowthEquipmentClientParticipant>(
            new(ManagedEventClientAnchor.EntryBeforeCharacter, 10), new(ManagedEventClientAnchor.EntryAfterInformation, 30),
            new(ManagedEventClientAnchor.RefreshAfterInformation, 30), new(ManagedEventClientAnchor.AfterTownReturn, 35),
            new(ManagedEventClientAnchor.AfterTownAreaArrival, 35));
        services.AddSessionEntryParticipant<GrowthEquipmentLoginParticipant>();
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
