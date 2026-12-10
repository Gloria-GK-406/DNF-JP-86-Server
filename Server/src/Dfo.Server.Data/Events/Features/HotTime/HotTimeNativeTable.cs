namespace Dfo.Server.Data.Events.Features.HotTime;

public static class HotTimeNativeTable
{
    public const string Section = "[burning fatigue event param]";
    public const string EndSection = "[/burning fatigue event param]";
    public const int Columns = 14;
    public const int Rows = 7;

    public static IReadOnlyList<string> Paths { get; } = Array.AsReadOnly(new[]
    {
        "etc/serverparameter.etc", "etc/(f)serverparameter.etc", "etc/(r)serverparameter.etc",
    });
}
