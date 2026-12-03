# A21 公开强化及观众捐赠（#452）

[#452](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/452) 保持开放。三份 A21 PVF 都将凯丽（NPC 17）放在暗黑城活动区（城镇 2、区域 2），凯丽脚本声明两种公开强化角色。现行客户端菜单是否实际显示、普通账号能否开房，以及捐赠进入哪个账本，仍需要实机取证。远端 `main` 与任务起点同为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`，已接普通强化 `CMD 0x0050`，房间命令、观战和捐赠未接。Issue 无评论、显式阻塞依赖或关联关闭 PR，时间线仅见 #547 交叉引用。本地及远端未找到 #452 的既有候选分支或关联 PR。

## 三方证据

| 来源 | 已核对 | 适用范围 |
| --- | --- | --- |
| A21 `ContentStatic / Confirmed` | `town/town.lst` 将城镇 2 指向 `underfoot.twn`。区域 2 使用 `map/town/underfoot/underfoot_event.map`，其 `[NPC]` 有 17。`npc/npc.lst` 将 17 指向 `npc/kiri.npc`，`[role]` 同时声明 `[upgrade item] 0`、`[open upgrade item event] 0` 和 `[open upgrade item] 0`。`event/upgraderoom/upgraderoom.info` 的赠送项为 `0 5000000 3037 1000`，`[max spectator]` 为 100，`[set default gold]` 为 100。 | 开发、发布、上游参照 A21 三份 PVF 对上述入口和配置一致。开发 PVF 的 `event/eventlist.etc` 与 `event/ingameeventlist.etc` 未列出强化房。标签参数 `0` 与默认金币字段的实际语义仍待核验。 |
| A21 `ClientStatic / Confirmed` | 角色菜单查交互对象的角色表，索引 7/8 生成动作 `0x69/0x67`，两者进入同一 `0x0241` 构包路径。场景位置筛选产出 X/Y。房主确认开始后等待 `NOTI 0x0208`，动画计时到达且选装仍在原处时进入 `CMD 0x0050` 构包链。 | 已确认客户端动作、构包及角色检查。PVF 角色标签到索引的逐项对应、正常界面显示条件及服务端准入仍缺实机证据。[建房](../../../protocol/game/client-to-server/0x0241.md) · [开始与提交](../../../protocol/game/client-to-server/0x024E.md) |
| `70Reference` | 70 `df_game_r` 的 `.symtab` 可定位 `Dispatcher_UpgradeItem::dispatch_sig`（VA `0x082006D0`）、`Dispatcher_UpgradeItemSeparate` 与 `CReduceUpgradeItemPay`。在 `.symtab` 检索 `upgrade`、`reinforce`、`donat` 与房间、公开、广播、观众的组合，在 `.rodata` 查 `upgraderoom`、`open upgrade`、`upgrade broadcast`、`upgrade room`、`spectator upgrade`、`upgrade donation` 等拼法，未定位同用途处理器。台服 2013-07-04 PVF 的凯丽只有普通强化角色，归档文件表未见 `upgraderoom` 或 `openupgrade`。 | 本地 70 样本可对照普通强化。公开房间、观众捐赠、完成和资产归属缺同代证据。[70 检索工具](../../abyss-research-20261007/evidence/70-inspect.py) |
| `UpstreamReference` | ServerS4A21 `5ea893b6056426d3e0167963d229a2a7efb7376c` 包含强化房实现 `03137f1184ef31eb338612b317c806d0e8cbd0c3`。要求有效角色、已就绪城镇会话，按监听端口、城镇、区域限制成员和发现。区内收到气泡、装备摘要与结果，房内收到完整选装、动画、捐赠与成员变更。房主后续 `0x0050` 才提交结算。捐赠原子扣观众并增加房主背包资产，各自按变化槽刷新。离区、退选、断线清理。 | `UpgradeBroadcastHandler`、`UpgradeBroadcastHandler.Donation`、`UpgradeBroadcastPacketBuilder` 与 `UpgradeBroadcastSelfTest` 可复用为行为和测试对照。建房处理器未从凯丽交互或活动开关判定资格，自测使用构造请求。参照分支位于独立仓库。[参照提交](https://gitgud.io/rewio/ServerS4A21/-/commit/03137f1184ef31eb338612b317c806d0e8cbd0c3) |
| `UpstreamReference`（第三方） | `Research/third-party-s4a21-v3.3/decompiled/DfoServer` 的 `UpgradeRoomHandler` 和 `UpgradeRoomDonationCommitService` 从观众扣除后累加房间 `Funding`，强化以房间额度抵扣并更新余额。建房拒绝交易和摆摊中的会话，其加入动画中的房间规则也与 ServerS4A21 不同。 | 两个参照对捐赠资产、费用、关房后剩余物资和部分资格的处理有实质分歧。上述行为都只能作为实现候选。 |

A21 静态镜像为 `ClientEvidence/dumps/dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377c89c378751dd49d8b34de71281b0885e3bea6b2b00ba7859e30d9c2c0584`，基址 `0x00400000`。开发、发布、上游 PVF 的 SHA-256 分别为 `a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`、`e1f3a25c93502708d499283cf7a6b8840edb39c354ceb09ccb9e1133f3c123f2`、`8fa275a3fc91b482d66a2dcd744acf3d309ba95eadc23bbbb0c209e9c2dedfd7`。70 ELF 的 SHA-256 为 `cf45f4e8514c3bf560dd322c146f8441249f6c28246ec8566dcf9ebc4e1b2eb7`，台服 70 PVF 为 `7d136c6ab1d2ef67a02662c5265b9453a9efa7ec2227f20baf5bc93e21cc2fcf`，旧容器使用该归档附带的 `read_legacy_pvf.py` 读取。

**历史资料。** 日服 2013 公告已提及公开强化，2014 公告明确存在捐赠，2019 公告明确将游戏内公开强化安排在凯丽面前。它们为凯丽入口提供跨版本旁证。2017 公告称调整了金币和材料的检查时机，说明后续版本的结算规则可能不同。2014 公告的 GM 一金币售卖与 2020 年以后活动的观赛称号各有独立活动条件，当前任务未发现独立发奖协议。 [2013 更新](https://arad.nexon.co.jp/news/update_view.aspx?no=4670) · [2014 公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=5425) · [2017 更新](https://arad.nexon.co.jp/news/update_view.aspx?no=8177) · [2019 凯丽位置](https://arad.nexon.co.jp/news/notice_view.aspx?no=10394)

**WireCaptured / ClientVerified。** 已查 `ClientEvidence` 的归档索引、可检索的 trace/log 与当前协议账本，未找到正常建房、入房、捐赠、强化、关闭的成组实帧或验收记录。[普通地下城拒绝码 `0x07`](../../../protocol/game/client-to-server/0x0010.md#a21-准入状态拒绝与强化直播提示) 曾在祭坛拒绝中触发直播提示。该记录仅证明提示分派存在。

## 玩家路径与实现边界

| 步骤 | A21 证据及待核行为 |
| --- | --- |
| 房主打开凯丽菜单并选公开强化 | `CMD 0x0241` 发送 `u16 X + u16 Y`。同号回执后 `0x0200` 可开房主详情；`0x020D` 增加气泡，`0x020A` 在场景变化时提供列表。需记录普通角色和频道条件，以及两种菜单动作各自是否可达。 |
| 观众点击气泡 | `0x0243` 带房号和房主 UID，`0x0200` 开详情，`0x020B` 同步加入。`0x0244` 主动离场，`0x020C` 处理成员离场。需观察满员、不同区及动画中加入的规则。 |
| 房主选装、观众捐赠 | `0x024D` 带装备模板和来源槽，`0x0207` 为摘要，`0x000E` subtype 30 为完整预览。`0x0245` 送正数金币、无色或同时携带两项。`0x0204` 投影单笔，`0x0205` 整体覆盖当前房累计项。后者的客户端不核对 payload 房号，受众必须以服务端当前房成员为准。房主 `0x0250` 修改标题，经 `0x020F` 同步。 |
| 房主确认一次强化 | `0x024E` 只进入开始阶段。`0x0208` 推进窗口和计时，房主随后以 `0x0050` 提交。已选物实例与槽必须在提交时重核。装备结果及可能的强化产物由本次装备事务提交，`0x0201` 投影房间结果，房主的普通强化 ACK 与背包刷新各有职责。各类失败及同区未入房者是否收到结果待采样。 |
| 取消、撤装、关闭 | `0x024F` 无正文，已证房主取消与计时后找不到原槽物品均可发送。`0x0209` 重置当前房间动画状态。正常撤装是否走同号仍待核。`0x0242` 主动关房，`0x020E` 删除区域气泡。分别采房主关闭、观众主动离开、两类断线与离区。 |

实现入口以当前所选角色、城镇区域与活动准入为依据。房间域维护所有者、房间和成员、选装标识及强化阶段。沿现行协议 CMD、写事务与 outbox 边界接入 `GameReinforceItemCommandHandler` 使用的强化业务，提交后才投影结果。若实证支持直接转资产，管辖两角色的同一事务可对照本服 `PlayerTradeAssets`。若实证支持房间额度，先确认余额消耗、剩余处置和持久化，再接资金事务。两种情形都以失败回滚、重复请求、并发捐赠、换角与掉线清理作为自动验证。当前资料可确认协议动作和待测入口，尚不足以裁定正常开房资格与实际资产交易规则，因此本轮提交证据与取证步骤。

**本地验证。** `PvfProbe` 独立构建成功，使用 `dump` 核对上述 A21 三份归档及地图引用。普通强化 `ReinforceItemWireTests` 通过 11 项，Application 中按 `EquipmentReinforcement` 筛选通过 121 项、跳过 8 项。这些是主线已有强化基线。房间及捐赠尚无本服实现可运行。

## 实机取证顺序

1. 使用 ClientStore 管理的 A21 trace 客户端和隔离测试服，记录客户端、PVF 哈希、服务端版本、测试账号是否有 GM 权限、频道及区号。A 为房主、B 为观众、C 为同区未进房观察者。A 准备可承担损失的普通装备及足够金币和无色，B 准备少量捐赠资产。保留三端时间戳及含族、方向、类型、长度的双向日志。零正文请求或无法区分帧族时，用服务端记录补全。
2. A 到暗黑城活动区 `2/2` 找凯丽 `NPC 17`，展开普通角色菜单并记录菜单项。点击游戏内公开强化项，检查是否自然发 `CMD 0x0241`（4B 坐标）。在当前主线可做到菜单和上行取证。检查未发请求时，记录频道、两种菜单显示、提示、附近是否已有活动窗口以及站位。全流程需支持房间的隔离服务端。使用参照端时附其修订版本，记录可归因于客户端的行为及该参照服务端回帧。
3. C 观察气泡，B 点气泡加入。A 放入装备。三端分别记录建房、详情、入房和预览的帧序及可见范围。选装后暂停，记录 A 与 B 的金币和无色余额，以及房内累计初值。
4. B 通过正常捐赠窗一次提交少量金币和无色。保存 `0x0245` 请求与回执、`0x0204/0x0205` 以及背包增减。马上读取 A、B 背包和房间累计，再由 A 完成一次强化并复读三处数值。若 A 背包立即增加，说明该测试服采用直接转账。若只增长房间余额且强化从中抵扣，说明它采用房内额度。对着参照端重复这一实验只能确认该参照端的规则。原生规则需要同代可信帧、原生资料或产品裁定。记录实际扣除、装备结果、`0x024E → NOTI 0x0208 → CMD 0x0050 → NOTI 0x0201` 及三端受众。
5. 再放装备，分别测试撤下装备与强化计时中的取消。核对 `0x024F/0x0209`、窗口复位、装备和余额，以及是否仍发送 `0x0050`。先让 B 主动退出并重入，再由 A 主动关房。最后重开房测试 A 与 B 分别掉线、换区后返回，以及剩余捐赠的最终归属。通过 ClientStore 归档证据并记录每段实际观察。
