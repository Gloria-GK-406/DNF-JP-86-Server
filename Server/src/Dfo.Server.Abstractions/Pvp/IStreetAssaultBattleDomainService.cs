using Dfo.Server.Abstractions.World;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Pvp;

public sealed record StreetAssaultBattle(uint Id, TownAreaKey Area, TownReturnRequest Inviter, TownReturnRequest Invitee)
{
    public IReadOnlyList<SelectedSessionIdentity> Sessions => [Inviter.Session, Invitee.Session];
}

public sealed class StreetAssaultBattleEntry(StreetAssaultBattle battle)
{
    public StreetAssaultBattle Battle { get; } = battle;
    public IReadOnlyList<TownDepartureResult> Departures { get; private set; } = [];
    public void Departed(IReadOnlyList<TownDepartureResult> departures) => Departures = departures;
}

public sealed record StreetAssaultBattleLoad(StreetAssaultBattle Battle, bool Start);

public enum StreetAssaultFinishReason { Defeat, Left, Disconnected, LoadExpired, BattleExpired }

public sealed class StreetAssaultBattleFinish(StreetAssaultBattle battle, StreetAssaultFinishReason reason,
    SelectedSessionIdentity? defeated)
{
    public StreetAssaultBattle Battle { get; } = battle;
    public StreetAssaultFinishReason Reason { get; } = reason;
    public SelectedSessionIdentity? Defeated { get; } = defeated;
    public IReadOnlyList<TownReturnAdmission> Returns { get; private set; } = [];
    public bool Restored { get; private set; }

    public void Restore(IReadOnlyList<TownReturnAdmission> returns)
    {
        Returns = returns;
        Restored = true;
    }
}

public interface IStreetAssaultBattleDomainService
{
    const string ProbeSetting = "StreetAssault:BattleProbeEnabled";

    bool Enabled { get; }
    StreetAssaultBattle? Find(SelectedSessionIdentity session);
    StreetAssaultBattleEntry? Open(StreetAssaultInvitation invitation);
    StreetAssaultBattleLoad? ReportLoad(SelectedSessionIdentity session);
    StreetAssaultBattleFinish? ReportDeath(SelectedSessionIdentity session, byte attackerSeat);
    StreetAssaultBattleFinish? Leave(SelectedSessionIdentity session);

    /// <summary>
    /// Ends the battle this exact session fights because the session is leaving; null when it fights none.
    /// </summary>
    /// <remarks>
    /// Like <see cref="Leave"/>, staged in the caller's transaction; but only the fighter left behind goes back to
    /// town. The leaver is still in the world until its departure ends, and returning it would put a leaving session
    /// back into a town area and show its arrival there.
    /// </remarks>
    StreetAssaultBattleFinish? Depart(SelectedSessionIdentity session);
    IReadOnlyList<StreetAssaultBattle> Due();
    StreetAssaultBattleFinish? Expire(StreetAssaultBattle battle);
}
