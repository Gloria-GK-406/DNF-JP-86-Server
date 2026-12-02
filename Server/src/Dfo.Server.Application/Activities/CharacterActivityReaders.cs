using Dfo.Server.Abstractions.Activities;
using Dfo.Server.Abstractions.PrivateStore;
using Dfo.Server.Abstractions.Pvp;
using Dfo.Server.Abstractions.Raids;
using Dfo.Server.Abstractions.Sessions;
using Dfo.Server.Abstractions.Trade;
using Dfo.Server.Abstractions.World;
using Dfo.Server.Abstractions.World.BossTower;
using Dfo.Server.Abstractions.World.IllusionTower;
using Dfo.Server.Data.World;

namespace Dfo.Server.Application.Activities;

/// <summary>Reads some kinds of activity from the one owner that holds them; the only place those kinds are read.</summary>
/// <remarks>
/// A reader calls its owner's existing query synchronously and nothing else, so it sees what the owner shows the
/// caller at that moment, a writable transaction's staged changes included. It does not ask whether the session is
/// current: that is <see cref="CharacterActivityReading"/>'s, which is the only caller of <see cref="Read"/>.
/// </remarks>
internal interface ICharacterActivityReader
{
    /// <summary>Every kind this reader answers; no other reader answers any of them.</summary>
    CharacterActivity Kinds { get; }

    /// <summary>The kinds among <see cref="Kinds"/> the owner shows for this session.</summary>
    CharacterActivity Read(SelectedSessionIdentity session);
}

/// <summary>The participation and its mode, by character.</summary>
internal sealed class DungeonParticipationActivityReader(IDungeonParticipationDomainService participation) : ICharacterActivityReader
{
    public CharacterActivity Kinds => CharacterActivity.Dungeon;

    public CharacterActivity Read(SelectedSessionIdentity session) => participation.Find(session.CharacterId)?.Mode switch
    {
        null => CharacterActivity.None,
        DungeonParticipationMode.Ordinary => CharacterActivity.OrdinaryDungeon,
        DungeonParticipationMode.IllusionTower => CharacterActivity.IllusionTowerDungeon,
        DungeonParticipationMode.BossTower => CharacterActivity.BossTowerDungeon,
        var mode => throw new InvalidOperationException($"Participation mode {mode} has no activity."),
    };
}

/// <summary>An illusion tower seat, by character.</summary>
internal sealed class IllusionTowerSeatActivityReader(IIllusionTowerDomainService tower) : ICharacterActivityReader
{
    public CharacterActivity Kinds => CharacterActivity.IllusionTowerSeat;

    public CharacterActivity Read(SelectedSessionIdentity session) =>
        tower.IsInTower(session.CharacterId) ? CharacterActivity.IllusionTowerSeat : CharacterActivity.None;
}

/// <summary>A boss tower seat, by character.</summary>
/// <remarks>
/// Only <see cref="IBossTowerDomainService.IsInTower"/>: the tower's <c>Find(session)</c> records the session and
/// observes its run inside a writable transaction, a check the tower then makes at commit that a read must not add.
/// </remarks>
internal sealed class BossTowerSeatActivityReader(IBossTowerDomainService tower) : ICharacterActivityReader
{
    public CharacterActivity Kinds => CharacterActivity.BossTowerSeat;

    public CharacterActivity Read(SelectedSessionIdentity session) =>
        tower.IsInTower(session.CharacterId) ? CharacterActivity.BossTowerSeat : CharacterActivity.None;
}

/// <summary>An ordinary dungeon run, by character through its party.</summary>
/// <remarks>The run store does not stage: an entering run shows only once its entry transaction commits.</remarks>
internal sealed class OrdinaryRunActivityReader(IDungeonRunQueryDomainService runs) : ICharacterActivityReader
{
    public CharacterActivity Kinds => CharacterActivity.OrdinaryRun;

    public CharacterActivity Read(SelectedSessionIdentity session) =>
        runs.Find(session.CharacterId) is not null ? CharacterActivity.OrdinaryRun : CharacterActivity.None;
}

