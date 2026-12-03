# 构建、运行与测试排障

构建或排查测试失败前阅读。CI 门、PR 审核合并、完整发布验证及版本规则统一见
[server-ci-release.md](server-ci-release.md)。

## 构建与运行

SDK 选择以 [global.json](../global.json) 为准：`10.0.100`、`rollForward: latestMajor`，
不锁小版本；Nullable、TreatWarningsAsErrors 和 Deterministic 由
[Directory.Build.props](../Server/Directory.Build.props) 开启。

在仓库根目录构建：

```bash
dotnet build Server/86JP.Server.slnx
```

Host 的 content root 是可执行程序目录。开发构建后可在输出目录运行：

```bash
cd Server/src/Dfo.Server.Host/bin/Debug/net10.0
Networking__Enabled=true dotnet Dfo.Server.Host.dll
```

上述环境变量写法适用于 POSIX shell。Windows 使用 PowerShell 的 `$env:Networking__Enabled = 'true'`，
然后运行 `dotnet Dfo.Server.Host.dll` 或 `Dfo.Server.Host.exe`。
默认网络、Launcher HTTP 与 GM 开关均关闭；端口与配置默认值直接查
[appsettings.json](../Server/src/Dfo.Server.Host/appsettings.json)，避免在指南中维护另一份端口表。
配置 `Database:Path` 决定 SQLite 位置；PVF 使用 `PVF_ARCHIVE_PATH` 或程序目录的 `Data/Pvf/Script.pvf`。
组件开关、配置覆盖顺序、预热及缺失／损坏 PVF 的不同处理见
[宿主组件组合](host-component-composition.md)。

## 选择验证范围

```bash
# 与 PR 相同的服务端 Unit 分类（含架构／结构守护）；完整 CI 还包含 GM 前端与报告判据
dotnet test Server/86JP.Server.slnx --filter 'Category=Unit'

# 本地完整服务端测试
PVF_ARCHIVE_PATH=/path/to/Script.pvf dotnet test Server/86JP.Server.slnx -c Release \
  --logger 'trx;LogFilePrefix=full' --logger 'console;verbosity=detailed' > /tmp/dnf-server-tests.log 2>&1
```

上面的日志重定向适用于 POSIX shell；其他平台选择可写的日志路径并保留完整 stdout/stderr。
真实 PVF 依赖测试缺少档案时会明确跳过；Host.Tests 含打包进程与真实 TCP 验证。
全量测试必须保存完整输出、失败用例、异常、栈与最终退出状态，不能用过滤后的摘要替代失败身份。
修改玩法状态的测试经 `Server/tests/Support/TestGameplay.cs` 进入执行器，不能绕运行期保护。
测试选择依据实际行为与风险，类名命中不等于覆盖；检查拒绝点时也检查所有能制造该状态的写入方。

### Unit 覆盖率

先运行完整 Unit。Coverlet 插桩会向被检查的方法注入计数调用，采集时单独排除 IL 调用白名单守护。
完整 Unit 中的该守护仍需在无插桩时通过。普通测试与插桩采集应顺序运行，避免共享同一套正在被插桩的程序集。

```bash
env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'
il_guard=Dfo.Server.Application.Tests.Execution.Outbox.GhostSessionOutboxTests.Completion_checks_only_the_frozen_target_array_and_prepared_set
env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build \
  --filter "Category=Unit&FullyQualifiedName!=$il_guard" --collect 'XPlat Code Coverage' \
  --results-directory /tmp/dnf-unit-coverage
```

需要与现有覆盖率基线对比时，给采集命令加上 `--settings <配置文件>`，配置如下。

```xml
<RunSettings>
  <DataCollectionRunSettings>
    <DataCollectors>
      <DataCollector friendlyName="XPlat code coverage">
        <Configuration>
          <Format>cobertura,opencover</Format>
          <DeterministicReport>false</DeterministicReport>
          <UseSourceLink>false</UseSourceLink>
        </Configuration>
      </DataCollector>
    </DataCollectors>
  </DataCollectionRunSettings>
</RunSettings>
```

对比使用 OpenCover 的 `Server/src/` 序列点和分支点。跨测试项目对同一个源码行只计一次，
同一个分支按文件、行号、方法、IL 偏移和路径编号合并。任一项目命中即计为命中。

## 失败归因

以下模式用于诊断，不能替代本次失败证据，也不自动免除回归。先取得完整身份，核对改动关联，
再按具体模式隔离复跑；未取到身份的失败只能报告取证缺口。复跑变绿不能单独证明无缺陷。

### SQLite 并行释放

有一条已知的 SQLite 并行释放偶发。**判别依据是三样一起看：**

1. 异常类型 `ObjectDisposedException: Cannot access a disposed object. Object name: 'SQLitePCL.sqlite3'`
2. 复跑即绿（必须实际复跑）
3. **栈根在下面这份清单内**

用于辨认的栈根：

