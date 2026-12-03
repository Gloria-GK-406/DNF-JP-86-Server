using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace Dfo.Server.Data.Events;

public sealed record EventConfiguration([property: JsonIgnore] long Revision, string SeasonId, bool Enabled, string Title, string ShortName,
    string Description, string StartNotice, string EndNotice, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt,
    DateTimeOffset? UpdatedAt = null, string? UpdatedBy = null)
{
    [JsonIgnore]
    public JsonElement? Parameters { get; init; }

    [JsonIgnore]
    public JsonElement? State { get; init; }
}
public sealed record ManagedEventEntry(int EventId, string Type, long Revision, string SeasonId, bool Enabled, string Status,
    string Title, string ShortName, string Description, string StartNotice, string EndNotice,
    DateTimeOffset? StartsAt, DateTimeOffset? EndsAt, bool Available, string? UnavailableReason,
    DateTimeOffset? UpdatedAt, string? UpdatedBy)
{
    public bool SupportsNewSeason { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DefaultNewSeasonDurationDays { get; init; }
    public bool? AppliedActive { get; init; }
    public long? AppliedRevision { get; init; }
    public DateTimeOffset? AppliedAt { get; init; }
    public JsonElement? Parameters { get; init; }
}
public sealed record ManagedEventList(ManagedEventEntry[] Entries);
public sealed record EventChange([property: JsonRequired] int EventId, [property: JsonRequired] long ExpectedRevision,
    [property: JsonRequired] string Action, string? Title = null, string? ShortName = null, string? Description = null,
    string? StartNotice = null, string? EndNotice = null, DateTimeOffset? StartsAt = null, DateTimeOffset? EndsAt = null,
    JsonElement? Parameters = null);
public sealed record EventInfo(int EventId, string Title, string ShortName, string Description, string StartNotice,
    string EndNotice, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string LinkKey)
{
    public bool HasDetail { get; init; } = true;
    public BeanstalkCalendarFacts? Beanstalk { get; init; }
    public IReadOnlyList<uint> ClientSettings { get; init; } = [];
}
public sealed record BeanstalkCalendarFacts(int PotionItemId, int DungeonId);

public sealed record EventPlayerSnapshot(EventInfo[] Information)
{
    public ScheduledDungeonState[] ScheduledDungeons { get; init; } = [];
    public ScheduledQuestState[] ScheduledQuests { get; init; } = [];
    public ScheduledActivityState[] ScheduledActivities { get; init; } = [];
    public static EventPlayerSnapshot Empty { get; } = new([]);
}
public sealed record ScheduledDungeonState(int DungeonId, bool Open);
public sealed record ScheduledActivityState(int Category, int ContentId, bool Open);
public sealed record ScheduledQuestState(int QuestId, bool Open);
