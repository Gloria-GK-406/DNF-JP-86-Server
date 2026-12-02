using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.OnlineUsers;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Application.Commands;
using Dfo.Server.Application.Sessions;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Channel;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Game;
using Dfo.Server.Data.Networking;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.SelectCharacter;

public sealed record PublishedSelectedCharacterSession(
    TownParticipantPublicationPlan? TownPresence,
    PvpLobbySynchronizationState? PvpLobby);


public sealed record SelectedCharacterPvpPublication(PvpParticipantPublicationPlan Publication);


public sealed record SynchronizedSelectedCharacterQuests(
    SelectCharacterQuestSynchronization? Change);


public sealed record RevivedSelectedCharacterPet(SelectCharacterPetRevival? Change);
