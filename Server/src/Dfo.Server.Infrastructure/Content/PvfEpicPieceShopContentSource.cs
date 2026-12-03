using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Content;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfEpicPieceShopContentSource(PvfArchiveProvider provider) : IEpicPieceShopContentSource
{
    private readonly Lazy<EpicPieceShopTerms?> terms = new(() => Load(provider));

    public EpicPieceShopTerms? Read() => terms.Value;

    private static EpicPieceShopTerms? Load(PvfArchiveProvider provider)
    {
        const string path = "etc/epicpieceshop.etc";
        if (PvfDocument.TryOpen(provider.Archive, path) is not { } script) return null;

        var kinds = script.Read(PvfField.Int32("[kind of epic piece]", minimum: 5, maximum: 5));
        var same = script.Read(PvfField.Int32("[same type]", minimum: 1, maximum: 4));
        var other = script.Read(PvfField.Int32("[normal type]", minimum: 1, maximum: 4));
        if (same + other != kinds) throw new InvalidDataException($"{path}: inconsistent epic piece material counts.");

        return new(script.Read(PvfField.Int32("[epic piece provide]", minimum: 1)),
            script.Read(PvfField.Int32("[epic piece received]", minimum: 10, maximum: 10)), same, other,
            script.Read(PvfField.Int32("[list change chance]", minimum: 0, maximum: byte.MaxValue)),
            script.Read(PvfField.Int32("[list change cost]", minimum: 1)));
    }
}
