namespace Dfo.Server.Protocol.Game.SelectCharacter.Entry;

/// <summary>Where in a selection a slot runs.</summary>
/// <remarks>Declared in execution order: the slot table may never step back to an earlier stage.</remarks>
internal enum SessionEntryStage
{
    /// <summary>Before anything of the selection is changed or the session is selected; nothing durable is written.</summary>
    /// <remarks>A participant here may still settle in-memory state that only it owns, such as consuming a pending representative switch.</remarks>
    Admission,

    /// <summary>Inside the one pre-publication transaction, before the entry snapshot is read.</summary>
    BeforeSnapshot,

    /// <summary>Inside the one pre-publication transaction, after the entry snapshot is read.</summary>
    AfterSnapshot,

    /// <summary>After the session has entered the world and been published.</summary>
    PostPublication,
}

/// <summary>The boundary a post-publication slot's participants run in.</summary>
/// <remarks>
/// A pre-publication slot always shares the stage's one transaction and declares <see cref="None"/>; an admission
/// slot writes nothing durable and declares <see cref="None"/> as well.
/// </remarks>
internal enum SessionEntryBoundary
{
    /// <summary>No transaction of its own; frames handed over are registered at once.</summary>
    None,

    /// <summary>Each participant runs in a write transaction of its own; its frames follow the commit.</summary>
    Write,

    /// <summary>
    /// The participant runs without a transaction and only hands over next steps; each step runs in a write
    /// transaction of its own, named by the step.
    /// </summary>
    /// <remarks>
    /// For writes that happen only when the participant finds that they apply, or once per registration: an entry
    /// they do not apply to opens no unit at all, as the selection never opened one for them. The participant can
    /// neither hand over frames nor replace the snapshot; its steps can.
    /// </remarks>
    Steps,
}

/// <summary>The exact session a write slot's transaction declares as the one it protects.</summary>
internal enum SessionEntryProtection
{
    /// <summary>Declares no protected session.</summary>
    None,

    /// <summary>The selected session with its current physical connection and the request's frame metadata.</summary>
    Recipient,

    /// <summary>The selected session alone, without connection or metadata.</summary>
    Session,
}

/// <summary>Who fills a slot.</summary>
internal enum SessionEntrySlotOwner
{
    /// <summary>Protocol slices register participants for it.</summary>
    Participant,

    /// <summary>
    /// The coordinator places a segment of the entry body there itself; registering a participant for it is
    /// refused.
    /// </summary>
    EntryBody,
}

/// <summary>The shared projection capability available alongside the scoped frame channel.</summary>
internal enum SessionEntryProjectionAccess
{
    None,
    Outbox,
    Projections,
}

/// <summary>A place in the selection entry order.</summary>
/// <remarks>
/// Compared by reference: a slot is known only when it is one of <see cref="SessionEntrySlots.Ordered"/>, and a
/// participant naming any other is refused when the coordinator is built. A write slot names the work unit its
/// participants run in, which keeps the unit names the selection used before the slot table existed.
/// </remarks>
internal sealed class SessionEntrySlot
{
    internal SessionEntrySlot(string name, SessionEntryStage stage, SessionEntryBoundary boundary = SessionEntryBoundary.None,
        SessionEntryProtection protection = SessionEntryProtection.None, bool tolerant = false,
        SessionEntrySlotOwner owner = SessionEntrySlotOwner.Participant, string? unitName = null,
        SessionEntryProjectionAccess projectionAccess = SessionEntryProjectionAccess.None)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (unitName is not null && boundary != SessionEntryBoundary.Write)
            throw new ArgumentException($"Slot {name} opens no unit of its own to name.", nameof(unitName));
        Name = name;
        Stage = stage;
        Boundary = boundary;
        Protection = protection;
        Tolerant = tolerant;
        ProjectionAccess = projectionAccess;
        Owner = owner;
        UnitName = boundary == SessionEntryBoundary.Write ? unitName ?? name : null;
    }

    public string Name { get; }

    public SessionEntryStage Stage { get; }

    public SessionEntryBoundary Boundary { get; }

    public SessionEntryProtection Protection { get; }

    /// <summary>
    /// An ordinary participant failure rolls back only its own transaction. A boundary violation ends the entry.
    /// </summary>
    public bool Tolerant { get; }

    public SessionEntrySlotOwner Owner { get; }

    public SessionEntryProjectionAccess ProjectionAccess { get; }

    /// <summary>
    /// The work unit name of a write slot's participants, the slot name where none was given; null for any other
    /// slot, which opens no unit of its own (a steps slot's steps each name theirs).
    /// </summary>
    public string? UnitName { get; }

    public override string ToString() => Name;
}

