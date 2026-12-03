namespace Dfo.Server.Host.Tests.Game.ManagedEventBaseline;

internal static class ManagedEvents
{
    public const string Fatigue = "unlimited-fatigue";
    public const string Drop = "drop-rate";
    public const string Lucky = "lucky-character";
    public const string Joust = "joust";
    public const string Southern = "southern-dale-entrance";
    public const string Attendance = "weekly-attendance";

    public const string UpdateVariable = "UPDATE_MANAGED_EVENT_BASELINE";
    public const string RegenerateCommand = UpdateVariable + "=1 dotnet test Server/tests/Dfo.Server.Host.Tests -c Release"
        + " --filter 'FullyQualifiedName~ManagedEventBaselineTests'";

    // This order belongs to the recordings and stays independent of the production registry.
    public static IReadOnlyList<string> RecordedTypes { get; } =
    [
        Fatigue, Drop, Lucky, Joust, "sao-tower-entrance", Southern, "sealed-treasure-entrance",
        "gold-silver-horn-entrance", "boss-tower-entrance", "guardian-altar-entrance",
        "tau-kingdom-entrance", "heras-entrance", "guild-red-packet-entrance", Attendance,
    ];
}

internal enum EventOperation { Configure, Enable, Disable, NewPeriod, Unknown }

internal abstract record EventParameter
{
    public sealed record DropRates(IReadOnlyDictionary<string, int> Values) : EventParameter;
    public sealed record LuckyJobs(bool AllJobs, params int[] Jobs) : EventParameter;
}

internal sealed record EventEdit(string? Title, string? ShortName, string? Description, string? StartNotice,
    string? EndNotice, DateTimeOffset? Start, DateTimeOffset? End, EventParameter? Parameter);
internal sealed record EventState(long Revision, bool Enabled, string Status, string Period);
internal sealed record EventOutcome(string Result, string? Message, EventState State);
