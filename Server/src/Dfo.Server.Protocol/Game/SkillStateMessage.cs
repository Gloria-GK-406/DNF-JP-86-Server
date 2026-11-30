using Dfo.Server.Data.Characters;

namespace Dfo.Server.Protocol.Game;

internal sealed record SkillStateMessage(
    CharacterSkillsEntryState Skills) : GameStateSynchronizationMessage, IGameNotiMessage
{
    internal override ushort Type => 0x0013;

    internal override byte[] EncodeBody()
    {
        var mirror = Skills.ProtocolMirror
            ?? throw new InvalidDataException("Required inventory synchronization value 'Skills.ProtocolMirror' is unavailable.");
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        for (byte pageIndex = 0; pageIndex < 2; pageIndex++)
        {
            var page = Skills.Pages.SingleOrDefault(value => value.PageIndex == pageIndex);
            var entries = page?.Skills.OrderBy(value => value.Slot).ToArray() ?? [];
            if (entries.Length > byte.MaxValue)
                throw new InvalidDataException("skill page count cannot be represented as u8.");

            writer.Write(pageIndex == 0 ? mirror.Page0Sp : mirror.Page1Sp);
            writer.Write(checked((byte)entries.Length));
            foreach (var skill in entries)
            {
                writer.Write(checked((byte)skill.Slot));
                writer.Write(checked((ushort)skill.SkillId));
                writer.Write(skill.Level);
                if (skill.ExtraValues.Count > byte.MaxValue)
                    throw new InvalidDataException("skill extra count cannot be represented as u8.");

                writer.Write(checked((byte)skill.ExtraValues.Count));
                writer.Write(skill.ExtraValues.ToArray());
            }
        }
        writer.Write(mirror.Page0Tp);
        writer.Write(mirror.Page1Tp);
        return stream.ToArray();
    }
}
