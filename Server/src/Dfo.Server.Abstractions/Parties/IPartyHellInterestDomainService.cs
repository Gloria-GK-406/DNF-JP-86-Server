using Dfo.Server.Data.Parties;

namespace Dfo.Server.Abstractions.Parties;

/// <summary>Interest belongs to one live, ordinary party instance.</summary>
public interface IPartyHellInterestDomainService
{
    decimal? Read(PartyKey key);

    decimal? Add(PartyKey key, decimal amount);

    void Reset(PartyKey key);
}
