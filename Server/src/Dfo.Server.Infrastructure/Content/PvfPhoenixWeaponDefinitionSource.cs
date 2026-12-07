using Dfo.Pvf;
using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfPhoenixWeaponDefinitionSource(PvfArchiveProvider provider) : IPhoenixWeaponDefinitionSource
{
    private const string Path = "event/chn_event/chn_growsupport.evt";
    private const string WeaponPath = "event/chn_event/chn_phoenixweapon.evt";
    private const string LevelReward = "[levelup reward]";

    public IReadOnlyList<PhoenixLevelReward> ReadLevels()
    {
        if (!provider.IsConfigured) return [];
        var archive = provider.Archive;
        var definition = PvfDocument.TryOpen(archive, Path);
        var section = definition?.Sections.SingleOrDefault(section => section.Name == LevelReward);
        if (section is null) return [];
        var values = PvfField.Int32List(LevelReward).Decode(archive, section.Values, Path);
        if (values.Count != IPhoenixWeaponDefinitionSource.TierCount * 2)
            throw new InvalidDataException($"{Path}: expected seven level and item pairs.");

        var rewards = values.Chunk(2).Select(pair => new PhoenixLevelReward(pair[0], pair[1])).ToArray();
        var previous = 0;
        foreach (var reward in rewards)
        {
            if (reward.RequiredLevel <= previous || reward.RequiredLevel > byte.MaxValue || reward.ItemId <= 0)
                throw new InvalidDataException($"{Path}: invalid level reward ordering or item.");
            previous = reward.RequiredLevel;
        }
        return rewards;
    }

    public bool HasWeaponPair(int temporaryTemplate)
    {
        if (!provider.IsConfigured) return false;
        var values = ReadWeaponTemplates(provider.Archive);
        // The saved weapon model uses the adjacent permanent template. Require that exact PVF pair.
        for (var index = 0; index + 1 < values.Count; index += 2)
        {
            if (values[index] == temporaryTemplate)
                return values[index + 1] == temporaryTemplate + 1;
        }
        return false;
    }

    public IReadOnlyList<PhoenixClearReward> ReadClearRewards()
    {
        if (!provider.IsConfigured || PvfDocument.TryOpen(provider.Archive, Path)?.AtRoot() is not { } document)
            return [];
        var values = document.Read(PvfField.Int32List("[proper dungeon clear reward]", optional: true));
        if (values is null) return [];
        if (values.Count != IPhoenixWeaponDefinitionSource.ClearTierCount * 2)
            throw new InvalidDataException($"{Path}: expected six clear count and item pairs.");
        var rewards = values.Chunk(2).Select(pair => new PhoenixClearReward(pair[0], pair[1])).ToArray();
        var previous = 0;
        foreach (var reward in rewards)
        {
            if (reward.RequiredClears <= previous || reward.ItemId <= 0)
                throw new InvalidDataException($"{Path}: invalid clear reward ordering or item.");
            previous = reward.RequiredClears;
        }
        return rewards;
    }

    public PhoenixLevelReward? ReadUpgradeReward()
    {
        if (!provider.IsConfigured || PvfDocument.TryOpen(provider.Archive, WeaponPath)?.AtRoot() is not { } document)
            return null;
        var level = document.Read(PvfField.Int32("[upgrade item reward value]", optional: true, minimum: 1, maximum: 31));
        var item = document.Read(PvfField.Int32("[phoenix aura item index]", optional: true, minimum: 1));
        return level > 0 && item > 0 ? new(level, item) : null;
    }

    public int? ReadPermanentVoucher() => provider.IsConfigured
        && PvfDocument.TryOpen(provider.Archive, WeaponPath)?.AtRoot() is { } document
        && document.TryRead(PvfField.Int32("[change period item index]", optional: true, minimum: 1), out var voucher)
            ? voucher : null;

    internal static IReadOnlyList<int> ReadWeaponTemplates(PvfArchive archive)
    {
        const string name = "[phoenix weapon list]";
        var section = PvfDocument.TryOpen(archive, WeaponPath)?.Sections.SingleOrDefault(section => section.Name == name);
        return section is null ? [] : PvfField.Int32List(name).Decode(archive, section.Values, WeaponPath);
    }
}
