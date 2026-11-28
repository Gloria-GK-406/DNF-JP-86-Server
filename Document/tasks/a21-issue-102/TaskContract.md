---
kind: rks-task-contract
revision: 1
state: ready
---

# 任务契约 · #102 普通地下城地图开放与难度进度

## 背景与来源

[议题 #102](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/102) 属于 [普通地下城 #66](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/66)。[PR #142](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/142) 已合入通关推进、账号共享权限和无评分门槛的本服裁定。

任务分支 `task/a21-issue-102` 自 `86259f8a9f072a0dd5988aae63b3fec7bc415e55` 开始，核对时与 GitHub `main` 一致。仓内 `Document`、`Server`、`protocol` 为工作树目录。上一级工作区的 `Document` 与 `ClientEvidence` 指向共享资料，取证时只读。

2026-09-20 的固定 A21 客户端实机，已验证预置蜘蛛王国（150）冒险权限下的普通／冒险入场、换房与重登显示。客户端任务及难度门的证据见 [001B](../../../protocol/game/server-to-client/NOTI-0x001B.md) 和 [0005](../../../protocol/game/server-to-client/NOTI-0x0005.md)。当前服务端在选图前逐人刷新权限，并在收费前逐人检查难度；带 `[story mode]` 的地图会把剧情豁免带进普通路径，普通地图的关联任务门也尚未逐人检查。

## 目标与范围

- 独立验收普通入口中角色地图前提、等级及账号难度上界。双人权限不同时，服务端逐人判断并标记第一个不满足者。
- 延续现有任务、等级和权限投影，沿用已知布局、拒绝映射和原事务边界。用固定 A21、现有资料及当前同版 PVF 取证。
- 验证有效通关的账号进度单调递进、重复或回滚后无额外提升，以及重登、重新打开存储后的恢复。交付协议人工区、台账和双人实机步骤。

## 意图覆盖

| 来源与意图 | 处置 | 交付位置或所有者 |
| --- | --- | --- |
| #102，地图与难度开放、逐成员资格、拒绝无消耗 | in_scope | SC-1、SC-2 |
| #102、#66、#142，通关即解锁、账号共享、旧数据与重登 | in_scope | SC-3 |
| 任务交接，证据分级、最小用例、本地提交、准备实机 | in_scope | SC-4 |
| #101，协议、PVF 与未知规则继续取证 | preserved_upstream | [#101](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/101) |
| #103，PartyKey、会话代际、组队原子入场与投递补偿 | preserved_upstream | [#103](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/103) |
| #104，普通地下城总验收与父循环关闭 | preserved_upstream | [#104](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/104) |

## 非目标与约束

- 循环随机池、深渊／塔／安徒恩专属准入或费用，以及剧情定向玩法本身，归对应功能所有者。
- 自动验证仅用独立测试库、独立输出与必要时经核实空闲的端口。玩家库、共享服与现有测试客户端的运行操作推迟到明确授权的实机窗口。
- 本轮交付止于本地提交和待实机状态。推送、PR、合并、版本、部署、关闭 issue 属于后续交付。
- WDM 全局匹配、裸任务操作数的泛化及双人 A21 UI 限制按证据闭合程度推进。普通选图的客户端可见性，由已知任务投影和客户端筛选链支撑。

## 成功条件

| ID | 可观察结果 | 验证 |
| --- | --- | --- |
| SC-1 | 普通路径逐名成员检查已取证的地图前提、PVF 等级下限和支持档位／账号难度上界。剧情任务在身且最终选择普通路径时仍按普通规则判断。 | 两名角色使用独立的任务及账号事实，验证任务或等级不足、难度不足和同档成功。覆盖同图的剧情与普通路径差异。 |
| SC-2 | 任一成员不满足地图或难度条件，原有拒绝携带阻挡成员槽位。整队无 Run、Cell、疲劳或材料写入，允许在选图状态重试合法选项。 | 生产领域路径和命令投影组合验证；在 A21 实机收集客户端请求、拒绝和状态。 |
| SC-3 | 有效通关按 PVF 提升一档；重复和回滚无额外提升。同账号其他角色、重新登录及重新打开存储读取共享进度，其他账号独立。 | 走通关结算与权限投影的自动验证、独立 SQLite 重开，以及后续 A21 通关与重登。 |
| SC-4 | 以准确证据等级交付协议与验收步骤，完成本地验证和提交。 | 区分 ClientStatic、WireCaptured、ClientVerified、CurrentImplementation、参照与 Unknown。将实际 A21 端到端确认保留为后续验收。 |

## 授权

交接明确授权「按议题取证、先写任务契约、完成对应交付后等待实机」，并要求「按以下边界直接开始，仅在实质性未知改变范围或验收时提问」。授权范围限该议题工作树、上述交付和本地提交。

## 参考

- [旧单人 A21 实机步骤及证据](../dungeon-difficulty/manual-verification.md)
- [本服通关难度裁定](../../DungeonDifficultyUnlock.md)
- [固定 A21 地图候选任务门](../../outputs/issue-101/client/ordinary-dungeon-filter-evidence.md)
