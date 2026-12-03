using System.Text.Json;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Application.GameplayParameters;

internal static class DropDrawMultiplierParameters
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static Dictionary<DropDrawEntry, int> Parse(JsonElement parameters)
    {
        Dictionary<string, int> configured;
        try
        {
            configured = parameters.Deserialize<Dictionary<string, int>>(Json)
                ?? throw new ArgumentException("请配置掉落倍率。");
        }
        catch (JsonException error)
        {
            throw new ArgumentException("掉落倍率必须为键到整数的对象。", error);
        }

        var values = new Dictionary<DropDrawEntry, int>();
        foreach (var (key, multiplier) in configured)
        {
            if (!DropDrawEntries.TryParse(key, out var entry) || !DropDrawMultipliers.IsValid(multiplier))
                throw new ArgumentException($"掉落倍率无效：{key}={multiplier}。");
            values.Add(entry, multiplier);
        }
        return values;
    }

    internal static DropDrawMultipliers Read(JsonElement? parameters)
    {
        if (parameters is not { } configured) return DropDrawMultipliers.Default;
        try
        {
            return new(Parse(configured));
        }
        catch (ArgumentException error)
        {
            throw new InvalidDataException("Invalid configured drop draw multipliers.", error);
        }
    }
}
