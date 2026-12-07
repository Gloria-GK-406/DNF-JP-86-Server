using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class GrowthSupportLevelRewardRuleService(IEventPeriodRuleService periods)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly GrowthSupportReward[] Defaults =
    [
        new(10, 10005922, 1), new(20, 10005923, 1), new(30, 10005924, 1), new(40, 10005925, 1),
        new(50, 10005926, 1), new(60, 10005927, 1), new(70, 10005928, 1), new(80, 10005929, 1),
    ];

    public GrowthSupportReward[] CrossedRewards(EventConfiguration configuration, int before, int after, DateTimeOffset at)
    {
        if (after <= before || configuration is not { StartsAt: not null, State: { } state, UpdatedAt: { } enabledAt }
            || at.ToUnixTimeMilliseconds() < enabledAt.ToUnixTimeMilliseconds() || !periods.IsActive(configuration, at))
            return [];

        return ReadRewards(state).Where(row => before < row.Level && row.Level <= after).ToArray();
    }

    public bool CanRewardCharacter(EventConfiguration configuration, long? createdAtUnixSeconds, int? hardcoreMode,
        DateTimeOffset at) =>
        hardcoreMode == 0 && configuration.StartsAt is { } starts && createdAtUnixSeconds is { } createdAt
        && createdAt >= starts.ToUnixTimeSeconds() && createdAt <= at.ToUnixTimeSeconds();

    internal static JsonElement WriteRewards(GrowthSupportReward[] rewards) => JsonSerializer.SerializeToElement(rewards, Json);

    internal static GrowthSupportReward[] ReadRewards(JsonElement? value)
    {
        if (value is null) return Defaults;

        GrowthSupportReward[]? rows;
        try { rows = value.Value.Deserialize<GrowthSupportReward[]>(Json); }
        catch (JsonException error) { throw new ArgumentException("成长奖励必须为等级、物品和数量数组。", error); }
        if (rows is not { Length: >= 1 and <= 20 }
            || rows.Any(row => row is null || row.Level is < 2 or > 86 || row.ItemId <= 0 || row.Count is < 1 or > 100)
            || rows.Select(row => row.Level).Distinct().Count() != rows.Length)
            throw new ArgumentException("设置 1 至 20 个不同的 Lv2–86 档位，每档填写正物品编号与 1 至 100 件。");
        return rows.OrderBy(row => row.Level).ToArray();
    }

    internal sealed record GrowthSupportReward(int Level, int ItemId, int Count);
}
