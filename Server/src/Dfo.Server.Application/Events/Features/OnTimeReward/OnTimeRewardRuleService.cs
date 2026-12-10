using Dfo.Server.Data.Mail;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Events;

internal sealed class OnTimeRewardRuleService
{
    private readonly MailAsset.Gold? gold;
    private readonly MailAsset.Stackable? item;

    private OnTimeRewardRuleService(MailAsset.Gold? gold, MailAsset.Stackable? item) =>
        (this.gold, this.item) = (gold, item);

    internal static OnTimeRewardRuleService ReadSettings(IConfiguration settings)
    {
        var gold = settings.GetValue("Gold", 10_000);
        var item = settings.GetValue<int>("ItemId");
        var count = settings.GetValue<int>("ItemCount");
        if (gold < 0 || item < 0 || count < 0 || (item == 0) != (count == 0) || gold == 0 && item == 0)
            throw new ArgumentException("OnTimeReward requires positive Gold or both a positive ItemId and ItemCount.");

        return new(gold > 0 ? new(gold) : null, item > 0 ? new(item, count) : null);
    }

    internal OnTimeRewardMailTerms MailAt(DateTimeOffset scheduledAt) =>
        new(gold, item, scheduledAt.AddDays(30));
}

internal readonly record struct OnTimeRewardMailTerms(MailAsset.Gold? Gold, MailAsset.Stackable? Item, DateTimeOffset ExpiresAt);
