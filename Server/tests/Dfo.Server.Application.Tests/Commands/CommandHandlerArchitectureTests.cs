using System.Reflection;
using Dfo.Server.Abstractions.Characters;
using Dfo.Server.Abstractions.Parties;
using Dfo.Server.Application.Commands;
using Dfo.Server.Protocol.Channel.Connect;

namespace Dfo.Server.Application.Tests.Commands;

/// <summary>
/// What a command handler is allowed to be given.
/// </summary>
/// <remarks>
/// A command handler drives one business action, and everything it needs to do that reaches it as
/// a domain shape: a domain service, or a domain store. Instances and snapshots are not on this
/// list because they are not injected -- a domain service hands out the instance, and a snapshot
/// arrives as a field of the command itself.
/// <para>
/// The rule is decided from the type rather than from a list of approved type names. A list would
/// have to be maintained by hand, and a rule nobody maintains is the same as no rule: this
/// repository already has one such list, in <c>AGENTS.md</c>, which drifted until eight message
/// handlers broke it while every check stayed green.
/// </para>
/// </remarks>
[Trait("Category", "Unit")]
public sealed class CommandHandlerArchitectureTests
{
    /// <summary>
    /// Types that are not domain shapes and are still allowed, each with the reason it is allowed.
    /// </summary>
    /// <remarks>
    /// This is the one hand-kept list, and it is meant to stay short. An entry belongs here only
    /// when it is either an ambient platform capability or an explicitly named domain boundary
    /// whose accepted ubiquitous-language name intentionally does not use the canonical suffix.
    /// </remarks>
    private static readonly IReadOnlyDictionary<Type, string> Exempt =
        new Dictionary<Type, string>
        {
            [typeof(Dfo.Server.Abstractions.World.IDungeonCardPresentationControl)] = "仅原翻牌生产者的固定两阶段与精确取消，不提供world或任意调度能力。",
            [typeof(Dfo.Server.Abstractions.World.IDungeonDepartureTrigger)] = "仅在域离场单元返回后交出副本离开事实，由协议参与者执行既有登记表移除、Buff 清除与翻牌取消；不提供事务、发件箱或任意调度。",
            [typeof(Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntryCoordinator)] =
                "选角进入编排方：执行选角固定步骤，并按唯一槽位表执行已登记进入参与者的固定入场阶段，持有其事务边界与帧登记；不授CMD事务、发件箱或任意调度，不认识具体功能，不派发其它CMD。",
            [typeof(Dfo.Server.Protocol.Game.UseStackable.StackableUseOutcomes)] =
                "道具使用结果组帧表：按结果类型把已提交的活动结果交给登记的组帧方，只产出回包之后的帧；不授事务、发件箱或任意调度，不认识具体活动；其后的每个组帧方受同一依赖守卫检查。",
            [typeof(Dfo.Server.Protocol.Game.QuestClearCoupon.QuestClearCouponActions)] =
                "堆叠动作码分派表：按动作码（共用动作码再按物品）把当前 CMD 的写单元与回包交给登记的动作方，在调用者的 CMD 中执行；不授事务、发件箱或任意调度，不认识具体活动，不派发其它 CMD；其后的每个动作方受同一依赖守卫检查。",
            [typeof(Dfo.Server.Protocol.Game.SendChat.ChatCommands)] =
                "区域聊天指令分派表：按首词与固定截获阶段把当前聊天 CMD 交给已登记的指令参与者，在调用者的 CMD 中执行；不授事务、发件箱或任意调度，不认识具体活动，不派发其它 CMD；其后的每个参与者与 handler 受同一依赖守卫检查。",
            [typeof(Dfo.Server.Protocol.Game.ManagedEvents.ManagedEventClientProjection)] =
                "托管活动客户端组帧：按登记的时机与锚点向参与者取帧，参与者只读领域事实；不授事务、发件箱或任意调度，不认识具体活动，帧由调用的 CMD 登记。",
            [typeof(TimeProvider)] =
                "环境时钟。它不是这个游戏知道的任何东西，注入它是为了让时间在测试里可控。",
            [typeof(Dfo.Server.Abstractions.Effects.IReplayStateProjectionSink)] = "仅Joust首次成功在独立当前态读取后登记Inventory与Joust快照；不嵌套派发或授raw。",
            [typeof(Dfo.Server.Abstractions.Sessions.ISelectedSessionSnapshotQuery)] = "仅Joust按原采样点取得广播的精确选中集；只读、不调度或修改状态。",
            [typeof(Dfo.Server.Application.DomainEvents.ICommandDomainEventConsumption)] = "仅事件注册分发及原可靠消费/重试阶段，不向CMD暴露持久化或动态解析。",
            [typeof(Dfo.Server.Application.Scheduling.ICommandScheduledTaskDispatch)] = "仅已注册typed计划任务的固定分发，不传业务委托或world输入。",
            [typeof(ICommandConnectionLifecycle)] = "仅连接生命周期typed注册分发与原深度降级，不接受任意业务委托。",
            [typeof(Dfo.Server.Application.Sessions.Lifecycle.ICommandGhostCleanup)] =
                "仅清理当前无来源生命周期 CMD 取走的幽灵批，经既有精确会话离开执行；无通用信箱读写及调度权。",
            [typeof(ICommandSessionDeparture)] = "只执行已批准入口的固定精确会话离开，不授正常工作、通用恢复或事务。",
            [typeof(ICommandFailureAudit)] = "仅已声明审计能力的命令在声明单元失败后的一次固定审计；不恢复普通写入或登记。",
            [typeof(ICommandWorkUnits)] = "当前CMD的显式事务边界，不派发其它CMD。",
            [typeof(Dfo.Server.Abstractions.Networking.ICommandMessageOutbox)] = "只登记当前CMD的消息，不等待传输。",
            [typeof(Dfo.Server.Abstractions.Networking.ICommandConnectionClosures)] = "只登记精确连接关闭。",
            [typeof(Dfo.Server.Abstractions.DomainEvents.ICommandProjections)] = "只登记即时投影，不发布领域事实。",
            [typeof(Dfo.Server.Protocol.Game.IGameCommandOutbox)] = "Protocol所有的CMD/NOTI强类型登记。",
            [typeof(Dfo.Server.Abstractions.Execution.IOutboundOrdering)] = "显式收件人的登记顺序组。",
            [typeof(Dfo.Server.Protocol.Game.AntonRaid.AntonRaidSquadProjection)] =
                "仅攻坚编组的客户端队伍编号映射和队伍快照登记，编组规则与事务留在原位。",
            [typeof(Dfo.Server.Protocol.Game.AntonRaid.AntonRaidRewardProjection)] =
                "仅读取当前收件人并登记攻坚结算和奖励资产帧，不发放奖励或开启事务。",
            [typeof(Dfo.Server.Protocol.Game.MarriageProposal.MarriageEndProjection)] =
                "婚姻关系关闭提交后刷新指定角色的选中会话，复用城镇迁移和已有空态帧。",
            [typeof(Dfo.Server.Protocol.Game.TownProjection.TownReturnProjection)] =
                "仅为已确定的回城受众组装城镇帧与固定托管活动锚点，不开启事务、不登记帧。",
            [typeof(Dfo.Server.Protocol.Game.DungeonTownReturnProjection)] =
                "仅对指定会话执行已批准的返回城镇及其固定帧序，不选择副本或开启工作单元。",
            [typeof(Dfo.Server.Protocol.Game.DungeonEntry.DungeonEntryCoordinator)] =
                "选图与城镇酷跑入口共用的固定入场阶段，在调用者的 CMD 中执行，不派发其它 CMD。",
            [typeof(Dfo.Server.Protocol.Game.Dungeons.DungeonRunDeliveryRegistry)] =
                "Protocol 自有的副本投影受众登记表：冻结 run 开始时的选中会话代次，供投递前比对当前会话；只登记、查找与移除受众，不读写世界、不开启事务。离场移除由离场参与者执行。",
            [typeof(Dfo.Server.Protocol.Game.StreetAssault.StreetAssaultBattleProjection)] =
                "登记已提交的街决斗入场、开战与回城投影，事务由命令持有。",
            [typeof(Dfo.Server.Protocol.Game.PublicUpgradeProjection)] =
                "仅登记公开强化房间与城镇受众的投影，状态推进与资产事务由所属领域和命令持有。",
            [typeof(IPartyService)] =
                "队伍聚合的权威边界按领域语言明确命名为 PartyService；用户要求该名称不追加 Domain 后缀。",
        };

