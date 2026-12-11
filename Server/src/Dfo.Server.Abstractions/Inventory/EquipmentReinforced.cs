using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Abstractions.Inventory;

/// <summary>
/// A committed reinforcement attempt whose target still exists. Observers handle it after commit in their own
/// transaction and read the item again by <see cref="Item"/>; the levels say what this attempt reached.
/// </summary>
public sealed record EquipmentReinforced(AccountId Account, CharacterId Character, ItemIdentity Item, int ItemId,
    byte PreviousLevel, byte NewLevel, DateTimeOffset At) : IDomainEvent;
