using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.Parties;
using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Parties;

/// <summary>The party change the leaver's departure made, with the exact sessions sampled to hear it.</summary>
/// <remarks>The recipients are taken when the party changed, while the town areas they were sampled from still stood.</remarks>
public sealed record PartyDepartureNotice(PartyNotificationPlan Notifications, PartyNotificationRecipientPlan Recipients)
    : ISessionDepartureNotice;
