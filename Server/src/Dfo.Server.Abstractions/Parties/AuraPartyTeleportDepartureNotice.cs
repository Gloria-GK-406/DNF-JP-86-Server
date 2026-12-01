using Dfo.Server.Abstractions.Sessions.Lifecycle;

namespace Dfo.Server.Abstractions.Parties;

/// <summary>An aura party teleport the leaver was invited to or had opened, cancelled by its departure.</summary>
public sealed record AuraPartyTeleportDepartureNotice(AuraPartyTeleportInvitation Invitation) : ISessionDepartureNotice;
