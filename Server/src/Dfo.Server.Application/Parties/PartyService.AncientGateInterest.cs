using Dfo.Server.Abstractions.Execution;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Data.Parties;

namespace Dfo.Server.Application.Parties;

public sealed partial class PartyService
{
    decimal? IPartyAncientGateInterestDomainService.Read(PartyKey key)
    {
        lock (sync)
            return FindOrdinaryParty(key)?.AncientGateInterest;
    }

    decimal? IPartyAncientGateInterestDomainService.Add(PartyKey key, decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        GameplayWriteAssertion.Writing(nameof(PartyService) + ".AddAncientGateInterest");
        lock (sync)
        {
            if (FindOrdinaryParty(key) is not { } party)
                return null;
            party.AncientGateInterest = modeRules.AccumulateAncientGateInterest(party.AncientGateInterest, amount);
            return party.AncientGateInterest;
        }
    }

    void IPartyAncientGateInterestDomainService.Reset(PartyKey key)
    {
        GameplayWriteAssertion.Writing(nameof(PartyService) + ".ResetAncientGateInterest");
        lock (sync)
        {
            if (FindOrdinaryParty(key) is { } party)
                party.AncientGateInterest = modeRules.InitialAncientGateInterest;
        }
    }
}
