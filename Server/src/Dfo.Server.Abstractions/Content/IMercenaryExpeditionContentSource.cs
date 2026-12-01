namespace Dfo.Server.Abstractions.Content;

public interface IMercenaryExpeditionContentSource
{
    MercenaryContent Read();
}

public sealed record MercenaryContent(int BaseSeconds, IReadOnlyList<MercenaryPeriod> Periods,
    IReadOnlyList<MercenaryArea> Areas, IReadOnlyList<MercenaryLevelReward> LevelRewards)
{
    public int MinimumLevel => LevelRewards.Count == 0 ? int.MaxValue : LevelRewards[0].MinimumLevel;
}

public sealed record MercenaryPeriod(int Hours, double Multiplier);
public sealed record MercenaryLevelReward(int MinimumLevel, int GoldPerHour, int ItemChancePerHour);
public sealed record MercenaryArea(int Map, int MinimumLevel, bool Visible, IReadOnlyList<MercenaryRewardGroup> Rewards);
public sealed record MercenaryRewardGroup(int Weight, IReadOnlyList<MercenaryWeightedItem> Items);
public sealed record MercenaryWeightedItem(int ItemId, int Weight);