| 栈根 | 见于 |
|---|---|
| `CharacterDatabaseSchema.KeepWritersAndReadersApart → SqliteCommand.ExecuteScalar` | `OutsideTransactionTests.ReadingACharacterOutsideAUseCaseIsAllowed`、`DarkKnightComboBookTests.APageTheEntryLoadWouldNotCarryIsRefused`、`DarkKnightComboBookTests.TwoBooksAskedForTheSameCharacterAreTheSameBook` |
| `ItemPathFrameTests.Storage.ReadAsync → SqliteCommand.ExecuteReaderAsync` | 同名用例 |
| `OneDatabaseOneParticipantTests.Fixture.ReadItemsAsync → SqliteCommand.ExecuteReaderAsync` | 同名用例 |
| `AchievementTitleBookTests.Fixture.Sql → SqliteCommand.ExecuteNonQuery` | `AchievementTitleBookTests.Real_title_replaces_mirror_in_one_transaction_and_refusal_or_rollback_preserves_old_wear` |
| `SqliteDatabaseParticipant.CommandAsync → SqliteConnection.BeginTransaction → SqliteCommand.ExecuteNonQuery` | `JoustIntegrationTests.Statistics_failure_rolls_back_mail_completion_and_accounting_marker_then_retry_counts_once` |

该类故障以异常与栈根识别，不能只凭用例名归因。
清单外的新栈根**不得直接归入**，要另给不归因的明证（改动与该路径无交集等），
确认之后把新栈根追加进这张表。

### PVF 随机奖励内容缺失

**身份三样一起看，用例名是其中一样**：

1. 用例 `IllusionTowerPublicFlowTests.Public_handlers_complete_real_pvf_tower_return_to_town_and_reenter`；
2. 异常 `InvalidDataException`，消息含 `[minimum level]` 与 `required field is missing`；
3. 栈根是 `PvfEquipmentDefinitionSource` 缺必填字段时的那次抛出（`PvfEquipmentDefinitionSource.RequiredInt`）。

单独复跑该用例 5 次全过，才归入这一已知模式。用例名是身份的一部分：随机奖励可能选中
PVF 中缺 `[minimum level]` 的装备，导致结算抛错，这仍是生产健壮性缺口。
同一内容异常栈出现在其他用例时，可能是另一处内容缺陷，不能套用上述归因。

### 用错 PVF：融合异界 7100 布局

服务端 PVF 与客户端 PVF 不是同一份：`Tool/PvfDimensionLayoutPatch` 只改服务端资源里
`dungeon/Impossible/dimension.dgn` 的 `[map specification]`，客户端资源保持原样。
**身份三样一起看：**

1. 用例 `DimensionDungeonTests.Fusion_real_content_builds_six_reachable_rooms_and_the_actual_boss_resource`
   或 `DimensionDungeonTests.All_six_real_cells_materialize_with_the_boss_and_personal_chronicle_loot`；
2. 异常 `InvalidDataException`，消息 `Dungeon '7100' maze '0': cell (1,0) has no compatible map for entrance 'Left'`；
3. 用 `Tool/PvfProbe` 的 `dump dungeon/Impossible/dimension.dgn` 读所用档案，`[map specification]` 从
   `map 1 0 53070` 开始（未打补丁）；打过补丁的是 `map 0 0 53070`。

三样都对上，就是档案没有这处布局修复，代码与用例无需改动；换带修复的 PVF 复跑应通过。
`Tool/PvfMirrorLayoutPatch`（Odesa.dgn）同属此类，但现有用例覆盖不到它改的那个迷宫。

本地全量测试基线为 SHA-256 前缀 `DF748896` 的服务端 `Script.pvf`。可用
`shasum -a 256 "$PVF_ARCHIVE_PATH"`（Windows 用 `Get-FileHash`）核对档案。用 `Tool/PvfProbe`
读取 `dungeon/Village/CartelArad/Odesa.dgn` 时，其第五个迷宫的 `[map specification]` 应无
`(3,0,11105)`、`(1,1,11101)`、`(1,2,11106)`、`(2,3,11108)`、`(6,3,11112)` 五项绑定。
该档案含 3536–3540 的副本条目，但 `town/town.lst` 没有城镇 100，`quest/quest.lst` 也未列出
20720、20722、20727、20728。巨龙恢复版验收需由 `GiantDragonDungeonTests` 读到城镇 100 的第 2 区入口
（世界地图 98），并验证任务、入场券和实际房间。

### 进程与 socket 超时

Host.Tests 和 Networking 集成测试在满载全量运行时可能因进程退出／连接就绪预算耗尽而报
`TaskCanceledException` 或 `OperationCanceledException`。先单独运行失败项目，区分资源竞争、
取消与行为断言失败；不能仅凭异常类型认定环境问题。保留全量和隔离运行两份证据。

### SQLite 先读后写竞争

两个连接分别开启 deferred 事务、先读同一个库后写时，另一事务提交会使旧读视图无法升级为写事务。
延长忙等待不能刷新视图；默认超时可能使调用方等待约 30 秒后才失败。
如业务允许重试，需要由用例拥有者重新执行整段事务，不能仅重试数据库里的单条写语句。
生产写工作单元通过唯一玩法执行器串行执行；直接操作 SQLite 的并行测试或外部工具仍可能产生此竞争。
现有路径不提供通用 BUSY 重试，不能在排障时假定它会自动恢复。
