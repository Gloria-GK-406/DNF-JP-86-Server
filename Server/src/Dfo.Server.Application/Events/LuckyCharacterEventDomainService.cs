using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Events;

internal sealed class LuckyCharacterEventDomainService(IEventPersistence store, IEventPeriodRuleService periods)
    : EntranceEventDomainService(store, periods), ILuckyCharacterEventQuery
{
    // Server management identity. The client activation list carries career rows only.
    internal const int ActivityId = 10976;
    private static readonly ImmutableArray<int> Jobs = [.. Enumerable.Range(0, 14)];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };
    private const string InvalidSettings = "请选择全职业或有效的幸运职业名单。";

    public override int EventId => ActivityId;
    protected override string Key => "lucky-character";

    private static EventConfiguration DefaultConfiguration { get; } = new(0, "initial", false, "幸运角色", "幸运角色",
        "指定职业在有效期内获得幸运角色福利。", "", "", null, null)
    {
        Parameters = JsonSerializer.SerializeToElement(new LuckyCharacterSettings(AllJobs: true, Jobs: []), Json),
    };

    protected override EventConfiguration Initial => DefaultConfiguration;

    protected override EventInfo[] Project(EventConfiguration configuration) => [];

    public async ValueTask<LuckyCharacterPeriod> ReadAtAsync(DateTimeOffset at, CancellationToken cancellationToken)
    {
        var configuration = await Configuration(cancellationToken).ConfigureAwait(false);
        if (!IsOpen(configuration, at) || configuration.Parameters?.Deserialize<LuckyCharacterSettings>(Json) is not { } settings)
            return new(configuration.Revision, []);
        return new(configuration.Revision, settings.AllJobs ? Jobs : [.. settings.Jobs]);
    }

    protected override EventConfiguration Configure(EventConfiguration configuration, EventChange change)
    {
        LuckyCharacterSettings? settings;
        try
        {
            settings = change.Parameters?.Deserialize<LuckyCharacterSettings>(Json);
        }
        catch (JsonException error)
        {
            throw new ArgumentException(InvalidSettings, error);
        }
        if (settings?.Jobs is not { } jobs || jobs.Any(job => !Jobs.Contains(job))
            || jobs.Count != jobs.Distinct().Count() || settings.AllJobs != (jobs.Count == 0))
            throw new ArgumentException(InvalidSettings);
        return configuration with
        {
            Parameters = JsonSerializer.SerializeToElement(settings with { Jobs = jobs.Order().ToArray() }, Json),
        };
    }

    private sealed record LuckyCharacterSettings(bool AllJobs, IReadOnlyList<int> Jobs);
}
