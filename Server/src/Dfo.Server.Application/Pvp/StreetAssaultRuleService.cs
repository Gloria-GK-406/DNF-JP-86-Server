namespace Dfo.Server.Application.Pvp;

internal sealed class StreetAssaultRuleService
{
    // Candidate timings pending same-version native wire evidence.
    public TimeSpan InvitationLifetime { get; } = TimeSpan.FromSeconds(30);
    public TimeSpan LoadLimit { get; } = TimeSpan.FromSeconds(45);
    public TimeSpan BattleLimit { get; } = TimeSpan.FromMinutes(3);
}
