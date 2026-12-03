# 托管活动开发指南

托管活动是由 GM 配置有效期和启停、由服务端按查询时刻判定开放的运营功能，例如周签到、骑士马战和定时副本入口。角色在交易、副本或决斗中的运行态占用由 [角色活动准入](CurrentCharacterFacts.md#活动准入与同频道) 管理。

## 新增托管活动

1. 在玩法所属领域实现 `IManagedEventDeclaration`。在 `Definition` 中定义唯一的数字 `EventId`、稳定的 `TypeKey`、初始配置和 `SupportsNewSeason`。消费者通过 `Definition.EventId` 引用编号，玩法准入使用 `IEventManagementDomainService.IsOpenAsync<TDeclaration>`。
2. 仅实现所需的可选能力。宿主构建时读取声明、检查配置并验证 ID、类型键及各类定时行的顺序无冲突。
3. 在该领域的 `*Registration.cs` 中调用一次 `services.AddManagedEvent<YourEvent>()`。公用列表、变更和基础投影从登记读取贡献。
4. 需要专属协议帧时，在玩法对应的 Protocol 切片登记编码器和一个 `IManagedEventClientParticipant`，为所用锚点声明各自的顺序。
5. 重新生成类型清单 `Web/gm-admin/src/events/managed-event-types.json` 并运行前端测试；每新增或修改一个声明都必须做这一步，清单过期时 `ManagedEventTypeManifestTests` 会失败。需要标签、专属设置页或参数编辑器时，再按类型键接入 GM 页面登记表。具体入口见 [GM 活动页面](gm-web-admin.md#托管活动)。
6. 用隔离宿主测试公共管理和专属贡献。最小示例见 [ManagedEventExtensionTests](../Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline/ManagedEventExtensionTests.cs)，其中声明带一个 JSON 参数、一个定时副本和一个入场／刷新参与者。测试通过 GM HTTP 配置、拒绝非法参数和启停，经选角和刷新验证帧及锚点。

| 声明能力 | 提供内容 |
|---|---|
| `IManagedEventParameters` | 校验、规范化提交的 JSON，定义向 GM 返回的参数。默认值存于初始配置 |
| `IManagedEventActivationCheck` | 解释本活动能否启用，可提供启用时冻结的内部状态 |
| `IManagedEventConfigurationConstraint` | 在当前期次改期前执行专属约束。可读取世界状态，例如签到进度 |
| `IManagedEventInfoContribution` | 开放时提供 EVENT_INFO 条目 |
| `Definition.ScheduledTargets` | 按独立顺序声明定时副本、玩法或任务。关闭时仍发送关闭状态 |

## 通用变更与开放

`ManagedEventConfigurationDomainService` 在可写事务内校验修订号，统一处理配置、新建期次、启用和停用，保存递增修订号、修改人和时间。新建期次生成新期次键并默认停用，清除上一期冻结的内部状态。配置当前期次时执行声明提供的改期约束。

有效期须成对提交、开始早于结束，且落在协议可表达的 Unix 秒范围内。展示字段去掉首尾空白，标题 1–80、短名 1–40、说明 0–1000、开始与结束公告各 0–200 个 .NET 字符单位。拒绝空字符和无法以 UTF-8 编码的值。启停请求只携带动作、活动 ID 和修订号。变更中出现未声明的专属参数、夹带启停配置字段、无完整有效期的启用请求或不可用规则时，统一拒绝。周签到与比武也遵循这些检查。

`IEventPeriodRuleService` 计算包含开始、排除结束的有效区间。开放判断还检查声明是否可用。通知协调进度与玩法实际生效分开，见 [托管活动通知](EventsAndNotifications.md#托管活动通知)。

## 客户端组帧

参与者接受精确会话、同一时机采样的时间及相应上下文，只读取领域事实并返回帧。禁止参与者写状态、开启自己的事务或直接发包，外层负责组帧与登记。锚点顺序沿用协议流程，每次登记只允许一个相同锚点和顺序组合，回传的锚点必须已登记。

| 时机 | 输入和锚点 | 事务边界 |
|---|---|---|
| 选角入场 | 使用选角快照及其 `PreparedAt`。`EntryBeforeSkills` 在技能帧之前，`EntryAfterInformation` 在日历之后，`EntryAfterSchedules` 在定时行之后，`EntryFatigueAcceleration` 可用一个加速状态帧覆盖默认帧 | 参与者随发布前写事务读取，框架事务栅栏跨异步调用，阻止参与者另开事务。提交后按入场槽位登记 |
| 在线刷新 | 共享投影一次取时，传入精确会话及刷新原因。锚点是 `RefreshAfterInformation`、`RefreshAfterSchedules`、`RefreshTail` | 投递侧按收件人组帧，开始及返回前核对会话。通知处理遵循只读边界 |
| 回城 | 用调用方交付的角色快照、其采样时间和会话。帧接在 `AfterTownReturn`，缺活动快照时跳过 | 复用回城命令的投影及交付边界 |

入场栅栏保护发布前事务和快照一致性。刷新和回城属于既有命令或通知的只读投影，继续允许领域读口使用自己的读快照。两处没有入场协调者要求参与者加入的写事务，因此沿用参与者依赖守护来检查事务和出站接口，避免把入场的运行时栅栏语义扩到这两个路径。

## 数据归属

`event_configuration` 按活动 ID 保存修订号、通用配置、专属参数 JSON 和内部状态。通用配置负责期次与排期，参数由声明解释，内部状态用于冻结规则等内部用途。缺行时读声明的初始配置。通知协调水位保存在 `event_activation_state`。签到进度、赛况及其他玩法记录各归所属领域，数据库升级边界见 [迁移说明](DatabaseSchemaMigration.md)。
