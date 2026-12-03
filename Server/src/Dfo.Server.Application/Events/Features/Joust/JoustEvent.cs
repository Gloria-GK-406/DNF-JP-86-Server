using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class JoustEvent(IJoustRuleService rules)
    : IManagedEventDeclaration, IManagedEventInfoContribution, IManagedEventActivationCheck
{
    public static ManagedEventDefinition Definition { get; } = new(2365, "joust",
        new(0, "initial", false, "骑士马战大竞猜", "骑士马战", "", "", "", null, null), SupportsNewSeason: true);

    public EventInfo[] ProjectInfo(EventConfiguration c) => [Definition.DetailedInfo(c, "joust event/0/0")];

    public async ValueTask<ManagedEventAvailability> CheckAvailabilityAsync(EventConfiguration c, bool prepareState, CancellationToken ct)
    {
        var (definition, error) = await rules.DefinitionAsync(ct);
        return new(definition is null ? error ?? "骑士马战规则不可用。" : null);
    }
}
