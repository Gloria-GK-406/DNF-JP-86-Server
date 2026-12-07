using System.Collections.Immutable;
using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;

namespace Dfo.Server.Abstractions.Inventory;

public sealed record ItemDeliveryCommitted(CharacterId Character, ImmutableArray<BusinessSlot> Slots, string? Message)
    : IDomainEvent;
