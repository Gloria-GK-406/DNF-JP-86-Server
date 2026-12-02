---
kind: rks-verification
decision: pass
---

# 完成验证：活动存储成为在线会话活动的唯一回答者（spec-006）

- **被验证的结论**：在完成候选 `898ec98a8` 上，子 TaskContract revision 1 的 SC-1～SC-8 全部成立。候选范围是 Spec baseline `e0b8019bf` 之后、规划提交 `2bdf71c9d` 起的全部检查点。
- **运行环境**：macOS，.NET SDK 10，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`；全量运行时间为北京时间 2026-12-03 01:13～01:25。原始输出只保存在本地 scratchpad 的 `spec006/verify/`，仅作诊断用，本记录不依赖它。
- **完整结果评审**：[../reviews/change-review.md](../reviews/change-review.md)，结论 approved（范围 `e0b8019bf..abe7128e2`）。封存前的修正提交 `898ec98a8` 只改两处注释、删两条测试 using，处置写在评审文件末尾。

## 逐条结论

| SC | 结论 | 决定性证据 |
|---|---|---|
| SC-1 准入表征测试不改测试体并通过；改动的既有测试有记录 | 通过 | `git diff e0b8019bf 898ec98a8 -- '*AdmissionCharacterization*'` 为空，用例文件和夹具都没有改动。表征用例包含在下面的全量运行中：Application 中失败的只有基线已有项和 quota 一例（见 SC-7），Protocol 失败全部在基线内。既有测试的改动按类别记录在 `../spec-result.md`「测试改动」和各 TASK 的 Result 中。 |
| SC-2 每种活动唯一写入点与释放点，可追溯到 O 编号；不入存储的 O 编号有理由 | 通过 | `../spec-result.md`「写入点／释放点」覆盖 16 种。守护 `ActivitySoleWriterTests`（Unit，本次通过）按文件钉住写方，要求各文件的种类两两不相交且覆盖 16 种，`EndSession` 只允许出现在离开编排，并带违规反例。 |
| SC-3 回滚不生效、提交生效、同事务可见；无事务同步生效；三条离开入口与直接 API 离开后旧代次不再回答；离开步骤失败后仍失效 | 通过 | 以下 Unit 测试本次都通过：`CharacterActivityStoreTests`（暂存、回滚、立即、键别、`EndSession`）；各 owner 的写方测试，其中交易邀请走立即路径；`ActivityDepartureTests`（断线、回选、同连接顶替、跨连接顶替 4 例，按会话与按角色两种读法都只剩另一代次的条目）；`SessionDepartureCoordinatorTests.The_end_removes_the_leavers_activities_alone_even_when_steps_and_the_rest_of_the_end_fail`（直接调用离开编排 API，并注入失败）。 |
| SC-4 查询、准入、按角色入口、组队准入只读存储；委托删除；结构守护；写入口登记 | 通过 | 守护 (a) 本次通过：Activities 类型不引用 O1～O17 的 owner。读取器文件 `CharacterActivityReaders.cs` 已删除，`git grep` 中没有引用（见评审）。`GameplayStateCensusTests` 的输出把 `CharacterActivityStore` 列为 write entry，且它不在任何失败清单中。 |
| SC-5 平行索引逐项论证 | 通过 | `../tasks/TASK-07.md` Result 的论证表逐项列出剩余的生产使用方，结论是全部保留，没有删除项。完整结果评审认为「全部保留」站得住。 |
| SC-6 先双读对照、再删除委托 | 通过 | 对照提交 `b9abd4523` 的对照集合等于全部 16 种（`Compared == All` 的 Unit 用例在该提交通过）。该提交在 9 个测试工程上跑了全量，失败都在基线内，对照不一致为 0（见 `../tasks/TASK-05.md` Result 及其快速评审的独立复核）。删除读取器的提交 `f7a8a6b6d` 是它的后继。 |
| SC-7 构建、Unit、守护、全量、项目引用 | 通过 | 明细见下一节。 |
| SC-8 spec-result 各节 | 通过 | `../spec-result.md` 包含写入点表、论证表、对照结果、行为差异（有意变更为无；离开步骤失败后的差异按种类列出）、时序差异、测试改动、交给阶段 6／7 与根 SC-12 的事项，以及需实机确认事项（无）。 |

## SC-7 明细

- **Release 构建**：`dotnet build Server/86JP.Server.slnx -c Release --no-incremental`，0 警告，0 错误。
- **Unit**：`--filter "Category=Unit"` 逐个运行解决方案中的 9 个测试工程，全部通过。Persistence 和 DbMigrate 没有 Unit 用例。
- **三项非 Unit 守护**：失败身份与基线相同：
  - `GameplayWriteEntryTableTests`：8 个未分类成员（`EntryService` 2 个，`PartyService` 两个利息接口各 3 个）；
  - `GameplayStateCensusTests`：14 个未登记持有者；
  - `ItemLifetimeSourceTests`：`CeraShopRuleService.cs:123`。
- **全量（含 PVF）**：逐个运行 9 个测试工程，失败身份与 [baseline-failures.txt](baseline-failures.txt) 比对：

  | 工程 | 失败 | 基线外 |
  |---|---|---|
  | Application | 26 | 1：`MirrorDungeonEntryTests.Refused_mirror_entry_does_not_create_a_run_or_reserve_daily_entry(boundary: "quota")`，见下 |
  | Protocol | 27 | 0 |
  | Networking | 16 | 0 |
  | Host | 3 | 0 |
  | Persistence | 4 | 0（比对脚本标出的 2 例是 Theory 参数跨行被截断，按名称前缀与基线第 50、51 行对上） |
  | Infrastructure | 1 | 0 |
  | HttpApi、Pvf、DbMigrate | 0 | — |

  - 全部输出中对照钩子的文本 `Activity store disagrees` 出现 0 次。钩子已在 TASK-06 删除，这项检查只是确认没有残留。
  - **quota 一例的归因**：该用例按北京时间当天日期写入每日次数，而每日重置在 06:00，所以在北京时间 00:00～06:00 运行时必然失败，与本 Spec 无关。直接证据：同一时刻在 Spec baseline `e0b8019bf` 的临时工作树上单独运行，失败 1／通过 5（01:25:23 开始）；在完成候选上单独运行，失败 1／通过 5（01:25:51 结束）；两边的断言信息相同（期望 `DailyEntryLimitReached`，实际 null）。TASK-06、TASK-07 在两个不同提交上也观察到同样现象。本 Spec 没有改动镜像副本相关代码。
  - 已知时序不稳定的用例这次都没有出现在基线外。
- **项目引用**：`python3 -B Tool/ProjectReferences/check.py` 通过（13 个生产项目、32 条直接引用）。
