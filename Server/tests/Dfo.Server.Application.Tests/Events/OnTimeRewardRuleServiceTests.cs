using Dfo.Server.Application.Events;
using Dfo.Server.Data.Mail;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Tests.Events;

[Trait("Category", "Unit")]
public sealed class OnTimeRewardRuleServiceTests
{
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(0, 42, 2)]
    [InlineData(1, 42, 2)]
    public void Produces_typed_mail_terms_for_a_valid_reward(int gold, int item, int count)
    {
        var due = DateTimeOffset.UnixEpoch;
        var mail = OnTimeRewardRuleService.ReadSettings(Settings(gold, item, count)).MailAt(due);

        Assert.Equal(gold == 0 ? null : new MailAsset.Gold(gold), mail.Gold);
        Assert.Equal(item == 0 ? null : new MailAsset.Stackable(item, count), mail.Item);
        Assert.Equal(due.AddDays(30), mail.ExpiresAt);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 42, 0)]
    [InlineData(1, 0, 2)]
    [InlineData(-1, 42, 2)]
    [InlineData(1, -42, 2)]
    [InlineData(1, 42, -2)]
    public void Rejects_empty_negative_or_partial_reward_configuration(int gold, int item, int count) =>
        Assert.Throws<ArgumentException>(() => OnTimeRewardRuleService.ReadSettings(Settings(gold, item, count)));

    private static IConfiguration Settings(int gold, int item, int count) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Gold"] = gold.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["ItemId"] = item.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["ItemCount"] = count.ToString(System.Globalization.CultureInfo.InvariantCulture),
        }).Build();
}