/// <summary>The one order of a selection entry, across every stage.</summary>
/// <remarks>
/// The order is the A21 entry sequence: the frames a client sees on its own connection come in slot order, with
/// the entry body segments in their fixed places, so the relative order here may not change; names may. The batch
/// slots exist because feature frames sit between body frames: guild member information after the user state and job
/// management information right behind it, the duel record and team after the hotkeys, NPC favour after town readiness, the friend and
/// blacklist pair after the wallet, the guild attribute buff last. Order within a slot carries no meaning.
/// <para>
/// The table checks itself when the type is first used, so an inconsistent table fails the first selection's
/// coordinator rather than misplacing a frame (<see cref="Inconsistencies"/>).
/// </para>
/// </remarks>
internal static class SessionEntrySlots
{
    // ---- admission ---------------------------------------------------------------------------------------------

    /// <summary>The duel representative switch, which decides whether the selection refreshes the roster.</summary>
    public static SessionEntrySlot RosterRefreshVeto { get; } = new(nameof(RosterRefreshVeto), SessionEntryStage.Admission);

    // ---- pre-publication, before the snapshot ------------------------------------------------------------------

    /// <summary>Expired item cleanup; refuses the selection when the account no longer owns the character.</summary>
    public static SessionEntrySlot ExpiredItems { get; } = new(nameof(ExpiredItems), SessionEntryStage.BeforeSnapshot);
    public static SessionEntrySlot ContractPuppets { get; } = new(nameof(ContractPuppets), SessionEntryStage.BeforeSnapshot);
    public static SessionEntrySlot Housing { get; } = new(nameof(Housing), SessionEntryStage.BeforeSnapshot);

    /// <summary>Restores persistent dungeon effects; it re-reads the character the snapshot is read from.</summary>
    public static SessionEntrySlot DungeonEffectRecovery { get; } = new(nameof(DungeonEffectRecovery), SessionEntryStage.BeforeSnapshot);
    public static SessionEntrySlot EquipmentLockCompletion { get; } = new(nameof(EquipmentLockCompletion), SessionEntryStage.BeforeSnapshot);
    public static SessionEntrySlot AchievementPreparation { get; } = new(nameof(AchievementPreparation), SessionEntryStage.BeforeSnapshot);
    public static SessionEntrySlot TitlePreparation { get; } = new(nameof(TitlePreparation), SessionEntryStage.BeforeSnapshot);
    public static SessionEntrySlot DailyChallengePreparation { get; } = new(nameof(DailyChallengePreparation), SessionEntryStage.BeforeSnapshot);
    public static SessionEntrySlot LuckyPickLogin { get; } = new(nameof(LuckyPickLogin), SessionEntryStage.BeforeSnapshot);
    public static SessionEntrySlot GrowthEquipmentLogin { get; } = new(nameof(GrowthEquipmentLogin), SessionEntryStage.BeforeSnapshot);
    public static SessionEntrySlot PairPuzzleLogin { get; } = new(nameof(PairPuzzleLogin), SessionEntryStage.BeforeSnapshot);
    public static SessionEntrySlot ExpertSkillReconciliation { get; } = new(nameof(ExpertSkillReconciliation), SessionEntryStage.BeforeSnapshot);
    public static SessionEntrySlot SkillGroupInitialization { get; } = new(nameof(SkillGroupInitialization), SessionEntryStage.BeforeSnapshot);

