using Dfo.Server.Abstractions.DomainEvents;

namespace Dfo.Server.Abstractions.Events;

public sealed record ManagedEventConfigurationChanged(int EventId, long Revision) : IDomainEvent;
