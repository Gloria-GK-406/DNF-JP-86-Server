using System.Text.Json;

namespace Dfo.Server.Abstractions.World;

public static class DropDrawMultiplierParameters
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static Dictionary<DropDrawEntry, int>? Parse(JsonElement parameters)
    {
        var configured = parameters.Deserialize<Dictionary<string, int>>(Json);
        if (configured is null) return null;

        var values = new Dictionary<DropDrawEntry, int>();
        foreach (var (key, multiplier) in configured)
        {
            if (!DropDrawEntries.TryParse(key, out var entry) || !DropDrawMultipliers.IsValid(multiplier))
                throw new InvalidDropDrawMultiplierException(key, multiplier);
            values.Add(entry, multiplier);
        }
        return values;
    }

    public static DropDrawMultipliers Read(JsonElement? parameters)
    {
        if (parameters is not { } configured) return DropDrawMultipliers.Default;
        try
        {
            return new(Parse(configured) ?? throw new JsonException("Expected a drop draw multiplier object."));
        }
        catch (Exception error) when (error is ArgumentException or JsonException)
        {
            throw new InvalidDataException("Invalid configured drop draw multipliers.", error);
        }
    }
}

public sealed class InvalidDropDrawMultiplierException(string key, int multiplier)
    : ArgumentException($"Invalid drop draw multiplier: {key}={multiplier}.")
{
    public string Key { get; } = key;
    public int Multiplier { get; } = multiplier;
}