    // ---- pre-publication, after the snapshot -------------------------------------------------------------------

    public static SessionEntrySlot SpawnPlacement { get; } = new(nameof(SpawnPlacement), SessionEntryStage.AfterSnapshot);
    public static SessionEntrySlot ContainerLease { get; } = new(nameof(ContainerLease), SessionEntryStage.AfterSnapshot);
    public static SessionEntrySlot BatchOpening { get; } = Body(nameof(BatchOpening), SessionEntryStage.AfterSnapshot);
    public static SessionEntrySlot BatchAfterUserState { get; } = new(nameof(BatchAfterUserState), SessionEntryStage.AfterSnapshot);

    /// <summary>Job management information, right behind the guild rank the slot before it hands over.</summary>
    public static SessionEntrySlot BatchAfterGuildMember { get; } = new(nameof(BatchAfterGuildMember), SessionEntryStage.AfterSnapshot);
    public static SessionEntrySlot BatchBody { get; } = Body(nameof(BatchBody), SessionEntryStage.AfterSnapshot);
    public static SessionEntrySlot BatchAfterHotkeys { get; } = new(nameof(BatchAfterHotkeys), SessionEntryStage.AfterSnapshot);
    public static SessionEntrySlot BatchEvents { get; } = Body(nameof(BatchEvents), SessionEntryStage.AfterSnapshot);
    public static SessionEntrySlot BatchAfterTownReady { get; } = new(nameof(BatchAfterTownReady), SessionEntryStage.AfterSnapshot);
    public static SessionEntrySlot BatchWallet { get; } = Body(nameof(BatchWallet), SessionEntryStage.AfterSnapshot);
    public static SessionEntrySlot BatchRelations { get; } = new(nameof(BatchRelations), SessionEntryStage.AfterSnapshot);
    public static SessionEntrySlot BatchClosing { get; } = Body(nameof(BatchClosing), SessionEntryStage.AfterSnapshot);
    public static SessionEntrySlot BatchTail { get; } = new(nameof(BatchTail), SessionEntryStage.AfterSnapshot);

    /// <summary>The daily refill; it replaces the snapshot, so the batch before it reads the older one.</summary>
    public static SessionEntrySlot DailyRefill { get; } = new(nameof(DailyRefill), SessionEntryStage.AfterSnapshot);

    /// <summary>The supplement frames, composed from the snapshot after the refill.</summary>
    public static SessionEntrySlot PrePublicationSupplement { get; } = Body(nameof(PrePublicationSupplement), SessionEntryStage.AfterSnapshot);

    // ---- post-publication --------------------------------------------------------------------------------------

    public static SessionEntrySlot Ruins { get; } = new(nameof(Ruins), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Write, SessionEntryProtection.Recipient, unitName: "RecoverDarkElfRuinsRewards");

    /// <summary>The online ticket refills; each registration is a next step in a unit of its own, named by it.</summary>
    public static SessionEntrySlot TicketRefill { get; } = new(nameof(TicketRefill), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Steps, SessionEntryProtection.Recipient);

    public static SessionEntrySlot SeriaDecorationLogin { get; } = new(nameof(SeriaDecorationLogin), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Write, SessionEntryProtection.Recipient, tolerant: true);

    public static SessionEntrySlot AdventurerTrainingLogin { get; } = new(nameof(AdventurerTrainingLogin), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Write, SessionEntryProtection.Recipient, tolerant: true);

    public static SessionEntrySlot FishingLogin { get; } = new(nameof(FishingLogin), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Write, SessionEntryProtection.Recipient, tolerant: true);

