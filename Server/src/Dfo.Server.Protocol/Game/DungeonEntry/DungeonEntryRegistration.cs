using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Dispatching;
using Dfo.Server.Application.Notifications;
using Dfo.Server.Application.World;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game;
using Dfo.Server.Protocol.Game.DungeonEntry;
using Dfo.Server.Protocol.Game.ManagedEvents;
using Dfo.Server.Protocol.Game.TownProjection;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Protocol.Game.DungeonEntry;

/// <summary>What the DungeonEntry slice registers; called once from <see cref="Dfo.Server.Protocol.ProtocolModule"/>.</summary>
internal static class DungeonEntryRegistration
{
    internal static IServiceCollection AddDungeonEntrySlice(this IServiceCollection services)
    {
        services.AddGameCmdMessageDecoder<SelectDungeonDecoder>(ClientMessageType.GameSelectDungeon);
        services.AddGameCmdMessageDecoder<MoveMapDecoder>(ClientMessageType.GameMoveMap);
        services.AddGameNotiMessageEncoder<DungeonInfoNotification, DungeonInfoEncoder>();
        services.AddGameNotiMessageEncoder<StartMapNotification, StartMapEncoder>();
        services.AddGameNotiMessageEncoder<SupportTagNotification, SupportTagEncoder>();
        services.AddGameCmdMessageEncoder<SelectDungeonRefusal, SelectDungeonRefusalEncoder>();
        services.AddScoped<DungeonEntryCoordinator>();
        services.AddProtocolCommandHandler<GameSelectDungeonCommand, bool, GameSelectDungeonCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameSelectDungeon, typeof(SelectDungeonRequest)),
            new ProtocolCommandMessageBinding(ClientMessageType.GameMirrorDungeonEntry, typeof(SelectDungeonRequest)));
        services.RegisterProtocolMessageHandler<SelectDungeonHandler, SelectDungeonRequest, GameSelectDungeonCommand>(ClientMessageType.GameSelectDungeon);
        services.RegisterProtocolMessageHandler<SelectDungeonHandler, SelectDungeonRequest, GameSelectDungeonCommand>(ClientMessageType.GameMirrorDungeonEntry);
        services.AddProtocolCommandHandler<GameMoveMapCommand, bool, GameMapLoadingCommandHandler>(
            new ProtocolCommandMessageBinding(ClientMessageType.GameMoveMap, typeof(MoveMapRequest)));
        services.RegisterProtocolMessageHandler<MoveMapHandler, MoveMapRequest, GameMoveMapCommand>(ClientMessageType.GameMoveMap);
        services.AddDungeonDeadlineSource<MoroLaboratoryDeadlineSource>();
        services.AddGameNotiMessageEncoder<ActivityNpcDisplayMessage, GameNotiStateSynchronizationEncoder<ActivityNpcDisplayMessage>>();
        services.AddManagedEventClientParticipant<ActivityTownNpcProjection>(
            new(ManagedEventClientAnchor.EntryAfterSchedules, 30),
            new(ManagedEventClientAnchor.RefreshTail, 30),
            new(ManagedEventClientAnchor.AfterTownReturn, 30),
            new(ManagedEventClientAnchor.AfterTownAreaArrival, 30));
        services.AddManagedEventClientParticipant<RoundTableQuestOfferParticipant>(
            new ManagedEventClientPlacement(ManagedEventClientAnchor.RefreshTail, 40));
        services.AddInternalCommandHandler<ScanMoroLaboratoryDefenses, IReadOnlyList<MoroLaboratoryDefenseDeadline>, MoroLaboratoryDefenseCommands>();
        services.AddInternalCommandHandler<FinishMoroLaboratoryDefense, bool, MoroLaboratoryDefenseCommands>();
        return services;
    }
}
