using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Marriage;
using Dfo.Server.Data.Marriage;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfMarriageProposalContentSource(PvfArchiveProvider provider) : IMarriageProposalContentSource, Dfo.Server.Abstractions.Content.IContentWarmup
{
    private readonly Lazy<MarriageProposalContent> content = new(() =>
    {
        var document = PvfDocument.Open(provider.Archive, "etc/weddingsystem.etc");
        var quests = document.Read(PvfField.Int32List("[quest]"));
        if (quests.Count != 2 || quests.Any(x => x <= 0) || quests[0] == quests[1])
            throw new InvalidDataException("Wedding content requires two distinct quest IDs.");
        var alimony = document.Read(PvfField.Int32List("[alimony]"));
        if (alimony.Count != 2 || alimony.Any(value => value < 0))
            throw new InvalidDataException("Wedding content requires two nonnegative alimony amounts.");
        return new MarriageProposalContent(document.Read(PvfField.Int32("[minimum level]", minimum: 1, maximum: 255)), quests[0], quests[1])
        {
            MarriedDivorceGold = alimony[1],
            DivorceCooldownDays = document.Read(PvfField.Int32("[days after divorce]", minimum: 0, maximum: 365)),
        };
    });
    public MarriageProposalContent Load() => content.Value;
    public string Name => "marriage-proposal";

    public ValueTask<int> WarmAsync(CancellationToken cancellationToken) => ValueTask.FromResult(Load() is null ? 0 : 1);

}
