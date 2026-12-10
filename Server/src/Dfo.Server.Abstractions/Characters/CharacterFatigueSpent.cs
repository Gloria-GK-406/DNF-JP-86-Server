using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Abstractions.Characters;

/// <summary>A positive debit applied to the ledger in the current business transaction.</summary>
public sealed record CharacterFatigueSpent(CharacterId Character, DateTimeOffset At, int Points) : IDomainEvent;
