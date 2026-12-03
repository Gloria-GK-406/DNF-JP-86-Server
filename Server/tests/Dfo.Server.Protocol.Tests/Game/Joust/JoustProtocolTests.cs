using Dfo.Server.Testing;
using Microsoft.Extensions.DependencyInjection;
using System.Buffers.Binary;
using Dfo.Server.Abstractions.Events;
using Dfo.Server.Data.Events;
using Dfo.Server.Data.Networking;
using Dfo.Server.Protocol.Game.Joust;
using Dfo.Server.Protocol.Game.SelectCharacter;
using Dfo.Server.Protocol.Tests.Game.SelectCharacter;
namespace Dfo.Server.Protocol.Tests.Game.Joust;
public sealed class JoustProtocolTests
{
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)]
    public void Info_sends_the_saved_condition_without_changing_odds_or_statistics(byte condition)
    {
        var state=State();var knight=state.Knights[0];
        state=state with{Knights=[knight with{Forecast=new(knight.Knight.Index,condition,.125,.125,.125)}]};
        var body=JoustPayloadCodec.Info(state);
        Assert.Equal(condition,body[3]);Assert.Equal(2.5f,BinaryPrimitives.ReadSingleLittleEndian(body.AsSpan(4)));
    }

    [Theory]
    [InlineData(JoustPhase.Betting,JoustLifecycleNotificationKind.RoundStarted,1,0)]
    [InlineData(JoustPhase.Locked,JoustLifecycleNotificationKind.PhaseChanged,1,0)]
    [InlineData(JoustPhase.QuarterFinal,JoustLifecycleNotificationKind.PhaseChanged,1,1)]
    [InlineData(JoustPhase.SemiFinal,JoustLifecycleNotificationKind.PhaseChanged,0,1)]
    [InlineData(JoustPhase.Final,JoustLifecycleNotificationKind.PhaseChanged,0,0)]
    [InlineData(JoustPhase.Result,JoustLifecycleNotificationKind.RoundEnded,1,1)]
    public void Announcement_packets_are_reserved_for_lifecycle_transitions(
        JoustPhase phase,JoustLifecycleNotificationKind kind,int states,int results)
    {
        var state=State(phase);
        var messages=JoustPayloadCodec.Lifecycle(state,kind);
        Assert.Equal(states,messages.OfType<JoustStateMessage>().Count());
        Assert.Equal(results,messages.OfType<JoustResultsMessage>().Count());
        Assert.DoesNotContain(JoustPayloadCodec.Snapshot(state),m=>m is JoustStateMessage or JoustResultsMessage);
        if(kind==JoustLifecycleNotificationKind.RoundEnded)
            Assert.Equal(3,Assert.Single(messages.OfType<JoustResultsMessage>()).EncodeBody()[2]);
    }
    private static JoustState State(JoustPhase phase=JoustPhase.QuarterFinal)=>new(true,DateTimeOffset.UnixEpoch,phase,"round",null,null,null,
        new[]{0,1,2,3,4,5,6,8}.Select(i=>new JoustKnightState(new(i,"knight",0,new int[28],new int[28]),10,i,2.5m)).ToArray(),
        [1,2,5,8,2,8,8],36,1000,17){RoundNo=7};
    [Fact] public void Bet_decoder_keeps_i32_slot_and_does_not_use_opaque_prefix_as_identity()
    {
        var b=Enumerable.Repeat((byte)0xAA,23).ToArray();b[14]=11;BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(15),70000);BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(19),1000);
        var q=Assert.IsType<JoustBetRequest>(new JoustBetDecoder().Decode(new(1,0x04E7,0,1),b));Assert.Equal(70000,q.MaterialSlotIndex);Assert.Equal(1000,q.Amount);Assert.Equal(11,q.KnightIndex);
        foreach(var n in new[]{14,22,24})Assert.Throws<InvalidDataException>(()=>new JoustBetDecoder().Decode(GameMessageMetadata.Empty,new byte[n]));
        foreach(var type in new ushort[]{0x04E6,0x04E8}){Assert.IsType<JoustQueryRequest>(new JoustQueryDecoder().Decode(new(1,type,0,1),new byte[14]));Assert.Throws<InvalidDataException>(()=>new JoustQueryDecoder().Decode(new(1,type,0,1),new byte[15]));}
    }
    [Fact] public void Notifications_match_fixed_client_strides_and_four_byte_match_records()
    {
        var s=State();Assert.Equal(new byte[]{7,0,4},JoustPayloadCodec.State(s));var info=JoustPayloadCodec.Info(s);Assert.Equal(90,info.Length);Assert.Equal(8,info[79]);Assert.Equal(2.5f,BinaryPrimitives.ReadSingleLittleEndian(info.AsSpan(81)));
        Assert.Equal(1,JoustPayloadCodec.Info(s with{Phase=JoustPhase.Betting})[89]);Assert.Equal(0,info[89]);
        var bets=JoustPayloadCodec.Bets(s);Assert.Equal(46,bets.Length);Assert.Equal(36,BinaryPrimitives.ReadInt32LittleEndian(bets.AsSpan(2)));Assert.Equal(8,bets[41]);Assert.Equal(8,BinaryPrimitives.ReadInt32LittleEndian(bets.AsSpan(42)));
        var result=JoustPayloadCodec.Results(s with{Winners=s.Winners[..4]});Assert.Equal(31,result.Length);Assert.Equal(new byte[]{1,0,0,0},result[3..7]);Assert.Equal(new byte[]{8,0,6,0},result[15..19]);Assert.Equal(255,result[19]);
        Assert.Equal(new byte[]{8,0,2,0},JoustPayloadCodec.Results(s with{Phase=JoustPhase.Result})[27..31]);
    }
    [Fact] public void History_has_five_byte_ack_and_exactly_500_records_with_zero_terminator()
    {
        var b=JoustPayloadCodec.History(0,[new("saved",DateTimeOffset.UnixEpoch,11,3.4m){RoundNo=3}]);Assert.Equal(3505,b.Length);Assert.Equal(new byte[]{1,0,0,0,0,3,0,11},b[..8]);Assert.Equal(3.4f,BinaryPrimitives.ReadSingleLittleEndian(b.AsSpan(8)));Assert.Equal(0,BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(12)));Assert.Equal(new byte[]{1,6,0,0,0},JoustPayloadCodec.Ack(6));Assert.Equal(3505,JoustPayloadCodec.History(6,[]).Length);
    }
    [Theory]
    [InlineData(1L,1)]
    [InlineData(65535L,65535)]
    [InlineData(65536L,1)]
    [InlineData(70000L,4465)]
    public void All_round_fields_project_the_same_persistent_index_without_using_the_history_zero_terminator(long index,int expected)
    {
        var state=State() with{RoundNo=index};
        foreach(var body in new[]{JoustPayloadCodec.State(state),JoustPayloadCodec.Info(state),JoustPayloadCodec.Bets(state),JoustPayloadCodec.Results(state)})
            Assert.Equal(expected,BinaryPrimitives.ReadUInt16LittleEndian(body));
        var history=JoustPayloadCodec.History(0,[new("saved",DateTimeOffset.UnixEpoch,3,8m){RoundNo=index}]);
        Assert.Equal(expected,BinaryPrimitives.ReadUInt16LittleEndian(history.AsSpan(5)));
        Assert.Equal(index,state.RoundNo);
    }
    [Fact]
    public void Latest_500_persistent_indices_remain_distinct_across_native_u16_boundary()
    {
        var history=Enumerable.Range(65300,500).Select(i=>new JoustHistoryEntry("saved",DateTimeOffset.UnixEpoch,3,8m){RoundNo=i}).ToArray();
        var body=JoustPayloadCodec.History(0,history);
        var numbers=Enumerable.Range(0,500).Select(i=>BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(5+i*7))).ToArray();
        Assert.Equal(500,numbers.Distinct().Count());Assert.DoesNotContain((ushort)0,numbers);
    }
    [Theory]
    [InlineData(3L,0L,3,0)]
    [InlineData(2L,1L,2,1)]
    [InlineData(0L,0L,0,0)]
    [InlineData(65535L,123L,65535,123)]
    [InlineData(200000L,100000L,65535,32768)]
    [InlineData(100000L,200000L,32768,65535)]
    public void Info_encodes_committed_win_loss_counts_and_preserves_ratio_at_native_limit(long wins,long losses,int expectedWins,int expectedLosses)
    {
        var state=State();var knight=state.Knights[0];
        state=state with{Knights=[knight with{Statistics=new(knight.Knight.Index,wins,losses,1)}]};
        var body=JoustPayloadCodec.Info(state);
        Assert.Equal(expectedWins,BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(8)));
        Assert.Equal(expectedLosses,BinaryPrimitives.ReadUInt16LittleEndian(body.AsSpan(10)));
        Assert.Equal(2.5f,BinaryPrimitives.ReadSingleLittleEndian(body.AsSpan(4)));
        Assert.Equal(wins,state.Knights[0].Statistics.Wins);
        Assert.Equal(losses,state.Knights[0].Statistics.Losses);
    }
    [Fact]
    public void Completed_round_refreshes_shared_statistics_without_overwriting_personal_bets()
    {
        var state=State(JoustPhase.Result);
        var messages=JoustPayloadCodec.Lifecycle(state,JoustLifecycleNotificationKind.RoundEnded);
        Assert.Collection(messages,m=>Assert.IsType<JoustStateMessage>(m),m=>Assert.IsType<JoustInfoMessage>(m),m=>Assert.IsType<JoustResultsMessage>(m));
        Assert.DoesNotContain(messages,m=>m is JoustBetsMessage);
    }
    [Theory]
    [InlineData(JoustPhase.Betting)]
    [InlineData(JoustPhase.Locked)]
    [InlineData(JoustPhase.QuarterFinal)]
    [InlineData(JoustPhase.SemiFinal)]
    [InlineData(JoustPhase.Final)]
    [InlineData(JoustPhase.Result)]
    public void Entry_initializes_native_state_once_without_replaying_results(JoustPhase phase)
    {
        var result = SelectCharacterPayloadTestData.CreateComplete() with { Events = EventPlayerSnapshot.Empty };
        var body = ProtocolAlgorithmFixture.EntryBody(services =>
        {
            services.AddJoustSlice();
            services.AddSingleton(TestRequired.Absent<IJoustProjectionDomainService>((_, _) => ValueTask.FromResult(State(phase))));
        });
        var messages = EntryBatchComposition.Body(result, Dfo.Server.Protocol.Game.FriendListRefresh.None, body);Assert.Empty(messages.OfType<JoustResultsMessage>());Assert.Single(messages.OfType<JoustInfoMessage>());Assert.Single(messages.OfType<JoustBetsMessage>());
        var snapshot=Assert.Single(messages.OfType<JoustStateMessage>());
        Assert.Equal(new byte[]{7,0,JoustPayloadCodec.NativeState(State(phase))},snapshot.EncodeBody());
        Assert.True(messages.ToList().IndexOf(snapshot)<messages.ToList().IndexOf(Assert.Single(messages.OfType<JoustInfoMessage>())));
    }
    [Fact] public void Disabled_entry_clears_native_state_with_zero()
    {
        var state=State() with{Active=false};
        var messages=JoustPayloadCodec.Initialization(state);
        Assert.Equal(new byte[]{7,0,0},Assert.Single(messages.OfType<JoustStateMessage>()).EncodeBody());
        Assert.DoesNotContain(messages,m=>m is JoustResultsMessage);
    }
}
