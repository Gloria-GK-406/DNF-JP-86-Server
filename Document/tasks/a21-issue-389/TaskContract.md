---
kind: rks-task-contract
revision: 1
state: ready
---

# #389 A21 公会志愿兵准备契约

## 背景和目标

[#389](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/389) 隶属 [#62 公会系统](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/62)，核对时为开放状态，标签为 `scope:later`。本轮交付可复核的客户端、PVF 和服务端差额，以及下一轮可执行的采样和验收流程。登记、租用和地下城出战的功能交付由 #389 继续跟踪。

工作分支为 `task/a21-issue-389`。开始时 HEAD、本地 `origin/main` 和远端 `refs/heads/main` 均为 `86259f8a9f072a0dd5988aae63b3fec7bc415e55`。仓库目录及仓内 `Document` 为任务工作树实体目录；工作区根的 `Document`、`ClientEvidence` 和上游客户端入口指向 `E:\Project\DNF` 下的共享资料，只读查证。

## 范围

| 来源与意图 | 处置 | 本轮结果或责任入口 |
| --- | --- | --- |
| 分派要求核对三份 PVF、A21 原生构包和接收、服务端现状及参照 | `in_scope` | 本文和各协议人工区。 |
| 分派要求在本工作树交付契约、实机采样步骤、准备验证和本地提交 | `in_scope` | [采样与验收](a21-sampling.md)及分支提交。 |
| #389 要求购买、登记、移除、查看、租用、取消、持久化和副本出战闭环 | `preserved_upstream` | [#389](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/389) 继续承接实现和正式实机验收。本轮确认已知规则并列出缺口。 |
| 账号内候选、技能选择与独立投影 | `preserved_upstream` | [#411](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/411) 负责。这里只核对通用技能资料与协议边界。 |
| 保持共享环境、现有商品目录和客户端，限制 Git 与发布动作 | `in_scope` | 本轮改动限定 Markdown 和本地提交。运行中服务、实际玩家库、现有 Client-NN、默认端口和发布通道只保留现状。 |

本轮范围止于文档和现有行为回归。功能代码、数据库结构、支援兵商品接入、客户端补丁和礼物扩展属于以后的实施范围。推送、PR、合并、版本调整、部署和关闭议题需要另行推进。

## 证据与差额

### PVF 权益

用本工作树的 `Tool/PvfProbe` 只读核对三份归档。源身份为 ClientStore `content:0.3.3-dev.1`（开发，SHA-256 `a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`）、`content:0.3.2`（发布通道，`e1f3a25c93502708d499283cf7a6b8840edb39c354ceb09ccb9e1133f3c123f2`）和 `content:upstream-ref`（参照客户端，`8fa275a3fc91b482d66a2dcd744acf3d309ba95eadc23bbbb0c209e9c2dedfd7`）。采样时重新核对服务端实际读取的 PVF 与客户端哈希。

**ContentStatic · Confirmed。** 三份 `etc/(r)guild.etc` 中类别 2 的支援兵条目相同，相关费用和次数表也一致。

| PVF 商品行号 | 有效天数 | 价格（GM） |
| --- | ---: | ---: |
| 4 | 1 | 1,000 |
| 7 | 7 | 7,000 |
| 10 | 30 | 30,000 |

三个条目的 value 原值均为 `-1`，商品文案 ID 为 `10149665`；送礼位原值按行号为 `1, 0, 0`。本轮只采会长自购边界。费用表覆盖等级键 50–99，每档买方金币 `25,000`、卖方收益 `0`。PVF 单列 `[guild striker max rent count] = 100` 与 `[guild striker max use count] = 25`；两种计数的生命周期和结算时点需验证。

**ContentStatic · Confirmed。** 三份 `etc/linksystem/striker.etc` 的 `[common cool time]` 值为 `20000`，均有技能数据及模块、地下城、地图三个禁止表。用于选样，如模块 `[pvp]`、地下城 ID `200`、地图 ID `17073`。公共 `etc/characlinksystem.etc` 的第二条 link 定义末值为 50；ServerS4A21 的账号内支援兵读取它作为等级下限。公会登记是否共用此限制、是否要求觉醒、冷却值的单位及与账号内支援兵的共用方式，保留为待核验项。

### 原生协议和参照

**ClientStatic。** 用 `DNFClient-A21-upstream/DNF.exe` 核对原生客户端 SHA-256 `1f8244d3f7309bbe2fde4299e1863a894f6b28d5707bf01732980585b20b00dd`。仅对 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`（SHA-256 `aaae24216e0e260afa528445775e767d104f658fd68fdad21ec7bb601b9c8a3d`，按 RVA 读取）中相关函数及分支反汇编。原语和注册族按[普查锚点](../../../protocol/patterns/data/probes/a21-census-anchors.md)核对。

| 玩家操作 | 已定位的 A21 证据 | `Unknown` |
| --- | --- | --- |
| 会长开通、查看权益 | 现有 [CMD 0x02F8](../../../protocol/game/client-to-server/0x02F8.md) 购买入口及 [NOTI 0x0046](../../../protocol/game/server-to-client/NOTI-0x0046.md) 已购投影可作为控制样本。商品行号已由 PVF 独立确认。 | 类别 2 的成功、重复／续期及已购投影实帧，失效后界面刷新。 |
| 登记、移除、详情 | [0x02FE](../../../protocol/game/client-to-server/0x02FE.md) 空请求和登记提示，[0x02FF](../../../protocol/game/client-to-server/0x02FF.md) 两处分支各写一枚 `u32`，[0x0302](../../../protocol/game/client-to-server/0x0302.md) 已定位路径写两枚 `u32`，[NOTI 0x02C4](../../../protocol/game/server-to-client/NOTI-0x02C4.md) 有名单迭代与单记录分支。 | 职级、等级、觉醒、区域限制，详情字段及名单初始、增删和跨频道顺序。 |
| 租用与取消 | [0x0300](../../../protocol/game/client-to-server/0x0300.md) 请求为两枚 `u32`，成功回执另有角色数据；[0x0301](../../../protocol/game/client-to-server/0x0301.md) 两处空请求。[NOTI 0x02C3](../../../protocol/game/server-to-client/NOTI-0x02C3.md) 与 [0x02C5](../../../protocol/game/server-to-client/NOTI-0x02C5.md) 为独立读路径。 | 角色、会话标识及技能字段对照，取消是否退款／返还次数，重登、切频道、重新登记的恢复形态。 |
| 进图触发出战 | [0x0303](../../../protocol/game/client-to-server/0x0303.md) 已定位出战请求为空，成功分支读一字节并触发本地动作。 | 成功与拒绝实帧、允许时机、实际技能、队友视角和扣次持久化。 |

**WireCaptured / ClientVerified。** 本仓有其他类别购买的双向证据和实机结果，可用于核对捕获方法。在本仓协议样本和 `ClientEvidence` 登记中未定位 #389 自身的有效样本；本轮未启动客户端或服务器。发布通道记录用于确认 PVF 内容身份，实际部署环境留待测试窗口确认。

**Reference · Hypothesis。** ServerS4A21 `1870c85860375f7232a022b6b1b98e78cf840e4f` 提供公会协议枚举；已检查的 `MercenaryHandler` 使用同账号角色列表索引处理技能与选择。第三方 S4A21 v3.3（`2026.11.11.4`）的 `GuildSupportHandler`、`GuildSupportPacketBuilder`、`GuildSupportService`、`GuildSupportCatalog`、`GuildSupportUsePolicy`、`GuildRepository` 提供可对拍的候选路径。它用独立角色登记和租客租约、当前同会和生效权益约束名册，按登记角色等级查价，重复有效同款租约复用，按当前房间、冷却和可用次数判断出战。其取消、失效、重登投影、非零收益的处理只作参照。#411 的 `0x01E5`、`0x01E8`、`NOTI 0x019F` 属于独立的账号内选择路径；可比较技能数据来源和投影原语。**70Reference。** 检索 `Research/1995chen-dnf`（`504b4a3721dea6eb151d3fd536549ba3edbcdeeb`）未定位同一公会志愿兵流程。

### 本仓职责与实施前置

| 范围 | CurrentImplementation 与差额 | 实施阶段的职责边界 |
| --- | --- | --- |
| 购买和到期 | `PvfGuildContentCatalog.Read` 不读类别 2，`GuildProductRuleService.EvaluateGrant` 与 `guild_contents` 的类别约束也未覆盖。现行 `GameGuildBuyContentCommand` 在工作单元内调用 `GuildContentPurchaseDomainService` 完成会长权限校验、GM 余额扣减、权益写入及详情投影。`GuildBenefitDomainService` 过滤失效权益，`GuildContentExpirationTask` 的专用投影为限时属性清除。 | 公会领域继续拥有会籍、权限、权益和 GM，现有购买与过期链路可承接类别 2。待确定续期、到期及旧租约交互后，再确定类别 2 的 SQLite 迁移与投影值。 |
| 租用和状态恢复 | 当前无公会志愿兵登记、租约、计数事实或六条 CMD 的服务端注册。会籍已有退会、踢人、解散路径；账号入场现有支援关系读模型属于账号侧。 | 登记、租约及次数由公会领域维护唯一权威状态；角色金币由现有角色领域承接。按实际参与角色界定工作单元，并使金币变化、租约及次数一并成功或回滚，提交后再交付投影。跨频道从同一权威状态读取。 |
| 出战 | `DungeonRunStore` 已拥有副本参与者与房间状态；尚无公会志愿兵专用出战接入或次数消耗。 | 出战应垂直核对当前实例、房间及角色资格，公会租约提供可出战事实；技能、外观、队友同步按实机证据归位。现有角色会话和地下城 owner 可支撑校验，无需另建副本真源。 |

如基准采样无法裁定，实施前需用户明确以下语义：活跃权益怎样续期，已租租约在撤销登记、任一方离会、解散及到期时如何处理，取消／换租如何退费及返还次数，100／25 何时重置，组队与特殊副本中客户端无请求时如何处理。实际采购范围或验收口径发生变化时，再更新 #389 对应边界。

## 本轮验收

| 条件 | 可复核证据 |
| --- | --- |
| 明确所用工作树、基线和共享目录边界 | 本文基线记录及本地 Git 提交的路径范围。 |
| 核对类别 2 商品、经济配置、客户端原生证据及现有服务端能力 | 三份归档的 PvfProbe 输出、逐号协议人工区及 [catalog](../../../protocol/catalog.md)。按来源标注强度，线证和实机状态单列。 |
| 在延期边界内准备可执行采样 | [采样与验收](a21-sampling.md) 给出前置、步骤、对照和结果判据，保留能影响实施的未知项。 |
| 保持已有购买和权限路径 | 复跑现有 `GuildDomainTests`，对比修改前后的协议对账，并复核变更仅为 Markdown。 |

## 授权与后续确认

| 能力 | 来源 | 范围 |
| --- | --- | --- |
| task | T3 队列分派转述「用户已授权队列中的每项任务独立会话和工作树，自行取证、写契约、推进当前任务」，并明确「完成独立准备及适用验证，形成可执行采样/验收步骤或待裁定清单，落本地提交」。 | 本工作树的准备、协议人工区补证和本地提交。 |

实机和玩家库快照须等用户明确测试窗口。功能落地前须由用户恢复 #389 的实施范围或授权阶段性取证环境。所需操作边界遵循[新功能流程](../../FeatureDevelopment.md)与[架构漂移审核规范](../../ArchitectureReview.md)。
