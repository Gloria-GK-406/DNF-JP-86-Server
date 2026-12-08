using Dfo.Pvf.Container;
using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfMahjongDefinitionSource(PvfArchiveProvider provider) : IMahjongDefinitionSource
{
    internal const string Path = "event/chn_event/chn_mahjongevent.evt";

    public ValueTask<MahjongDefinition> ReadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return ValueTask.FromResult(ReadDefinition());
        }
        catch (PvfFormatException error)
        {
            throw new InvalidDataException($"{Path}: invalid PVF archive.", error);
        }
    }

    private MahjongDefinition ReadDefinition()
    {
        var document = PvfDocument.Open(provider.Archive, Path).AtRoot();
        var rounds = document.Read(PvfField.Int32("[max round]"));
        var groups = document.Read(PvfField.Int32List("[complete set]"));
        var exchanges = document.Read(PvfField.Int32List("[exchange]"));
        var rewards = document.Read(PvfField.Int32List("[reward]"));
        if (rounds is < 1 or > 4 || groups.Count != 2 * rounds || exchanges.Count != 2 * rounds || rewards.Count != 3 * rounds)
            throw new InvalidDataException($"{Path}: incomplete Mahjong round settings.");

        var rules = new MahjongRoundRules[rounds];
        for (var i = 0; i < rounds; i++)
        {
            if (groups[i * 2] != i + 1 || exchanges[i * 2] != i + 1 || rewards[i * 3] != i + 1)
                throw new InvalidDataException($"{Path}: unexpected Mahjong round index.");
            rules[i] = new(groups[i * 2 + 1], exchanges[i * 2 + 1], rewards[i * 3 + 1], rewards[i * 3 + 2]);
        }

        return new(document.Read(PvfField.Int32("[min level]")), document.Read(PvfField.Int32("[max join]")),
            document.Read(PvfField.Int32("[clear dungeon]")), rules);
    }
}