    public static SessionEntrySlot PhoenixStarterMail { get; } = new(nameof(PhoenixStarterMail), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Write, SessionEntryProtection.Session, tolerant: true);
    public static SessionEntrySlot Hotkeys { get; } = new(nameof(Hotkeys), SessionEntryStage.PostPublication);
    public static SessionEntrySlot Town { get; } = new(nameof(Town), SessionEntryStage.PostPublication,
        projectionAccess: SessionEntryProjectionAccess.Projections);
    public static SessionEntrySlot HotDealAnnouncement { get; } = new(nameof(HotDealAnnouncement), SessionEntryStage.PostPublication);
    public static SessionEntrySlot SeriaCommission { get; } = new(nameof(SeriaCommission), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Steps, SessionEntryProtection.Recipient, tolerant: true);
    public static SessionEntrySlot AntonArrival { get; } = new(nameof(AntonArrival), SessionEntryStage.PostPublication);
    public static SessionEntrySlot RelationPresence { get; } = new(nameof(RelationPresence), SessionEntryStage.PostPublication);
    public static SessionEntrySlot GuildPresence { get; } = new(nameof(GuildPresence), SessionEntryStage.PostPublication);
    public static SessionEntrySlot PvpLobby { get; } = new(nameof(PvpLobby), SessionEntryStage.PostPublication,
        projectionAccess: SessionEntryProjectionAccess.Outbox);
    public static SessionEntrySlot TrailingEquipmentLock { get; } = Body(nameof(TrailingEquipmentLock), SessionEntryStage.PostPublication);
    public static SessionEntrySlot Quests { get; } = new(nameof(Quests), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Write, unitName: "SynchronizeSelectedCharacterQuests");
    public static SessionEntrySlot Pet { get; } = new(nameof(Pet), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Write, unitName: "ReviveSelectedCharacterPet");
    public static SessionEntrySlot Weakness { get; } = new(nameof(Weakness), SessionEntryStage.PostPublication);
    public static SessionEntrySlot PremiumService { get; } = Body(nameof(PremiumService), SessionEntryStage.PostPublication);
    public static SessionEntrySlot ItemUsage { get; } = new(nameof(ItemUsage), SessionEntryStage.PostPublication);
    public static SessionEntrySlot UsageQuotas { get; } = new(nameof(UsageQuotas), SessionEntryStage.PostPublication);
    public static SessionEntrySlot Sao { get; } = new(nameof(Sao), SessionEntryStage.PostPublication);
    public static SessionEntrySlot LotteryExperiment { get; } = new(nameof(LotteryExperiment), SessionEntryStage.PostPublication);
    public static SessionEntrySlot GuildAttendance { get; } = new(nameof(GuildAttendance), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Steps, tolerant: true);
    public static SessionEntrySlot GuildContribution { get; } = new(nameof(GuildContribution), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Steps, tolerant: true);
    public static SessionEntrySlot GuildDungeon { get; } = new(nameof(GuildDungeon), SessionEntryStage.PostPublication);
    public static SessionEntrySlot GuildVolunteer { get; } = new(nameof(GuildVolunteer), SessionEntryStage.PostPublication,
        SessionEntryBoundary.Steps, SessionEntryProtection.Session);

    public static IReadOnlyList<SessionEntrySlot> Ordered { get; } = Checked(
    [
        RosterRefreshVeto,

        ExpiredItems,
        ContractPuppets,
        Housing,
        DungeonEffectRecovery,
        EquipmentLockCompletion,
        AchievementPreparation,
        TitlePreparation,
        DailyChallengePreparation,
        GrowthEquipmentLogin,
        LuckyPickLogin,
        PairPuzzleLogin,
        ExpertSkillReconciliation,
        SkillGroupInitialization,

        SpawnPlacement,
        ContainerLease,
        BatchOpening,
        BatchAfterUserState,
        BatchAfterGuildMember,
        BatchBody,
        BatchAfterHotkeys,
        BatchEvents,
        BatchAfterTownReady,
        BatchWallet,
        BatchRelations,
        BatchClosing,
        BatchTail,
        DailyRefill,
        PrePublicationSupplement,

        Ruins,
        TicketRefill,
        SeriaDecorationLogin,
        AdventurerTrainingLogin,
        FishingLogin,
        PhoenixStarterMail,
        Hotkeys,
        Town,
        HotDealAnnouncement,
        SeriaCommission,
        AntonArrival,
        RelationPresence,
        GuildPresence,
        PvpLobby,
        TrailingEquipmentLock,
        Quests,
        Pet,
        Weakness,
        PremiumService,
        ItemUsage,
        UsageQuotas,
        Sao,
        LotteryExperiment,
        GuildAttendance,
        GuildContribution,
        GuildDungeon,
        GuildVolunteer,
    ]);

