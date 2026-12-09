using Dfo.Server.Data.Accounts;
using Dfo.Server.Data.World;
using Dfo.Server.Abstractions.Inventory;
using Dfo.Server.Abstractions.World;

namespace Dfo.Server.Abstractions.Events;

public enum AdventurerTrainingAction
{
    Name,
    Work,
    Hobby,
    Restart,
    Visit,
}

public sealed record AdventurerTrainingInput(AdventurerTrainingAction Action, string? Name = null, int Lane = 0);

public interface IAdventurerTrainingDomainService
{
    const byte ActivityTown = 29;
    const short VacationDungeon = 6005;
    const int EventId = 60502;
    const int ShopNpc = 3094;
    const int CoinItem = 490002636;
    const int LegacyCoinItem = 10157966;
    ValueTask<bool> CanAccessShopAsync(SelectedSessionIdentity player, int npc, DateTimeOffset now, CancellationToken ct);
    ValueTask RecordClearAsync(AccountId account, Guid run, int dungeonId, int level, DateTimeOffset now, CancellationToken ct);
    ValueTask<DungeonEntryAttempt> EnterVacationAsync(DungeonEntryContext entry, CancellationToken ct);
    ValueTask<AdventurerTrainingResult> ScoreVacationAsync(SelectedSessionIdentity player, AdventurerVacationReport report, CancellationToken ct);
    ValueTask RecordLoginAsync(SelectedSessionIdentity player, CancellationToken ct);
    ValueTask<bool> RecordOnlineAsync(SelectedSessionIdentity player, DateTimeOffset now, CancellationToken ct);
    ValueTask<AdventurerTrainingState?> ReadAsync(SelectedSessionIdentity player, DateTimeOffset at, CancellationToken ct);
    ValueTask<AdventurerTrainingResult> PlayNativeAsync(SelectedSessionIdentity player, AdventurerTrainingInput input, CancellationToken ct);
}

public sealed record AdventurerVacationReport(int Delta, int ReportedTotal, byte Phase);
public sealed record AdventurerVacationProgress(Guid Run, int Score, long LastReportAt, bool Settled = false);

public sealed record AdventurerTrainingState(AdventurerTrainingProgress Progress, byte Age, int CarriedCoins);
public sealed record AdventurerTrainingResult(AdventurerTrainingState? State, bool Success, bool Aged,
    IReadOnlyList<MaterialDebit>? Debits = null, ItemDeliveryReceipt? Delivery = null);

public sealed record AdventurerTrainingProgress(
    string? Name = null, int Experience = 0, int Mood = 10, int Points = 0, int Completions = 0,
    int Work = 0, int Hobbies = 0, int Vacations = 0)
{
    public bool NativeRules { get; init; }
    public ushort[] Affinity { get; init; } = new ushort[11];
    public Dictionary<byte, string> Endings { get; init; } = [];
    public int DailyRewardDay { get; init; } = -1;
    public bool DailyPointsPending { get; init; }
    public int VisitOnlineSeconds { get; init; }
    public string? OnlineSession { get; init; }
    public long OnlineSampleAt { get; init; }
    public int OnlineSeconds { get; init; }
    public AdventurerVacationProgress? Vacation { get; init; }
}

public interface IAdventurerTrainingPersistence
{
    ValueTask<AdventurerTrainingProgress?> ReadAsync(AccountId account, string season, CancellationToken ct);
    ValueTask SaveAsync(AccountId account, string season, AdventurerTrainingProgress progress, CancellationToken ct);
}
