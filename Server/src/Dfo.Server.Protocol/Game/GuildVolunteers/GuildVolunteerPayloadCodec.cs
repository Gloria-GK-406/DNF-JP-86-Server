using Dfo.Server.Abstractions.Guilds;
using Dfo.Server.Data.Characters;
using Dfo.Server.Data.Inventory;
using Dfo.Server.Data.Networking;
using static Dfo.Server.Protocol.Game.StateSynchronization.StateSynchronizationPayloadCodec;

namespace Dfo.Server.Protocol.Game.GuildVolunteers;

internal static class GuildVolunteerPayloadCodec
{
    internal static byte[] RentReply(ushort owner, GuildVolunteerActor actor, ushort skill, DateTimeOffset now) =>
        Build(writer =>
        {
            writer.Write((byte)1);
            WriteActor(writer, owner, actor, skill, now);
        });

    internal static byte[] DetailReply(ushort owner, GuildVolunteerActor actor, ushort skill, DateTimeOffset now) =>
        Build(writer =>
        {
            writer.Write((byte)1);
            WriteActorIds(writer, owner, actor);
            // CMD 0302 constructs its display name locally and reads combat stats before equipment.
            WriteIdentity(writer, actor);
            writer.Write(skill);
            WriteExtendedCombatStats(writer, actor.Appearance.Entry.Public.DerivedStats);
            WriteEquipmentAndSkills(writer, actor, now);
            writer.Write(actor.RemainingRents);
        });

    internal static GuildVolunteerNotice Rental(ushort owner, GuildVolunteerPanel panel, CharacterId character, DateTimeOffset now)
    {
        var lease = panel.Leases.FirstOrDefault(entry => entry.Owner == character && entry.RemainingUses > 0);
        var actor = lease is null ? null : panel.Actors.FirstOrDefault(entry => entry.Member.Membership.Character == lease.Volunteer);
        return new(ServerMessageType.GameGuildVolunteerRental, actor is null || lease is null ? [1, 0] : Build(writer =>
        {
            writer.Write((byte)1);
            writer.Write((byte)1);
            WriteActor(writer, owner, actor, lease.Skill, now);
            writer.Write(lease.RemainingUses);
        }));
    }

    internal static IReadOnlyList<IGameServerMessage> Roster(GuildVolunteerPanel panel)
    {
        if (panel.Actors.Count == 0)
            return [new GuildVolunteerNotice(ServerMessageType.GameGuildVolunteerRoster, [1, 0, 0])];

        var messages = new List<IGameServerMessage>();
        foreach (var chunk in panel.Actors.Chunk(byte.MaxValue))
            messages.Add(new GuildVolunteerNotice(ServerMessageType.GameGuildVolunteerRoster, Build(writer =>
            {
                writer.Write((byte)1);
                writer.Write((byte)0);
                writer.Write((byte)chunk.Length);
                for (var index = 0; index < chunk.Length; index++)
                {
                    var actor = chunk[index];
                    writer.Write((byte)index);
                    WriteDstr(writer, actor.Appearance.Character.Identity.Name);
                    writer.Write(actor.Member.Membership.Character.Value);
                    WriteIdentity(writer, actor);
                    WriteSkills(writer, actor);
                    var equipment = Equipment(actor);
                    writer.Write(checked((byte)equipment.Count));
                    foreach (var item in equipment)
                    {
                        var core = item.Core!;
                        writer.Write(checked((byte)item.SlotIndex));
                        writer.Write(core.ItemId);
                        writer.Write(unchecked((uint)core.Value));
                        var clone = core.AppearanceItemId ?? item.AvatarDetail?.ClearAvatarId ?? 0;
                        writer.Write(item.AvatarDetail is not null && clone > 0 && clone != core.ItemId
                            ? unchecked((uint)clone) : core.SealFlag);
                        writer.Write(4u);
                        writer.Write(item.AvatarDetail?.Color1 ?? (ushort)0);
                        writer.Write(item.AvatarDetail?.Color2 ?? (ushort)0);
                    }
                    writer.Write(actor.RemainingRents);
                }
            })));
        foreach (var actor in panel.Actors)
            messages.Add(new GuildVolunteerNotice(ServerMessageType.GameGuildVolunteerRents, Build(writer =>
            {
                writer.Write(actor.Member.Membership.Character.Value);
                writer.Write(actor.RemainingRents);
            })));
        return messages;
    }

    internal static GuildVolunteerNotice Removed(CharacterId character) =>
        new(ServerMessageType.GameGuildVolunteerRoster, Build(writer =>
        {
            writer.Write((byte)1);
            writer.Write((byte)2);
            writer.Write(character.Value);
        }));

    private static void WriteActor(BinaryWriter writer, ushort owner, GuildVolunteerActor actor, ushort skill, DateTimeOffset now)
    {
        var appearance = actor.Appearance;
        WriteActorIds(writer, owner, actor);
        WriteDstr(writer, appearance.Character.Identity.Name);
        WriteIdentity(writer, actor);
        writer.Write(skill);
        WriteExtendedCombatStats(writer, appearance.Entry.Public.DerivedStats);
        WriteEquipmentAndSkills(writer, actor, now);
    }

    private static void WriteActorIds(BinaryWriter writer, ushort owner, GuildVolunteerActor actor)
    {
        writer.Write(owner);
        writer.Write(actor.Member.Membership.Character.Value);
    }

    private static void WriteEquipmentAndSkills(BinaryWriter writer, GuildVolunteerActor actor, DateTimeOffset now)
    {
        var appearance = actor.Appearance;
        var equipment = Equipment(actor);
        writer.Write(checked((byte)equipment.Count));
        foreach (var item in equipment)
            WriteNoti2EquippedItem(writer, item, now);
        writer.Write(appearance.Entry.Public.CloneTitleItemId);
        WriteSkills(writer, actor);
        writer.Write(checked((byte)appearance.Entry.Public.DerivedStats.EquippedCreatureLevel));
        writer.Write(0u);
    }

    private static void WriteIdentity(BinaryWriter writer, GuildVolunteerActor actor)
    {
        writer.Write(actor.Appearance.Character.Progression.Level);
        writer.Write(actor.Appearance.Character.Identity.Job);
        writer.Write(actor.Appearance.Character.Identity.GrowType);
    }

    private static void WriteSkills(BinaryWriter writer, GuildVolunteerActor actor)
    {
        var skills = actor.Appearance.SkillPage.Skills;
        writer.Write(checked((byte)skills.Count));
        writer.Write(SkillTreeIndexOnTheWire(actor.Appearance.Entry.Public.Extras.SkillTreeIndex));
        foreach (var skill in skills)
        {
            writer.Write(checked((byte)skill.Slot));
            writer.Write(checked((ushort)skill.SkillId));
            writer.Write(Math.Max((byte)1, skill.Level));
        }
    }

    private static IReadOnlyList<InventoryItemState> Equipment(GuildVolunteerActor actor) =>
        actor.Appearance.Inventory.Containers.SingleOrDefault(container => container.ContainerType == InventoryContainerType.Equipment)?.Items ?? [];

    private static byte[] Build(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        write(writer);
        return stream.ToArray();
    }
}
