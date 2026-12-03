# TASK-09 — 新增托管活动测试在 Windows 与真实 PVF 环境下的健壮性

## Task Unit Contract

- Revision: 1
- Outcome and references: 本任务新增的 `ManagedEvent*` 测试，在 Windows 上设置真实 PVF（`PVF_ARCHIVE_PATH`）运行全量测试时全部通过，并且不改变现有录制。这是最终验证中发现的问题，涉及 SC-1、AC-015。
  在家庭台式机（Windows）上，以 PVF `0.3.3-dev.1` 跑全量测试，与基线 `f451ab65d` 相比新增 12 项失败，全部是本任务新增的测试：
  - 10 项报临时 `test.db` 被占用：Windows 文件锁导致清理失败；
  - 1 项报 `Boss tower admission header is missing`：活动夹具在设置了 PVF 时加载了真实内容，但缺少 Boss 塔入场数据；
  - 1 项报类型清单过期：签出时被转成 CRLF，比较时没有归一化换行。

  详细失败名称与错误消息在家庭台式机的 `E:/Project/DNF/DNF-JP-86-Server/.worktrees/self-registering-activities-test/artifacts/user-test/pvf-test.log` 与同目录 `Document/用户测试记录.md`，摘要见上。
- Owned boundary: 只改 `Server/tests/**` 中本任务新增的托管活动测试、夹具与支撑代码。不改生产代码、不改录制文件。
- Required checks:
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEvent'` 通过；五份录制与清单逐字节不变。
  - 同一筛选在设置 `PVF_ARCHIVE_PATH` 时也通过（任一可用 PVF 均可，例如 `/Users/puxianguo/Downloads/Script.pvf`，它恰好缺少 Boss 塔入场头）。夹具必须与环境中的 PVF 无关。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 全部通过。
  - 全量测试失败集合不超出 `.local-evidence/baseline-full-failures.txt`。
  - Windows 上的复验由控制者在推送后安排。
- Dependencies: TASK-08
- Result review: not-required — 只改测试，Windows 复跑和带 PVF 的复跑能直接暴露问题是否解决。

## Detailed Plan

1. **夹具与 PVF 无关。** 托管活动基线夹具与参与者测试的宿主，应显式使用测试自带的内容。可参照其他 Host 测试隔离 `PVF_ARCHIVE_PATH`／`Pvf:ArchivePath` 的做法，例如 `realContent: false` 或覆盖配置。环境中设置了 PVF 时也不读取真实档案。若某项测试确实需要真实内容，则改为在缺少 PVF 时按仓库约定跳过，但不得以此回避本条。
2. **Windows 文件锁。** 测试在删除临时目录或数据库之前，先完整停止并释放宿主，再清空 SQLite 连接池（`SqliteConnection.ClearAllPools()` 或仓库已有的等价辅助方法），然后才删除。参照仓库中其他在 Windows 上稳定运行的 Host 测试的清理写法。删除失败不应使测试失败，可按仓库约定改为尽力删除。
3. **清单换行。** `ManagedEventTypeManifestTests` 比较前把签入文件与生成内容的换行统一为 `\n`。写入路径保持 `\n`。可考虑在 `.gitattributes` 中为该 JSON 固定 `eol=lf`，若仓库已有类似约定则沿用。
4. 跑完全部检查。

## Result

- **Outcome** `done`。基于 `2449731b7` 完成托管活动测试的夹具隔离、数据库清理和清单换行兼容。
- **Changed** `ManagedEventBaselineHost` 显式启用测试内容，并使用临时目录中的空 PVF 路径阻断环境档案回退。夹具省略真实内容预热，仍通过正式命令初始化托管活动。释放时复用 `GmTestHost` 的停机与释放流程，清理该数据库的读写和只读 SQLite 连接池，再交由 `TestDirectory` 重试删除。残余的文件占用或访问权限错误按尽力清理处理。`ManagedEventTypeManifestTests` 以 LF 比较并写出清单。
- **Checks** Release 构建通过，0 个警告、0 个错误。未设置 PVF 和设置 `/Users/puxianguo/Downloads/Script.pvf` 时，`FullyQualifiedName~ManagedEvent` 各通过 34 项。`Category=Unit` 通过 3,003 项。在隔离副本中，CRLF 清单比较通过，重新生成的 LF 内容与原件逐字节一致。
- **Checks** 未设置 PVF 的全量测试通过 12,299 项、跳过 1,367 项、失败 32 项，测试命令退出 1。9 份 TRX 的失败用例与 `baseline-full-failures.txt` 逐项一致。控制台文本出现并发日志混行，以 TRX 的结果字段为准，见本地 `.local-evidence/task-09-full-trx-comparison.log`。五份录制和清单均通过 `git diff --exit-code` 与修改前的 SHA-256 核对。
- **Remaining** 本轮验证在 macOS 执行，Windows 文件锁与真实 PVF 全量复验由控制者在推送后安排。
