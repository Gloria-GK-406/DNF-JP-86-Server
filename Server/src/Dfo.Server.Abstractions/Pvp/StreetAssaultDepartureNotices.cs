using Dfo.Server.Abstractions.Sessions.Lifecycle;

namespace Dfo.Server.Abstractions.Pvp;

/// <summary>A street assault invitation the leaver sent or was answering, withdrawn by its departure.</summary>
public sealed record StreetAssaultInvitationDepartureNotice(StreetAssaultInvitation Invitation) : ISessionDepartureNotice;

/// <summary>A street assault the leaver was fighting, ended by its departure; only the fighter left behind went back to town.</summary>
public sealed record StreetAssaultBattleDepartureNotice(StreetAssaultBattleFinish Finish) : ISessionDepartureNotice;
