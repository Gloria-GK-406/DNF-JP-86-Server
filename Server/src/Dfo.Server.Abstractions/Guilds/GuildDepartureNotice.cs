using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.Guilds;

namespace Dfo.Server.Abstractions.Guilds;

/// <summary>The leaver's guild mates, read while the session was held, to be told it went offline.</summary>
public sealed record GuildDepartureNotice(GuildPresenceAudience Audience) : ISessionDepartureNotice;
