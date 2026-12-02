using Dfo.Server.Data.World;

namespace Dfo.Server.Abstractions.Activities;

/// <summary>What a selected session is doing that an action may conflict with; one bit per kind.</summary>
/// <remarks>
/// <para>
/// Kinds are cut no finer than today's judgements tell them apart: a kind some judgement asks on its own, or that
/// two judgements read through different keys, is a kind of its own. Each kind mirrors exactly one occupancy owner's
/// query, named on the member with the key it takes; that owner alone writes it to the Application's activity store
/// as its own state moves, and the store alone answers it.
/// </para>
/// <para>
/// A session that is not its account's current selection holds none of them. Being offline, the channel, the town
/// standing, parties and duel lobby readiness are preconditions their owners answer, not activities.
/// </para>
/// </remarks>
[Flags]
public enum CharacterActivity
{
    None = 0,

    /// <summary>An ordinary participation: <c>IDungeonParticipationDomainService.Find(CharacterId)</c>, mode Ordinary.</summary>
    /// <remarks>The three participation modes are apart because one judgement refuses only the tower modes and another only the boss tower.</remarks>
    OrdinaryDungeon = 1 << 0,

    /// <summary>An illusion tower participation: <c>IDungeonParticipationDomainService.Find(CharacterId)</c>, mode IllusionTower.</summary>
    IllusionTowerDungeon = 1 << 1,

    /// <summary>A boss tower participation: <c>IDungeonParticipationDomainService.Find(CharacterId)</c>, mode BossTower.</summary>
    BossTowerDungeon = 1 << 2,

    /// <summary>A seat in an illusion tower run: <c>IIllusionTowerDomainService.IsInTower(CharacterId)</c>.</summary>
    /// <remarks>
    /// Apart from the participation: a seat an older generation left behind is still found by character, and the
    /// towers ask their own seat where other judgements ask the participation.
    /// </remarks>
    IllusionTowerSeat = 1 << 3,

    /// <summary>A seat in a boss tower run: <c>IBossTowerDomainService.IsInTower(CharacterId)</c>, never <c>Find(session)</c>.</summary>
    /// <remarks>
    /// Inside a writable transaction the tower's <c>Find(session)</c> records the session and observes the run, which
    /// the tower then checks when that transaction commits; a read-only query must not add that check.
    /// </remarks>
    BossTowerSeat = 1 << 4,

    /// <summary>A member of an ordinary dungeon run: <c>IDungeonRunQueryDomainService.Find(CharacterId)</c>.</summary>
    /// <remarks>
    /// Apart from the participation: a run is reached through the party key and is published only when its entry
    /// commits, so inside an entry transaction a participation is seen without its run, and several judgements ask only
    /// the run.
    /// </remarks>
    OrdinaryRun = 1 << 5,

    /// <summary>A seat in any duel room, practice rooms included: <c>IPvpRoomQueryDomainService.FindSeated(CharacterId)</c>.</summary>
    DuelSeat = 1 << 6,

    /// <summary>A seat in a practice room; always held together with <see cref="DuelSeat"/>.</summary>
    /// <remarks>Its own bit because one judgement refuses only a practice room seat.</remarks>
    PracticeDuelSeat = 1 << 7,

    /// <summary>A trade not yet accepted: <c>IPlayerTradeDomainService.Find(SelectedSessionIdentity)</c>, <c>Accepted</c> false.</summary>
    /// <remarks>
    /// The two trade kinds are apart because the career change refuses only an accepted trade. The owner's query also
    /// returns a trade that has gone invalid and is not yet closed by its sweep; that one counts as held, as it does today.
    /// </remarks>
    TradeUnaccepted = 1 << 8,

    /// <summary>An accepted trade: <c>IPlayerTradeDomainService.Find(SelectedSessionIdentity)</c>, <c>Accepted</c> true.</summary>
    TradeAccepted = 1 << 9,

    /// <summary>
    /// A pending street assault invitation this exact session sent or is answering:
    /// <c>IStreetAssaultInvitationDomainService.Find(SelectedSessionIdentity)</c>.
    /// </summary>
    StreetAssaultInvitation = 1 << 10,

    /// <summary>A street assault battle this exact session fights: <c>IStreetAssaultBattleDomainService.Find(SelectedSessionIdentity)</c>.</summary>
    StreetAssaultBattle = 1 << 11,

    /// <summary>A private stall: <c>IPrivateStoreQueryDomainService.Find(CharacterId)</c>.</summary>
    /// <remarks>The owner shows a stall only while the session that put it up is in the world.</remarks>
    PrivateStall = 1 << 12,

    /// <summary>An expert store opened by this exact session: <c>IExpertStoreDomainService.HasOpenStore(SelectedSessionIdentity)</c>.</summary>
    /// <remarks>
    /// The two expert store kinds are apart because judgements ask the store by session or by character, and a store
    /// held under another session of the character answers only the latter.
    /// </remarks>
    ExpertStoreOfSession = 1 << 13,

    /// <summary>An expert store of the character under any session: <c>IExpertStoreDomainService.HasOpenStore(CharacterId)</c>.</summary>
    ExpertStoreOfCharacter = 1 << 14,

    /// <summary>
    /// A member of an Anton raid recruitment: <c>IAntonRaidDomainService.IsRecruitingMember(SelectedSessionIdentity)</c>.
    /// </summary>
    /// <remarks>A place held open for a disconnected member is not counted; the raid's own join check, which counts it, stays with the raid.</remarks>
    RaidRecruitment = 1 << 15,

    /// <summary>Any participation, whatever its mode.</summary>
    Dungeon = OrdinaryDungeon | IllusionTowerDungeon | BossTowerDungeon,
}

/// <summary>What a selected session is doing, read from the activity store the owner of each kind writes.</summary>
public interface ICharacterActivityQuery
{
    /// <summary>
    /// The kinds the session holds; <see cref="CharacterActivity.None"/> when it is not its account's current selection.
    /// </summary>
    /// <remarks>
    /// Read synchronously from the store in the caller's context, so inside a writable transaction it also sees what
    /// the owners staged there, as a judgement asking those owners directly at the same moment would.
    /// </remarks>
    CharacterActivity Of(SelectedSessionIdentity session);
}
