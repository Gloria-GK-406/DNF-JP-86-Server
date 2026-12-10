using Dfo.Server.Abstractions.DomainEvents;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.Events;

/// <summary>
/// Mails beanstalk leaves for a recommended ordinary clear, whether or not the clear paid experience. The mail is
/// keyed by run and character, and a clear pushes nothing to the client.
/// </summary>
internal sealed class BeanstalkClearSubscriber(IBeanstalkDomainService beanstalk, IEventService events)
    : ManagedEventClearProgressSubscriber<BeanstalkEvent>(events)
{
    protected override bool Accepts(DungeonClearSettled clear) => true;

    protected override async ValueTask<bool> RecordAsync(DungeonClearSettled clear, CancellationToken ct)
    {
        await beanstalk.AwardLeavesAsync(clear, ct).ConfigureAwait(false);
        return false;
    }
}
