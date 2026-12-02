using Dfo.Server.Data.Game;
using Dfo.Server.Data.World;

namespace Dfo.Server.Protocol.Game.SelectCharacter;

/// <summary>What the publication step read for the participants after it: the town and duel lobby plans.</summary>
public sealed record PublishedSelectedCharacterSession(
    TownParticipantPublicationPlan? TownPresence,
    PvpLobbySynchronizationState? PvpLobby);
