using Dfo.Server.Data.Characters;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyCharacterSchedulePeriodSource(IEventPersistence store, IEventPeriodRuleService periods) : ILuckyCharacterPeriodSource
{
    public async ValueTask<LuckyCharacterPeriod> ReadAtAsync(DateTimeOffset at, CancellationToken cancellationToken)
    {
        var definition = LuckyCharacterEvent.Definition;
        var configuration = await store.ConfigurationAsync(definition.EventId, cancellationToken).ConfigureAwait(false)
            ?? definition.InitialConfiguration;
        return new(configuration.Revision, periods.IsActive(configuration, at)
            ? LuckyCharacterEvent.ReadJobs(configuration.Parameters) : []);
    }
}
