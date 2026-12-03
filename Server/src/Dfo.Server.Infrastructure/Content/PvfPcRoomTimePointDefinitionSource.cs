using Dfo.Pvf.Schema;
using Dfo.Pvf.Tokens;
using Dfo.Server.Abstractions.Events;

namespace Dfo.Server.Infrastructure.Content;

internal sealed class PvfPcRoomTimePointDefinitionSource(PvfArchiveProvider provider) : IPcRoomTimePointDefinitionSource
{
    private const string Path = "etc/pcroomtimepoint.etc";
    private readonly Lazy<PcRoomTimePointDefinition> definition = new(() => Load(provider));

    public PcRoomTimePointDefinition Read() => definition.Value;

    private static PcRoomTimePointDefinition Load(PvfArchiveProvider provider)
    {
        var sections = PvfDocument.Open(provider.Archive, Path).Sections;
        return new(Rewards("[daily reward items]", 6, daily: true), Rewards("[period reward item]", 5, daily: false));

        PcRoomTimePointReward[] Rewards(string section, int width, bool daily)
        {
            var values = sections.Where(x => x.Name == section).SelectMany(x => x.Values).ToArray();
            if (values.Length == 0 || values.Length % width != 0 || values.Length / width > 4)
                throw new InvalidDataException($"{Path}: invalid {section} stage count.");

            var rewards = new PcRoomTimePointReward[values.Length / width];
            var required = 0;
            for (var index = 0; index < rewards.Length; index++)
            {
                var row = values.AsSpan(index * width, width);
                for (var column = 0; column < 4; column++)
                    if (row[column].Kind != PvfTokenKind.Int32 || row[column].Value <= 0)
                        throw new InvalidDataException($"{Path}: invalid {section} numeric field.");
                if (row[0].Value != (daily ? 1 : index + 1))
                    throw new InvalidDataException($"{Path}: invalid {section} stage index.");
                required = checked(required + row[3].Value);
                rewards[index] = new(required, row[1].Value, row[2].Value);
            }
            return rewards;
        }
    }
}