    private interface IPretendLifecycleDispatch;
    private interface IPretendScheduledDispatch;
    private interface IPretendEventConsumption;
    private interface IPretendOutbox;
    private interface IPretendSnapshotQuery;
    private interface IPretendCardPresentationControl { void Cancel(); }
    private interface IPretendAltarSchedulerWakeSignal { void Wake(); }

    private static readonly Assembly Abstractions = typeof(ICharacterDomainService).Assembly;

    /// <summary>
    /// The sweep actually finds handlers.
    /// </summary>
    /// <remarks>
    /// Without this, a reflection query that stopped matching -- a renamed contract, a moved
    /// assembly -- would turn every check below into an assertion about an empty sequence, and an
    /// empty sequence has no violations in it.
    /// </remarks>
    [Fact]
    public void TheSweepFindsTheCommandHandlers() =>
        Assert.NotEmpty(ProductionCommandHandlers());

    /// <summary>
    /// Participants run part of a command inside that command -- a chat command's business action, the frames
    /// that present an item use outcome -- so the sweep covers them as well as the handlers.
    /// </summary>
    /// <remarks>
    /// Moving work out of a handler into a participant must not move it out of the dependency rule: a dispatch
    /// table is exempt only because every participant behind it is checked here.
    /// </remarks>
    [Theory]
    [InlineData(typeof(Dfo.Server.Protocol.Game.SendChat.IChatCommandParticipant))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.UseStackable.IStackableUseOutcomeFrames))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.QuestClearCoupon.IQuestClearCouponAction))]
    public void TheSweepFindsTheCommandParticipants(Type contract)
    {
        Assert.Contains(contract, ParticipantContracts);
        var swept = ProductionCommandWorkflows().ToHashSet();
        var participants = Implementations(contract).ToArray();
        Assert.NotEmpty(participants);
        Assert.All(participants, participant => Assert.Contains(participant, swept));
    }

    [Fact]
    public void ProductionCommandHandlers_OnlyTakeDomainShapes() =>
        Assert.Empty(DependencyViolations(ProductionCommandWorkflows()));

    /// <summary>A chat command participant that reaches past the vocabulary is reported like a handler would be.</summary>
    [Fact]
    public void AChatCommandParticipantOutsideTheVocabularyIsReported() =>
        Assert.Equal(
            ["ForbiddenChatParticipant(ICharacterTable characters)", "ForbiddenChatParticipant(ICommandBus bus)"],
            DependencyViolations([typeof(ForbiddenChatParticipant)]));

    private sealed class ForbiddenChatParticipant(ICommandBus bus, Dfo.Server.Abstractions.Persistence.ICharacterTable characters,
        ICommandWorkUnits units) : Dfo.Server.Protocol.Game.SendChat.IChatCommandParticipant
    {
        public string Command => "!forbidden";
        public Dfo.Server.Protocol.Game.SendChat.ChatCommandStage Stage => Dfo.Server.Protocol.Game.SendChat.ChatCommandStage.AfterChecks;
        public ValueTask<bool?> HandleAsync(Dfo.Server.Protocol.Game.SendChat.ChatCommandLine line, CancellationToken ct) =>
            ValueTask.FromResult<bool?>(bus is null || characters is null || units is null);
    }

    private static string[] DependencyViolations(IEnumerable<Type> workflows)
    {
        return workflows
            .SelectMany(handler => handler.GetConstructors()
                .SelectMany(constructor => constructor.GetParameters())
                .Select(parameter => (Handler: handler, Parameter: parameter)))
            .Where(candidate => !IsPermitted(candidate.Parameter.ParameterType))
            .Select(candidate =>
                $"{candidate.Handler.Name}({candidate.Parameter.ParameterType.Name} "
                    + $"{candidate.Parameter.Name})")
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// A command handler that dispatched another command would hide half a use case behind the
    /// first one, so the pipeline could neither order nor report it.
    /// </summary>
    /// <remarks>
    /// The whitelist above already refuses <see cref="ICommandBus"/>, because it is neither a
    /// domain service nor a domain store. This stays as its own check because it is its own rule:
    /// it would still hold if the vocabulary changed.
    /// </remarks>
    [Fact]
    public void ProductionCommandHandlers_DoNotDependOnCommandBus()
    {
        var violations = ProductionCommandWorkflows()
            .Where(type => type.GetConstructors().Any(constructor =>
                constructor.GetParameters().Any(parameter =>
                    parameter.ParameterType == typeof(ICommandBus))))
            .Select(type => type.FullName)
            .ToArray();

        Assert.Empty(violations);
    }

    /// <summary>
    /// The rule refuses what it is meant to refuse.
    /// </summary>
    /// <remarks>
    /// Without this, a rule that accepted everything would pass the check above just as quietly as
    /// a repository with no violations. The types below stand for the four ways the injection
    /// surface has actually gone wrong here: reaching a single table, reaching a storage seam,
    /// reaching a container, and dispatching another command; the two senders stand for a command
    /// calling a sender itself (AC-011).
    /// </remarks>
    [Theory]
    [InlineData(typeof(Dfo.Server.Abstractions.Persistence.ICharacterTable))]
    [InlineData(typeof(Dfo.Server.Abstractions.Sessions.ISelectedSessionPositionPersistence))]
    [InlineData(typeof(ICommandBus))]
    [InlineData(typeof(Dfo.Server.Abstractions.Networking.INetworkMessageSender))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.IGameMessageSender))]
    [InlineData(typeof(Dfo.Server.Abstractions.Networking.INetworkConnectionCloser))]
    [InlineData(typeof(Dfo.Server.Abstractions.Execution.IGameplayQueue))]
    [InlineData(typeof(Dfo.Server.Application.Execution.GameplayExecutor))]
    [InlineData(typeof(IServiceProvider))]
    [InlineData(typeof(IPretendLifecycleDispatch))]
    [InlineData(typeof(IPretendScheduledDispatch))]
    [InlineData(typeof(IPretendEventConsumption))]
    [InlineData(typeof(IPretendOutbox))]
    [InlineData(typeof(IPretendSnapshotQuery))]
    [InlineData(typeof(IPretendCardPresentationControl))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.CardReward.DungeonCardPresentationCoordinator))]
    [InlineData(typeof(IPretendAltarSchedulerWakeSignal))]
    [InlineData(typeof(Dfo.Server.Abstractions.World.IDungeonDeadlineWake))]
    [InlineData(typeof(Dfo.Server.Application.World.DungeonDeadlineScheduler))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.Party.PartyNotificationDelivery))]
    [InlineData(typeof(IEnumerable<IServiceProvider>))]
    [InlineData(typeof(IEnumerable<Dfo.Server.Abstractions.Persistence.ICharacterTable>))]
    [InlineData(typeof(IEnumerable<IPretendScheduledDispatch>))]
    [InlineData(typeof(string))]
    [InlineData(typeof(Dfo.Server.Application.Sessions.Lifecycle.GhostSessionMailbox))]
    [InlineData(typeof(Dfo.Server.Application.Sessions.Lifecycle.SessionDepartureCoordinator))]
    [InlineData(typeof(Dfo.Server.Abstractions.Sessions.Lifecycle.ISessionDepartureNoticeDelivery))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.Dungeons.Departure.DungeonDepartureCoordinator))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.Dungeons.Departure.IDungeonDepartureParticipant))]
    [InlineData(typeof(IEnumerable<Dfo.Server.Protocol.Game.Dungeons.Departure.IDungeonDepartureParticipant>))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.Dungeons.DungeonDeliveryDepartureParticipant))]
    [InlineData(typeof(IEnumerable<Dfo.Server.Abstractions.Inventory.OnlineTicketRefillRegistration>))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryParticipant))]
    [InlineData(typeof(IEnumerable<Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryParticipant>))]
    // What only the entry coordinator holds is no command's to take: the body, the trailing-frame switch, the
    // participant fence, and the lottery experiment switch only its participant reads.
    [InlineData(typeof(Dfo.Server.Protocol.Game.SelectCharacter.Entry.ISessionEntryBody))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.SelectCharacter.SelectCharacterDeliveryOptions))]
    [InlineData(typeof(Dfo.Server.Application.Transactions.IParticipantTransactionFence))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.StateSynchronization.LotteryCounterExperimentOptions))]
    // Participants are reached only through the dispatch table, never taken one by one.
    [InlineData(typeof(Dfo.Server.Protocol.Game.SendChat.IChatCommandParticipant))]
    [InlineData(typeof(IEnumerable<Dfo.Server.Protocol.Game.SendChat.IChatCommandParticipant>))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.UseStackable.IStackableUseOutcomeFrames))]
    [InlineData(typeof(IEnumerable<Dfo.Server.Protocol.Game.UseStackable.IStackableUseOutcomeFrames>))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.QuestClearCoupon.IQuestClearCouponAction))]
    [InlineData(typeof(IEnumerable<Dfo.Server.Protocol.Game.QuestClearCoupon.IQuestClearCouponAction>))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.Fishing.FishingChat))]
    public void ATypeOutsideTheVocabularyIsRefused(Type type) => Assert.False(IsPermitted(type));

    [Theory]
    [InlineData(typeof(Dfo.Server.Abstractions.World.IDungeonCardPresentationControl))]
    [InlineData(typeof(Dfo.Server.Abstractions.World.IDungeonDepartureTrigger))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.Dungeons.DungeonRunDeliveryRegistry))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.SelectCharacter.Entry.SessionEntryCoordinator))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.SendChat.ChatCommands))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.UseStackable.StackableUseOutcomes))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.QuestClearCoupon.QuestClearCouponActions))]
    [InlineData(typeof(ICharacterDomainService))]
    [InlineData(typeof(IPartyService))]
    [InlineData(typeof(Dfo.Server.Abstractions.Inventory.IItemDomainStore))]
    [InlineData(typeof(TimeProvider))]
    [InlineData(typeof(Dfo.Server.Abstractions.Sessions.ISelectedSessionSnapshotQuery))]
    [InlineData(typeof(Dfo.Server.Abstractions.Effects.IReplayStateProjectionSink))]
    [InlineData(typeof(ICommandConnectionLifecycle))]
    [InlineData(typeof(Dfo.Server.Application.Scheduling.ICommandScheduledTaskDispatch))]
    [InlineData(typeof(Dfo.Server.Application.DomainEvents.ICommandDomainEventConsumption))]
    [InlineData(typeof(ICommandSessionDeparture))]
    [InlineData(typeof(ICommandFailureAudit))]
    [InlineData(typeof(ICommandWorkUnits))]
    [InlineData(typeof(Dfo.Server.Abstractions.Networking.ICommandMessageOutbox))]
    [InlineData(typeof(Dfo.Server.Abstractions.Networking.ICommandConnectionClosures))]
    [InlineData(typeof(Dfo.Server.Abstractions.DomainEvents.ICommandProjections))]
    [InlineData(typeof(Dfo.Server.Protocol.Game.IGameCommandOutbox))]
    [InlineData(typeof(Dfo.Server.Abstractions.Execution.IOutboundOrdering))]
    [InlineData(typeof(Microsoft.Extensions.Logging.ILogger<CommandHandlerArchitectureTests>))]
    public void ADomainShapeOrANamedExemptionIsPermitted(Type type) => Assert.True(IsPermitted(type));

    /// <summary>Every exemption states why it is one.</summary>
    [Fact]
    public void EveryExemptionCarriesItsReason() =>
        Assert.All(Exempt, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Value)));

    [Fact]
    public void ActualProtocolRegistrationsAreCoveredByTheStructuralSweep()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        new Dfo.Server.Protocol.ProtocolModule().ConfigureServices(services,
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        var registrations = services.Where(descriptor => descriptor.ServiceType == typeof(CommandHandlerRegistration))
            .Select(descriptor => Assert.IsType<CommandHandlerRegistration>(descriptor.ImplementationInstance)).ToArray();
        Assert.NotEmpty(registrations);
        Assert.Contains(registrations, entry => entry.Route == CommandRouteKind.Internal);
        Assert.Contains(registrations, entry => entry.Route == CommandRouteKind.Protocol);
        var swept = ProductionCommandHandlers().ToHashSet();
        Assert.All(registrations, entry => Assert.Contains(entry.HandlerType, swept));
        Assert.All(registrations.Select(entry => entry.HandlerType).Distinct(), handler =>
            Assert.Empty(IncompleteCollaborations(handler)));
    }

    [Fact]
    public void ProductionCommandsOwnTheirWorkflowAndRequireCompleteCollaborations() =>
        Assert.All(ProductionCommandWorkflows(), handler => Assert.Empty(IncompleteCollaborations(handler)));

    [Theory]
    [InlineData(typeof(InheritedWorkflow), "A command inherits a shared class.")]
    [InlineData(typeof(NullableCollaboration), "characters is an incomplete nullable collaboration.")]
    [InlineData(typeof(MissingCollaboration), "characters defaults to a missing collaboration.")]
    [InlineData(typeof(DeferredCollaboration), "characters supplies executable capability.")]
    public void StructuralRuleRejectsRealIncompleteShapes(Type handler, string reason) =>
        Assert.Contains(reason, IncompleteCollaborations(handler));

    [Fact]
    public void CompleteDependenciesAndNullableBusinessValuesAreDifferentShapes()
    {
        Assert.Empty(IncompleteCollaborations(typeof(CompleteCollaboration)));
        Assert.True(IsPermitted(typeof(ICommandWorkUnits)));
        var input = new OptionalBusinessInput(null);
        Assert.Null(input.Character);
        Func<int, int> pureTransform = value => value + 1;
        Assert.Equal(2, pureTransform(1));
    }

    private static string[] IncompleteCollaborations(Type handler)
    {
        var violations = new List<string>();
        if (handler.BaseType != typeof(object)) violations.Add("A command inherits a shared class.");
        var nullability = new NullabilityInfoContext();
        foreach (var parameter in handler.GetConstructors().SelectMany(constructor => constructor.GetParameters()))
        {
            if (typeof(Delegate).IsAssignableFrom(parameter.ParameterType))
                violations.Add($"{parameter.Name} supplies executable capability.");
            if (!parameter.ParameterType.IsValueType && nullability.Create(parameter).ReadState != NullabilityState.NotNull)
                violations.Add($"{parameter.Name} is an incomplete nullable collaboration.");
            if (parameter.HasDefaultValue && parameter.DefaultValue is null)
                violations.Add($"{parameter.Name} defaults to a missing collaboration.");
        }
        return violations.ToArray();
    }

    private class SharedWorkflow;
    private sealed class InheritedWorkflow : SharedWorkflow;
    private sealed class NullableCollaboration(ICharacterDomainService? characters)
    { public ICharacterDomainService? Characters { get; } = characters; }
    private sealed class MissingCollaboration(ICharacterDomainService characters = null!)
    { public ICharacterDomainService Characters { get; } = characters; }
    private sealed class DeferredCollaboration(Func<ICharacterDomainService> characters)
    { public Func<ICharacterDomainService> Characters { get; } = characters; }
    private sealed class CompleteCollaboration(ICharacterDomainService characters, ICommandWorkUnits units)
    { public ICharacterDomainService Characters { get; } = characters; public ICommandWorkUnits Units { get; } = units; }
    private sealed record OptionalBusinessInput(Dfo.Server.Data.Characters.CharacterId? Character);

    private static IEnumerable<Type> ProductionCommandHandlers() =>
        new[] { typeof(ChannelConnectHandler).Assembly, typeof(Dfo.Server.Application.HttpOperations.HttpOperationCommand).Assembly }
            .Distinct().SelectMany(assembly => assembly.GetTypes())
            .Where(type => !type.IsAbstract && type.GetInterfaces().Any(contract =>
                contract.IsGenericType
                && contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)));

    /// <summary>The production types that carry out a command's business action.</summary>
    private static IEnumerable<Type> ProductionCommandWorkflows() =>
        ProductionCommandHandlers().Concat(ParticipantContracts.SelectMany(Implementations)).Distinct();

    /// <summary>The contracts whose implementations a command dispatches to through an exempt table.</summary>
    private static readonly Type[] ParticipantContracts =
    [
        typeof(Dfo.Server.Protocol.Game.SendChat.IChatCommandParticipant),
        typeof(Dfo.Server.Protocol.Game.UseStackable.IStackableUseOutcomeFrames),
        typeof(Dfo.Server.Protocol.Game.QuestClearCoupon.IQuestClearCouponAction),
    ];

    private static IEnumerable<Type> Implementations(Type contract) =>
        contract.Assembly.GetTypes().Where(type => !type.IsAbstract && contract.IsAssignableFrom(type));

    private static bool IsPermitted(Type type) => Exempt.ContainsKey(type) || IsDomainShape(type)
        || type == typeof(Microsoft.Extensions.Logging.ILogger)
        || type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Microsoft.Extensions.Logging.ILogger<>);

    /// <summary>
    /// A domain shape is an interface the seam layer publishes whose name says which of the two it
    /// is.
    /// </summary>
    /// <remarks>
    /// Both halves matter. The suffix alone would let a type inside <c>Application</c> or
    /// <c>Protocol</c> claim to be a seam by naming itself one; the assembly alone would admit
    /// every table gateway and registry the seam layer also declares.
    /// </remarks>
    private static bool IsDomainShape(Type type) =>
        type.IsInterface
        && type.Assembly == Abstractions
        && (type.Name.EndsWith("DomainService", StringComparison.Ordinal)
            || type.Name.EndsWith("DomainStore", StringComparison.Ordinal));
}
