---
kind: rks-verification
decision: pass
---

# 完成验证：同频道具名判定（spec-004）

- **被验证的结论**：在完成提交 `cd81c0c92`（Spec baseline `1980f9750` 之后的规划提交 `6cd731eb5` 与实现提交）上，TaskContract revision 4 的 SC-1～SC-6 全部成立。
- **运行环境**：macOS，.NET SDK 10，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，2026-12-02。原始输出只保存在本地 `.local-evidence/spec004-seal/`，仅作诊断用，本记录不依赖它。
- **完整结果评审**：`../reviews/change-review.md`，approved（第 1 轮），范围 `6cd731eb5..cd81c0c92`。

## 逐条结论

| SC | 结论 | 决定性证据 |
|---|---|---|
| SC-1 具名判定 | 通过 | 契约 `Server/src/Dfo.Server.Abstractions/World/ISameChannelDomainService.cs`，由 `OnlineCharacterLocationDomainService.AreOnSameChannel` 实现，在 `TownsRegistration` 注册为同一单例。<br>`SameChannelJudgementTests`（Unit，6 例）覆盖：同频道真；异频道假；不同监听端口、频道号相同真；一方离城（`Depart`）后、回城（`Arrive`）后仍按进入时频道回答；`End` 后或从未进入假；被顶替的会话假、顶替者真。<br>频道号 0：既有用例 `UserServiceTests.ConnectedGame_WithUnresolvedListener_RemovesRegisteredIdentityAndSendsNothing`（`Server/tests/Dfo.Server.Application.Tests/OnlineUsers/OnlineUserServiceTests.cs`）断言解析为频道号 0 的连接建立时抛错、在线登记撤回、无帧发出。它在基线与完成提交的全量运行中都通过（不在任一失败清单中）。 |
| SC-2 盘点 | 通过 | `../spec-result.md`「盘点」表。在完成提交上重新检索 `Server/src` 中 Application 与 Protocol 的 `ListenerPort`／`ChannelId` 的 `==`／`!=` 比较，共 33 行，与盘点表的保留项逐行一致；M1～M8 的原比较都已不在。队伍邀请的「不同频道／不同区域」两种失败原因保持区分（`PartyService.ValidateTownPair` 为保留项，评审核对理由成立）。 |
| SC-3 结构守护 | 通过 | `SameChannelSourceTests`（Unit，4 例）：对当前代码通过；4 种违规样例（左比较、右比较、`is` 模式、`Equals`）都报违规；解析、作键、复制与具名判定调用不报；许可项多一处或少一处都报；防空扫断言扫描文件数 > 100，并包含聊天服务与大厅文件，不包含 `Pvp/`。 |
| SC-4 启动器部署下行为不变 | 通过 | 完成提交上 `Category=Unit` 全绿，全量失败身份是基线子集（见 SC-6）。测试改动（`git diff 6cd731eb5 cd81c0c92 -- Server/tests`）逐条列在 `../spec-result.md`「测试改动」，评审确认都在 SC-4／SC-5 允许范围内，没有削弱断言。 |
| SC-5 行为变更 | 通过 | `../spec-result.md`「行为变更」逐个改调点列出改前口径、改后口径与受影响情形；依赖旧布置的测试差异与需实机确认事项一并列出。 |
| SC-6 构建与测试 | 通过 | 见下方「SC-6 明细」。 |

## SC-6 明细

- **Release 构建**：`dotnet build Server/86JP.Server.slnx -c Release --no-incremental`，0 警告，0 错误。
- **Unit**：`--filter 'Category=Unit'` 全部通过。Application 1536（基线 1526，新增 10 例）、Protocol 1149、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1。
- **三项非 Unit 守护**：21 个中 3 个失败。错误消息段与 spec-003 在同一基线代码上的输出逐行 diff 为空，即未分类成员 8 个、`CeraShopRuleService.cs:123`、普查 14 个持有者。新增的读成员 `AreOnSameChannel` 已登记为 R，不在未分类清单里。
- **全量测试（含 PVF）**：76 个失败，全部在 `baseline-failures.txt` 中，没有新增失败。比基线少 3 个，都是已知时序不稳定用例：`PvpDuelWireTests` 两例、`OutboundRealSocketTests.A_slow_reader…`。
  - 与本 Spec 相关的基线失败 `GameplayWriteAssertionTests.OnlineCharacterLocationDomainService_refuses_a_write_off_the_executor_and_reads_anywhere` 仍然失败，原因与基线逐字相同：期望 `VisitId = 0`，实际为 1。这与本 Spec 新增的频道号无关。
  - 实现阶段的一次中间运行中，`ExplicitEffectCommandTests.A_real_pending_rollback_cleanup…` 曾失败一次。随后单独复跑 3 次都通过，完成提交的全量运行也通过。它与频道无关，判定为时序不稳定。
- **项目引用检查**：`python3 -B Tool/ProjectReferences/check.py` 通过（13 个生产项目，32 条直接引用，exit=0）。
