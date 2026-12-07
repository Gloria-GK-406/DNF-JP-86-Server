using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.Mail;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Mail;

namespace Dfo.Server.Application.Mail;

internal static class ItemRewardMail
{
    internal static async ValueTask<IReadOnlyList<long>> SendAsync(IMailboxDomainService mailbox, CharacterId character,
        string subject, string body, IReadOnlyList<ItemRecord> items, ItemDeliveryOptions? options, bool sendEmpty,
        CancellationToken ct)
    {
        var ids = new List<long>();
        var gold = options?.MailGold ?? 0;
        var offset = 0;
        while (offset < items.Count || gold > 0 || sendEmpty && ids.Count == 0)
        {
            var batch = items.Skip(offset).Take(10).ToArray();
            var builder = MailBuilder.FromSystem(character).WithText(subject, body);
            if (options is not null)
            {
                builder.WithDeliveryKey(options.MailDeliveryKey);
                if ((options.MailExpiresAt ?? options.ExpiresAt) is { } expires) builder.ExpiresAt(expires);
            }
            var attachments = new List<PreparedMailAttachment>();
            foreach (var item in batch)
            {
                if (item.IsPile)
                {
                    builder.AddStackable(item.ItemId, item.Count);
                    attachments.Add(new(new MailAsset.Stackable(item.ItemId, item.Count), [item]));
                }
                else
                {
                    var uid = item.ItemUid ?? throw new InvalidDataException("Reward instance has no identity.");
                    builder.AddEquipment(uid);
                    attachments.Add(new(new MailAsset.Equipment(uid), [item]));
                }
            }
            offset += batch.Length;
            if (gold > 0)
            {
                builder.AddGold(gold);
                attachments.Add(new(new MailAsset.Gold(gold)));
                gold = 0;
            }
            ids.Add((await mailbox.SendPreparedAsync(builder.Build(), attachments, ct).ConfigureAwait(false)).MailId);
        }
        return ids;
    }
}
