using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Data.Parties;

namespace Dfo.Server.Application.Parties;

public sealed partial class PartyService
{
    private const decimal InitialHellInterest = 1m;
    private const decimal MaximumHellInterest = 100m;

    decimal? IPartyHellInterestDomainService.Read(PartyKey key)
    {
        lock (sync)
            return FindOrdinaryParty(key)?.HellInterest;
    }

    decimal? IPartyHellInterestDomainService.Add(PartyKey key, decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        GameplayWriteAssertion.Writing(nameof(PartyService) + ".AddHellInterest");
        lock (sync)
        {
            if (FindOrdinaryParty(key) is not { } party)
                return null;
            party.HellInterest = Math.Min(MaximumHellInterest, party.HellInterest + amount);
            return party.HellInterest;
        }
    }

    void IPartyHellInterestDomainService.Reset(PartyKey key)
    {
        GameplayWriteAssertion.Writing(nameof(PartyService) + ".ResetHellInterest");
        lock (sync)
        {
            if (FindOrdinaryParty(key) is { } party)
                party.HellInterest = InitialHellInterest;
        }
    }

    private PartyInstance? FindOrdinaryParty(PartyKey key) =>
        parties.TryGetValue(key, out var party) && party.Lease is null ? party : null;
}
