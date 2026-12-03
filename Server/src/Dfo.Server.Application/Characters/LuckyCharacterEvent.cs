using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Application.Characters;

internal sealed class LuckyCharacterEvent : IManagedEventDeclaration, IManagedEventParameters
{
    // Server management identity. The client activation list carries career rows only.
    internal const int ActivityId = 10976;
    private static readonly ImmutableArray<int> Jobs = [.. Enumerable.Range(0, 14)];
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };
    private const string InvalidSettings = "请选择全职业或有效的幸运职业名单。";

    public static ManagedEventDefinition Definition { get; } = new(ActivityId, "lucky-character",
        new(0, "initial", false, "幸运角色", "幸运角色", "指定职业在有效期内获得幸运角色福利。", "", "", null, null)
        {
            Parameters = JsonSerializer.SerializeToElement(new LuckyCharacterSettings(AllJobs: true, Jobs: []), Json),
        }, SupportsNewSeason: false);

    internal static ImmutableArray<int> ReadJobs(JsonElement? parameters) =>
        parameters?.Deserialize<LuckyCharacterSettings>(Json) is not { } settings ? []
            : settings.AllJobs ? Jobs : [.. settings.Jobs];

    public JsonElement ConfigureParameters(JsonElement? submitted)
    {
        LuckyCharacterSettings? settings;
        try
        {
            settings = submitted?.Deserialize<LuckyCharacterSettings>(Json);
        }
        catch (JsonException error)
        {
            throw new ArgumentException(InvalidSettings, error);
        }
        if (settings?.Jobs is not { } jobs || jobs.Any(job => !Jobs.Contains(job))
            || jobs.Count != jobs.Distinct().Count() || settings.AllJobs != (jobs.Count == 0))
            throw new ArgumentException(InvalidSettings);
        return JsonSerializer.SerializeToElement(settings with { Jobs = jobs.Order().ToArray() }, Json);
    }

    public JsonElement? DescribeParameters(EventConfiguration configuration) => configuration.Parameters;

    private sealed record LuckyCharacterSettings(bool AllJobs, IReadOnlyList<int> Jobs);
}
