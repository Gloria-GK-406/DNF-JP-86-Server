using Dfo.Server.Protocol.Game.ManagedEvents;
using System.Buffers.Binary;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Game.WeeklyAttendance;
using Dfo.Server.Protocol.Tests.Game.SelectCharacter;
namespace Dfo.Server.Protocol.Tests.Game.WeeklyAttendance;
public sealed class WeeklyAttendanceProtocolTests
{
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Southern_schedule_projects_dungeon_and_quest_in_separate_native_categories(bool open, byte state)
    {
        var snapshot = new EventPlayerSnapshot([])
        { ScheduledDungeons = [new(100,open)], ScheduledQuests = [new(20549,open)] };
        var messages = Dfo.Server.Protocol.Tests.Game.SelectCharacter.EntryBatchComposition.Body(SelectCharacterPayloadTestData.CreateComplete() with { Events = snapshot }, Dfo.Server.Protocol.Game.FriendListRefresh.None);
        var schedule = messages.Where(x => x.Type == 0x033F).ToArray();
        Assert.Equal(2,schedule.Length);
        Assert.Equal(new byte[] { 0,0,0,0,state,0,0,0,100,0,0,0,0,0,0,0 },schedule[0].EncodeBody());
        Assert.Equal(new byte[] { 1,0,0,0,state,0,0,0,0x45,0x50,0,0,0,0,0,0 },schedule[1].EncodeBody());
    }
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Scheduled_dungeon_state_is_sent_on_entry_as_A21_033f(bool open, byte state)
    {
        var snapshot = new EventPlayerSnapshot([]) { ScheduledDungeons = [new(3700,open)] };
        var result = SelectCharacterPayloadTestData.CreateComplete() with { Events = snapshot };
        var messages = Dfo.Server.Protocol.Tests.Game.SelectCharacter.EntryBatchComposition.Body(result, Dfo.Server.Protocol.Game.FriendListRefresh.None);
        var schedule = Assert.Single(messages,x => x.Type == 0x033F);
        // Four u32: category=0 (dungeon), state, content ID=3700, remaining field=0.
        Assert.Equal(new byte[] { 0,0,0,0, state,0,0,0, 0x74,0x0E,0,0, 0,0,0,0 },schedule.EncodeBody());
        Assert.Equal(3,messages.Count(x => x.Type == 0x02D5));
    }
    [Fact]
    public void Calendar_detail_less_entry_uses_short_record_without_displacing_visible_entries()
    {
        var hidden = new EventInfo(69,"","","","","",DateTimeOffset.UnixEpoch,DateTimeOffset.UnixEpoch,"") { HasDetail = false };
        // count=1, identity=69, reserved=0, two empty notices, HasDetail=0, final byte=0.
        var shortPacket = new byte[] { 1,0, 69,0, 0,0,0,0, 0,0,0,0, 0,0,0,0, 0, 0 };
        Assert.Equal(shortPacket,EventInformationPayloadCodec.Encode([hidden]));
        var visible = new EventInfo(2215,"牛头怪乐园","牛头","说明","开始","结束",
            DateTimeOffset.FromUnixTimeSeconds(1),DateTimeOffset.FromUnixTimeSeconds(2),"taukingdom/0/0");
        var visiblePacket = EventInformationPayloadCodec.Encode([visible]);
        // The existing detailed record must stay byte-identical before and after the short record.
        byte[] expected = [3,0, ..visiblePacket[2..^1], ..shortPacket[2..^1], ..visiblePacket[2..^1], 0];
        Assert.Equal(expected,EventInformationPayloadCodec.Encode([visible,hidden,visible]));
    }
    [Fact]
    public void Calendar_chinese_notice_has_known_UTF8_bytes_and_decodes_with_patched_A21_codepage()
    {
        var info=new EventInfo(2208,"中文","中文","中文","中文","中文",DateTimeOffset.FromUnixTimeSeconds(1),DateTimeOffset.FromUnixTimeSeconds(2),"total attendance check event/0/0");
        using var reader=new BinaryReader(new MemoryStream(EventInformationPayloadCodec.Encode([info])));
        Assert.Equal(1,reader.ReadUInt16());Assert.Equal(2208,reader.ReadUInt16());Assert.Equal(0u,reader.ReadUInt32());
        var length=reader.ReadUInt32();var bytes=reader.ReadBytes(checked((int)length));
        Assert.Equal(new byte[]{0xE4,0xB8,0xAD,0xE6,0x96,0x87},bytes);Assert.Equal(6u,length);
        var consumer=new System.Text.UTF8Encoding(false,true);
        Assert.Equal("中文",consumer.GetString(bytes));
    }
    [Fact]
    public void Attendance_matches_A21_fixed_consumer_offsets_and_clears_disabled_state()
    {
        var body=WeeklyAttendancePayloadCodec.Attendance(new(true,4,7,4,true,[1,2,3,4]));
        Assert.Equal(450,body.Length);Assert.Equal(4u,BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(4)));
        Assert.Equal(new byte[]{1,2,3,4},body[0x198..0x19C]);Assert.Equal(7u,BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(0x1B0)));
        Assert.Equal(4u,BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(0x1BC)));Assert.Equal(1,body[0x1C0]);
        Assert.Equal(0,body[0x1C1]);Assert.Equal(0u,BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(0x1B8)));
        Assert.All(WeeklyAttendancePayloadCodec.Attendance(WeeklyAttendanceState.Empty),b=>Assert.Equal(0,b));
    }
    [Fact]
    public void Request_accepts_opaque_fourteen_bytes_without_interpreting_them_and_rejects_other_lengths()
    {
        var metadata=new GameMessageMetadata(1,0x0441,0,1);var body=Enumerable.Range(0,14).Select(i=>(byte)(255-i)).ToArray();
        Assert.Equal(body,WeeklyAttendancePayloadCodec.Decode(metadata,body).Opaque);
        foreach(var size in new[]{0,13,15})Assert.Throws<InvalidDataException>(()=>WeeklyAttendancePayloadCodec.Decode(metadata,new byte[size]));
    }
    [Fact]
    public void Calendar_detail_round_trips_client_read_order_and_entry_sends_attendance_after_calendar()
    {
        var info=new EventInfo(2208,"累计周签到😀","周签到𠮷","说明한글","开始é","结束🚀",DateTimeOffset.FromUnixTimeSeconds(1700000000),DateTimeOffset.FromUnixTimeSeconds(1800000000),"total attendance check event/0/0");
        using var reader=new BinaryReader(new MemoryStream(EventInformationPayloadCodec.Encode([info])));
        var consumer=new System.Text.UTF8Encoding(false,true);
        string Text()=>consumer.GetString(reader.ReadBytes(checked((int)reader.ReadUInt32())));
        Assert.Equal(1,reader.ReadUInt16());Assert.Equal(2208,reader.ReadUInt16());Assert.Equal(0u,reader.ReadUInt32());
        Assert.Equal(info.StartNotice,Text());Assert.Equal(info.EndNotice,Text());Assert.Equal(1,reader.ReadByte());Assert.Equal(0,reader.ReadByte());Assert.Equal(5,reader.ReadByte());
        Assert.Equal(info.Title,Text());Assert.Equal(info.ShortName,Text());Assert.Equal("",Text());Assert.Equal(1700000000u,reader.ReadUInt32());Assert.Equal(1800000000u,reader.ReadUInt32());
        Assert.Equal(info.LinkKey,Text());Assert.Equal(info.Description,Text());Assert.Equal(1,reader.ReadByte());Assert.Equal(0,reader.ReadByte());Assert.Equal(reader.BaseStream.Length,reader.BaseStream.Position);
        var result=SelectCharacterPayloadTestData.CreateComplete() with { Events=new([info]) };
        var messages=Dfo.Server.Protocol.Tests.Game.SelectCharacter.EntryBatchComposition.Body(result, Dfo.Server.Protocol.Game.FriendListRefresh.None).ToList();var calendar=messages.FindIndex(m=>m is EventInformationMessage);
        Assert.True(calendar>0);Assert.IsType<WeeklyAttendanceStateMessage>(messages[calendar+1]);
    }
}