/// <summary>A duel room seat, by character; a practice room seat is both kinds.</summary>
internal sealed class DuelSeatActivityReader(IPvpRoomQueryDomainService rooms) : ICharacterActivityReader
{
    public CharacterActivity Kinds => CharacterActivity.DuelSeat | CharacterActivity.PracticeDuelSeat;

    public CharacterActivity Read(SelectedSessionIdentity session) => rooms.FindSeated(session.CharacterId) switch
    {
        null => CharacterActivity.None,
        { IsPractice: true } => CharacterActivity.DuelSeat | CharacterActivity.PracticeDuelSeat,
        _ => CharacterActivity.DuelSeat,
    };
}

/// <summary>A trade, by exact session, split by whether it has been accepted.</summary>
internal sealed class TradeActivityReader(IPlayerTradeDomainService trades) : ICharacterActivityReader
{
    public CharacterActivity Kinds => CharacterActivity.TradeUnaccepted | CharacterActivity.TradeAccepted;

    public CharacterActivity Read(SelectedSessionIdentity session) => trades.Find(session) switch
    {
        null => CharacterActivity.None,
        { Accepted: true } => CharacterActivity.TradeAccepted,
        _ => CharacterActivity.TradeUnaccepted,
    };
}

/// <summary>A pending street assault invitation, by exact session, on either side of it.</summary>
internal sealed class StreetAssaultInvitationActivityReader(IStreetAssaultInvitationDomainService invitations) : ICharacterActivityReader
{
    public CharacterActivity Kinds => CharacterActivity.StreetAssaultInvitation;

    public CharacterActivity Read(SelectedSessionIdentity session) =>
        invitations.Find(session) is not null ? CharacterActivity.StreetAssaultInvitation : CharacterActivity.None;
}

/// <summary>A street assault battle, by exact session.</summary>
internal sealed class StreetAssaultBattleActivityReader(IStreetAssaultBattleDomainService battles) : ICharacterActivityReader
{
    public CharacterActivity Kinds => CharacterActivity.StreetAssaultBattle;

    public CharacterActivity Read(SelectedSessionIdentity session) =>
        battles.Find(session) is not null ? CharacterActivity.StreetAssaultBattle : CharacterActivity.None;
}

/// <summary>A private stall, by character; the owner shows one only while the session that put it up is in the world.</summary>
internal sealed class PrivateStallActivityReader(IPrivateStoreQueryDomainService stalls) : ICharacterActivityReader
{
    public CharacterActivity Kinds => CharacterActivity.PrivateStall;

    public CharacterActivity Read(SelectedSessionIdentity session) =>
        stalls.Find(session.CharacterId) is not null ? CharacterActivity.PrivateStall : CharacterActivity.None;
}

/// <summary>An expert store, asked both by exact session and by character, as judgements ask it today.</summary>
internal sealed class ExpertStoreActivityReader(IExpertStoreDomainService stores) : ICharacterActivityReader
{
    public CharacterActivity Kinds => CharacterActivity.ExpertStoreOfSession | CharacterActivity.ExpertStoreOfCharacter;

    public CharacterActivity Read(SelectedSessionIdentity session) =>
        (stores.HasOpenStore(session) ? CharacterActivity.ExpertStoreOfSession : CharacterActivity.None)
        | (stores.HasOpenStore(session.CharacterId) ? CharacterActivity.ExpertStoreOfCharacter : CharacterActivity.None);
}

/// <summary>An Anton raid recruitment membership, by exact session, a held place excluded.</summary>
internal sealed class RaidRecruitmentActivityReader(IAntonRaidDomainService raids) : ICharacterActivityReader
{
    public CharacterActivity Kinds => CharacterActivity.RaidRecruitment;

    public CharacterActivity Read(SelectedSessionIdentity session) =>
        raids.IsRecruitingMember(session) ? CharacterActivity.RaidRecruitment : CharacterActivity.None;
}
