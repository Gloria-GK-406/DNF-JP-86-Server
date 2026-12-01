namespace Dfo.Server.Data.Characters;

public sealed record MercenaryRosterEntry(int CharacterId, byte[] Name, byte State, int RemainingSeconds,
    byte Area, byte Period);

public sealed record MercenaryAssignment(int CharacterId, int Level, byte Area, byte Period,
    long StartedAt, long EndsAt, int BaseSeconds, double Multiplier);

public sealed record MercenarySettlement(byte State, int ItemId, bool HasReward);
