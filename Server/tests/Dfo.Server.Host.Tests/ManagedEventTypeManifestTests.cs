using System.Text.Json;
using Dfo.Server.Application.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Dfo.Server.Host.Tests;

[Trait("Category", "Unit")]
public sealed class ManagedEventTypeManifestTests
{
    private const string UpdateVariable = "UPDATE_MANAGED_EVENT_TYPES";
    private const string ManifestPath = "Web/gm-admin/src/events/managed-event-types.json";

    [Fact]
    public void Checked_in_manifest_matches_production_registrations()
    {
        using var host = ProductionComposition.Build();
        var registrations = host.Provider.GetServices<RegisteredManagedEvent>()
            .OrderBy(activity => activity.Definition.TypeKey, StringComparer.Ordinal)
            .Select(activity => new
            {
                typeKey = activity.Definition.TypeKey,
                hasParameters = activity.Parameters is not null,
            })
            .ToArray();
        Assert.NotEmpty(registrations);
        var expected = JsonSerializer.Serialize(registrations, new JsonSerializerOptions { WriteIndented = true })
            .ReplaceLineEndings("\n") + "\n";

        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Server", "86JP.Server.slnx")))
            root = root.Parent;

        Assert.NotNull(root);
        var path = Path.Combine(root.FullName, ManifestPath);
        if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
            File.WriteAllText(path, expected);

        var actual = File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : null;
        Assert.True(actual == expected, $"""
            {ManifestPath} is missing or stale. From the repository root, run:
              {UpdateVariable}=1 dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --filter FullyQualifiedName~ManagedEventTypeManifestTests
            In PowerShell, set `$env:{UpdateVariable} = '1'` before running the same dotnet command and remove it afterward.
            Review the diff and include the regenerated manifest in the change.
            """);
    }
}
