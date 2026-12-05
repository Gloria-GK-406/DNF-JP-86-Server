using System.Collections.Immutable;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Abstractions.World;

public sealed record KronosTicketsRefilled(CharacterId CharacterId, ImmutableArray<BusinessSlot> Slots) : IDomainEvent;
