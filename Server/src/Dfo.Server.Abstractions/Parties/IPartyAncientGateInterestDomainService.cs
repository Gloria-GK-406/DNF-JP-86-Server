using Dfo.Server.Data.Parties;

namespace Dfo.Server.Abstractions.Parties;

/// <summary>Ancient Gate interest belongs to one generation of a real, unleased party.</summary>
public interface IPartyAncientGateInterestDomainService
{
    decimal? Read(PartyKey key);
    decimal? Add(PartyKey key, decimal amount);
    void Reset(PartyKey key);
}
