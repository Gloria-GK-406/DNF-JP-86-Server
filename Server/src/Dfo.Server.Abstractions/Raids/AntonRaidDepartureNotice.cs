using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.Raids;

namespace Dfo.Server.Abstractions.Raids;

/// <summary>The raid recruitment change made by releasing the leaver's lease, and its squads.</summary>
public sealed record AntonRaidDepartureNotice(AntonRaidRecruitmentChange Change) : ISessionDepartureNotice;
