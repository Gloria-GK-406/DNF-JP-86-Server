using Dfo.Server.Abstractions.Content;
using Dfo.Server.Data.Characters;

namespace Dfo.Server.Application.Characters;

internal sealed class MercenaryExpeditionRuleService(IMercenaryExpeditionContentSource source)
{
    public int MinimumLevel => source.Read().MinimumLevel;

    public DispatchRule? ResolveDispatch(byte area, byte period)
    {
        var rules = source.Read();
        if (area >= rules.Areas.Count || period >= rules.Periods.Count
            || rules.Areas[area] is not { Visible: true, Map: > 0 } destination)
            return null;

        var duration = rules.Periods[period];
        return new(Math.Max(rules.MinimumLevel, destination.MinimumLevel), rules.BaseSeconds,
            duration.Hours, duration.Multiplier);
    }

    public (int Gold, int? ItemId) CalculateReward(MercenaryAssignment assignment, long now)
    {
        var completed = (int)(Math.Clamp(now - assignment.StartedAt, 0,
            assignment.EndsAt - assignment.StartedAt) / assignment.BaseSeconds);
        if (completed == 0)
            return (0, null);

        var rules = source.Read();
        var level = rules.LevelRewards.Last(reward => reward.MinimumLevel <= assignment.Level);
        var gold = checked((int)Math.Floor(level.GoldPerHour * assignment.Multiplier * completed + 0.01));
        var item = assignment.Area < rules.Areas.Count
            && Random.Shared.Next(10_000) < level.ItemChancePerHour * assignment.Multiplier * completed
            ? Pick(Pick(rules.Areas[assignment.Area].Rewards, group => group.Weight)?.Items ?? [], value => value.Weight)
            : null;
        return (gold, item?.ItemId);
    }

    private static T? Pick<T>(IReadOnlyList<T> values, Func<T, int> weight) where T : class
    {
        var total = values.Sum(value => (long)Math.Max(0, weight(value)));
        if (total == 0)
            return null;

        var roll = Random.Shared.NextInt64(total);
        foreach (var value in values)
        {
            roll -= Math.Max(0, weight(value));
            if (roll < 0)
                return value;
        }
        return null;
    }

    internal sealed record DispatchRule(int MinimumLevel, int BaseSeconds, int Hours, double Multiplier);
}
