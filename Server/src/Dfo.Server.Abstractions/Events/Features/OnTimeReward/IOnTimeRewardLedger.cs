namespace Dfo.Server.Abstractions.Events;

public interface IOnTimeRewardLedger
{
    /// <summary>Claims this occurrence inside the same write transaction as all its rewards.</summary>
    ValueTask<bool> TryRecordAsync(DateTimeOffset scheduledAt, int recipientCount, CancellationToken cancellationToken);
}
