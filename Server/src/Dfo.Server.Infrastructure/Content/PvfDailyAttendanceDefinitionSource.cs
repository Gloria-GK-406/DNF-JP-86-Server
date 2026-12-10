using Dfo.Pvf.Schema;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfDailyAttendanceDefinitionSource(PvfArchiveProvider provider) : IDailyAttendanceDefinitionSource
{
    private const string Path = "event/chn_event/chn_dailyattendanceanytimeevent.evt";

    public ValueTask<DailyAttendanceDefinition> ReadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var archive = provider.Archive;
        var sections = PvfDocument.Open(archive, Path).Sections;
        return ValueTask.FromResult(new DailyAttendanceDefinition(
            ReadRewards("[daily attendance reward]"), ReadRewards("[accumulate attendance reward]")));

        AttendanceReward[] ReadRewards(string name)
        {
            var section = sections.Single(s => s.Name == name);
            var values = PvfField.Int32List(name).Decode(archive, section.Values, Path);
            if (values.Count == 0 || values.Count % 3 != 0)
                throw new InvalidDataException($"{Path}: invalid {name}.");

            return values.Chunk(3).Select(row => new AttendanceReward(row[0], row[1], row[2]))
                .OrderBy(reward => reward.AttendanceNo).ToArray();
        }
    }
}
