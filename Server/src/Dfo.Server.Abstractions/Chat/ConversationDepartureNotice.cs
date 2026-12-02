using Dfo.Server.Abstractions.Sessions.Lifecycle;
using Dfo.Server.Data.Chat;

namespace Dfo.Server.Abstractions.Chat;

/// <summary>The conversations the departure ended whose remaining member is to be told, in the order they ended.</summary>
/// <remarks>
/// Only those whose remaining member was in the world, on the session its window is on, when the departure ran.
/// </remarks>
public sealed record ConversationDepartureNotice(IReadOnlyList<ChatConversationDeparture> Departures) : ISessionDepartureNotice;
