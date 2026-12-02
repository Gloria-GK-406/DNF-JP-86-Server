using Dfo.Server.Abstractions.Pvp;
using Microsoft.Extensions.Configuration;

namespace Dfo.Server.Application.Pvp;

/// <summary>Which street assault probes this server runs, read once from configuration when the domain is registered.</summary>
/// <remarks>
/// A value rather than the configuration itself: every session departure reaches the street assault services, so
/// whatever composes a departure builds them, and an unset switch means the probe is off.
/// </remarks>
internal sealed record StreetAssaultProbes(bool Invitations, bool Battles)
{
    public static StreetAssaultProbes From(IConfiguration configuration) => new(
        Enabled(configuration, IStreetAssaultInvitationDomainService.ProbeSetting),
        Enabled(configuration, IStreetAssaultBattleDomainService.ProbeSetting));

    private static bool Enabled(IConfiguration configuration, string key) => bool.TryParse(configuration[key], out var on) && on;
}