    /// <summary>The position of <paramref name="slot"/> in <see cref="Ordered"/>, or -1 when it is not listed.</summary>
    internal static int OrderOf(SessionEntrySlot? slot)
    {
        for (var index = 0; index < Ordered.Count; index++)
            if (ReferenceEquals(Ordered[index], slot)) return index;
        return -1;
    }

    /// <summary>What makes <paramref name="slots"/> unusable as an entry order; empty for a consistent one.</summary>
    /// <remarks>
    /// Stages never step back, so one pass per stage runs every slot of it. Only a post-publication slot may have a
    /// transaction of its own, because before publication everything shares the stage's one transaction and
    /// admission writes nothing durable. Tolerating a failure means rolling back only that participant, which needs a
    /// transaction of its own; a protected session is declared on such a transaction. The body is the entry's own
    /// projection and never has a transaction or a failure that the entry survives.
    /// </remarks>
    internal static IReadOnlyList<string> Inconsistencies(IReadOnlyList<SessionEntrySlot> slots)
    {
        var problems = new List<string>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < slots.Count; index++)
        {
            var slot = slots[index];
            if (!names.Add(slot.Name)) problems.Add($"{slot.Name} is listed twice");
            if (index > 0 && slot.Stage < slots[index - 1].Stage)
                problems.Add($"{slot.Name} ({slot.Stage}) comes after {slots[index - 1].Name} ({slots[index - 1].Stage})");
            if (slot.Boundary != SessionEntryBoundary.None && slot.Stage != SessionEntryStage.PostPublication)
                problems.Add($"{slot.Name} has a transaction of its own before publication");
            if (slot.ProjectionAccess != SessionEntryProjectionAccess.None
                && (slot.Stage != SessionEntryStage.PostPublication || slot.Boundary != SessionEntryBoundary.None
                    || slot.Owner != SessionEntrySlotOwner.Participant))
                problems.Add($"{slot.Name} gives shared projection access outside a post-publication participant without a transaction");
            if (slot.Tolerant && slot.Boundary == SessionEntryBoundary.None)
                problems.Add($"{slot.Name} tolerates failures without a transaction of its own");
            if (slot.Protection != SessionEntryProtection.None && slot.Boundary == SessionEntryBoundary.None)
                problems.Add($"{slot.Name} protects a session without a transaction of its own");
            if (slot.Owner == SessionEntrySlotOwner.EntryBody
                && (slot.Tolerant || slot.Boundary != SessionEntryBoundary.None || slot.Stage < SessionEntryStage.AfterSnapshot))
                problems.Add($"{slot.Name} places the entry body with a boundary, a tolerance or before the snapshot");
        }

        return problems;
    }

    private static SessionEntrySlot Body(string name, SessionEntryStage stage) =>
        new(name, stage, owner: SessionEntrySlotOwner.EntryBody);

    private static IReadOnlyList<SessionEntrySlot> Checked(IReadOnlyList<SessionEntrySlot> slots)
    {
        var problems = Inconsistencies(slots);
        if (problems.Count > 0)
            throw new InvalidOperationException("The session entry slot table is inconsistent: " + string.Join("; ", problems));
        return slots;
    }
}
