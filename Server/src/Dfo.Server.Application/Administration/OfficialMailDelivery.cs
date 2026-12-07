using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.Administration;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Administration;

/// <summary>One delivered system mail: its ID and the UIDs of the equipment created for it.</summary>
internal sealed record OfficialMailDelivered(long MailId, int[] EquipmentUids);

/// <summary>
/// Adapts prepared GM and portal mail to the shared reward delivery and its audit receipt.
/// </summary>
internal sealed class OfficialMailDelivery(IItemDeliveryDomainService delivery)
{
    /// <summary>How long a delivered official mail stays in the mailbox.</summary>
    internal static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    internal async ValueTask<OfficialMailDelivered> DeliverAsync(AccountId account, CharacterId recipient, string title, string body,
        IReadOnlyList<GmMailPreparedItem> grants, int gold, DateTimeOffset expiresAt, CancellationToken token)
    {
        var mailed = await delivery.GrantByMailAsync(account, recipient,
            grants.Select(grant => new ItemDeliveryGrant(grant.Requested.ItemId, grant.Requested.Count, grant.Snapshot)).ToArray(),
            title, token, new() { MailBody = body, MailGold = gold, MailExpiresAt = expiresAt, AllowEmptyMail = true }).ConfigureAwait(false);
        return new(mailed.MailIds.Single(), [.. mailed.MailedItems.Where(item => item.ItemUid is not null).Select(item => item.ItemUid!.Value.Value)]);
    }
}
