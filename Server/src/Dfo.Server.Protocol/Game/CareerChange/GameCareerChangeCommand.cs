using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Networking;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Application.Commands;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;
using Dfo.Server.Protocol.Game.StateSynchronization;

namespace Dfo.Server.Protocol.Game.CareerChange;

public sealed record GameCareerChangeCommand(NetworkDispatchContext Dispatch, ICareerChangeRequest Input)
    : IProtocolCommand<CareerChangeResult>
{
    public IClientNetworkMessage Message => Input;
    public ProtocolFrameMetadata Frame => new ProtocolFrameMetadata.Game(Input.Metadata);
}

public sealed class GameCareerChangeCommandHandler(ISelectedSessionDomainService sessions,
    ICareerChangeDomainService careers, ISelectedCharacterCurrentViewDomainService views,
    ITownAreaDomainService town, ICommandWorkUnits units, IGameCommandOutbox outbox, TimeProvider clock)
    : ICommandHandler<GameCareerChangeCommand, CareerChangeResult>
{
    public async ValueTask<CareerChangeResult> HandleAsync(CommandExecutionContext context, GameCareerChangeCommand command,
        CancellationToken ct)
    {
        var message = command.Input;
        if (GameRequestFreshness.IsStale(message.Metadata)) return new(CareerChangeStatus.InvalidState);
        var connection = command.Dispatch.Connection;
        var isBook = message is CareerChangeBookRequest;
        var at = clock.GetUtcNow();
        var result = new CareerChangeResult(CareerChangeStatus.InvalidState);
        var session = sessions.TryGetInWorld(connection.ConnectionId, out var current) ? current : null;
        if (session is not null)
        {
            if (TryMapBookSlot(message, out var source))
                result = await units.WriteAsync(context, new("career-change", [new(session, connection, message.Metadata)]),
                    (_, token) => careers.ChangeAsync(session, message.GrowType, source, at, token), ct).ConfigureAwait(false);
            else
                result = new(CareerChangeStatus.SourceMissing);
        }

        var reply = new CareerChangeReply(isBook, result);
        if (result.Status != CareerChangeStatus.Changed || session is null)
        {
            await outbox.RegisterCmdAsync(connection.ConnectionId, reply, ct).ConfigureAwait(false);
            return result;
        }

        var view = await views.TryLoadAsync(session, ct).ConfigureAwait(false);
        if (view is null) return result;

        var equipment = view.CharacterInventory.Containers
            .SingleOrDefault(container => container.ContainerType == InventoryContainerType.Equipment)?.Items ?? [];
        var appearance = new CurrentUserStateMessage(view.Character, view.CharacterEntry.Public,
            equipment, view.CharacterEntry.Features.Pets);
        var person = view.CharacterEntry;
        var frames = new List<IGameServerMessage>
        {
            appearance,
            new ExtendedUserStateMessage(view.Character, person.Public, person.Skills, equipment, at),
            new SkillStateMessage(person.Skills),
            new SkillPointSlotStateMessage(person.Skills.SkillPointSlots),
            new AvailableQuestListMessage(view.Character.Progression.Level, view.World.Content.AvailableQuests),
            new AcceptedQuestProgressMessage([.. person.Quests.ActiveQuests.OrderBy(quest => quest.Slot)
                .Select(quest => new AcceptedQuestProgressState(checked((ushort)quest.QuestId), unchecked((uint)quest.TriggerValue)))]),
            new QuestVisibilityMessage(person.Quests.VisibilityFlags),
        };
        if (result.GoldAfter is { } gold) frames.Add(GameInventoryDelivery.CarriedGoldNotification(gold, at));
        if (result.Debits is { } debits)
        {
            foreach (var debit in debits)
            {
                var slot = A21InventoryLayout.ToGameSlot(debit.Cost.Slot);
                frames.Add(debit.Remaining is { } remaining
                    ? GameInventoryDelivery.Notification(new(slot.Space, [new(null, slot.Index, remaining)], at))
                    : GameInventoryDelivery.ClearedSlotNotification(slot.Space, slot.Index, at));
            }
        }
        // The native ACK refreshes both pages using the career already installed on the local actor.
        frames.Add(reply);
        await outbox.RegisterExplicitAsync(connection.ConnectionId, new(frames, Observers(session, appearance)), ct).ConfigureAwait(false);
        return result;
    }

    private IReadOnlyList<GameExplicitMessageTarget> Observers(SelectedSessionIdentity session, CurrentUserStateMessage appearance)
    {
        if (town.Find(session.CharacterId) is not { } member || member.Session != session
            || town.Find(member.Area) is not { } area)
            return [];
        return [.. area.VisibleTo(session.CharacterId)
            .Where(observer => observer.Session != session && sessions.IsInWorld(observer.Session))
            .Select(observer => new GameExplicitMessageTarget(observer.Session.ConnectionId, [appearance]))];
    }

    private static bool TryMapBookSlot(ICareerChangeRequest message, out BusinessSlot? source)
    {
        source = null;
        if (message is not CareerChangeBookRequest book) return true;
        try
        {
            source = A21InventoryLayout.ToBusinessSlot(new(InventoryContainerType.Main, book.Slot));
            return true;
        }
        catch (InventorySlotMappingException)
        {
            return false;
        }
    }
}
