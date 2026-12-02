---
kind: rks-verification
decision: pass
---

# 完成验证：角色活动只读查询与集中准入表（spec-005）

- **被验证的结论**：在完成候选 `e2094cd20`（Spec baseline `846304195` 之后，规划提交 `d1332709a` 起的全部检查点）上，TaskContract revision 3 的 SC-1～SC-8 全部成立。
- **运行环境**：macOS，.NET SDK 10，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，2026-12-02。原始输出只在本地 scratchpad `final5/`、`flake/` 中，仅作诊断用，本记录不依赖它。
- **完整结果评审**：`../reviews/change-review.md`，第 2 轮 approved（范围 `d1332709a..e2094cd20`）。

## 逐条结论

| SC | 结论 | 决定性证据 |
|---|---|---|
| SC-1 表征测试先于迁移 | 通过 | 表征测试提交于 `a2e82f124`、`1bfe89e16`、`66c1184d0`，第一个迁移提交是 `f87b37432`；各单元 Result 记录了它们在提交时的通过结果。完成候选上 Application 75 例、Protocol 45 例（`FullyQualifiedName~AdmissionCharacterization`）在全量中全部通过；`git diff 66c1184d0 e2094cd20 -- '*AdmissionCharacterization*'` 为空。每处不对称的锁定用例见 `../spec-result.md`「11 处不对称」。 |
| SC-2 准入表对应盘点 | 通过 | `ActivityAdmissionTable` 31 行，每行注明来源 P／Q；`../spec-result.md`「准入表 ↔ P／Q 对照」列出全部行与不入表理由；与原盘点差异见 `../admission-recheck.md` §8。`ActivityAdmissionTableTests`（Unit）以反射比对期望表固定行内容与先后。 |
| SC-3 按会话代次作键的只读查询 | 通过 | `CharacterActivityQueryTests`、`CharacterActivityReadingTests`、`CharacterActivityAdmissionByCharacterTests`：每种活动命中与未命中；同一角色先后两个会话、新会话处于活动时以旧会话查询返回无活动；查询与读取器无可变实例字段；魔塔座位只读 `IsInTower`；离线与频道不是活动种类。 |
| SC-4 判定方经查询与表回答、`PartyRunAdmission` 删除 | 通过 | 完成候选上 `PartyRunAdmission`／`PartyStandsInADungeon` 在 `Server/src` 中 0 处；Protocol 中剩余的 `FindSeated(` 7 处、`IsRecruitingMember(` 2 处、`HasOpenStore(` 1 处都在 `ActivityAdmissionSourceTests` 的许可清单内（owner 自身流程、投影）；保留直接调用逐处归类见 `../spec-result.md`「保留的直接 owner 调用」。 |
| SC-5 既有测试不改测试体 | 通过 | 既有测试改动只有补构造参数、改指向且断言等价、替身对齐生产契约三类，逐条记录在 `../tasks/TASK-05～08.md` Result 与 `../reviews/remediation-r1.md`；完整结果评审核对未见改断言。 |
| SC-6 Protocol 结构守护 | 通过 | `ActivityAdmissionSourceTests`（Unit，6 例）在完成候选通过：当前代码通过、违规反例被拒、许可用例通过、防空扫（扫描 947 个文件并含已知文件）、按次数钉住多一处少一处都报错；`DungeonOwnerRoutingSourceTests` 同时通过。 |
| SC-7 构建与测试 | 通过 | 见下「SC-7 明细」。 |
| SC-8 spec-result 清单 | 通过 | `../spec-result.md` 含不对称清单、有意行为变更（无）、保留直接调用及类别、时序差异、需实机确认事项（无）。 |

## SC-7 明细

- **Release 构建**：`dotnet build Server/86JP.Server.slnx -c Release --no-incremental`，0 警告，0 错误。
- **Unit**：`--filter 'Category=Unit'` 全部通过。Application 1597、Protocol 1155、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1；Persistence 没有 Unit 用例。
- **三项非 Unit 守护**：21 例中 3 例失败，错误内容与基线相同：未分类成员 8 个（`EntryService` 2 个、`PartyService` 两个利息接口各 3 个）、`CeraShopRuleService.cs:123`、普查 14 个未登记持有者。本 Spec 新增的只读成员 `WeaknessDomainService.RecoveryConflict` 已登记为 R；Activities 类型无状态，不在任何清单中。
- **全量测试（含 PVF）**：Application 25、Protocol 27、Networking 16、Host 3、Persistence 4、Infrastructure 1 个失败，Pvf、HttpApi 全过；全部失败身份都在 `baseline-failures.txt` 中，没有基线外失败。
  - Networking 在实现阶段曾出现基线外的 `CeraShopRecipientWireTests.The_native_gift_query…`（修正前 3/6，基线 0/4）。原因是南部溪谷注入完整准入后推迟了进入世界时补票后的 0x0015 推送；改为窄入口后 0/6（含本次）。处置见 `../tasks/TASK-08.md`「控制器处置」。
  - 已知时序不稳定用例：`EquipmentUpgradeWireTests.Lucky_tickets…`（基线 1/3 失败）、`PvpDuelWireTests.Ordinary_duel_relay_pairs…`、`BossTowerFrameIntegrationTests.Raw_move_loading_kill…`（单独复跑均 5/5 通过）。本次全量中三者都通过。
- **项目引用检查**：`python3 -B Tool/ProjectReferences/check.py` 通过（13 个生产项目、32 条直接引用）。
