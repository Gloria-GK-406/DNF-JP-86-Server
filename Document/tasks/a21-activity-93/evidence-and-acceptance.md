# #93 抓娃娃取证与验收

[#93 抓娃娃／抽取](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/93) 属于 M27，是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 23 项。远端 Issue 为 `OPEN`，无评论、无 GitHub 阻塞依赖。核对基线为远端 `main` 的 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`，工作分支为 `task/a21-activity-93`。

本轮确认原生入口声明、抓币槽位、六项展示和兑换索引。A21 没有存档支持的开局、抓取、兑换或发奖样本。兑换的实扣材料和奖励发放方式会改变玩家资产，等参照服原生操作对账后再接入生产路径。

## A21 玩家流程与证据

| 环节 | 已确认 | 待确认 |
| --- | --- | --- |
| 入口 | **ContentStatic / Confirmed**。城镇 `14` 的 `town/slough.twn` 将 area `0` 指向斯洛特下街，准入声明为等级 `79`。该区域的地图放置 NPC `79` 马蒂亚斯。`npc/nessman.npc` 声明 `[item shop] 60`、`[crane minigame] 2`，并提供娃娃机菜单角色。 | A21 通过正常城镇路径抵达后的菜单可见性、开启条件和角色资格。 |
| 硬币兑换 | **ContentStatic / Confirmed**。`itemshop/nessman.shp` 即商店 `60`，列出硬币 `2660547` 和装备 `100320079` 至 `100320082`。硬币 `.stk` 的通用 `[need material]` 是 `3170 × 1`。专用 `etc/craneminigameitem.etc` 列出三组 `3332 × 5`、`3341 × 10`、`3333 × 3`。A21 有选档接收逻辑和入场值 0 的样本。 [兑换协议](../../../protocol/game/server-to-client/NOTI-0x01A8.md#a21-娃娃机兑换材料档位) | 正常商店显示和实际扣除哪一组，槽位选择来源、是否轮换与切换边界。 |
| 开局 | **ContentStatic / ClientStatic**。专用表 `[material]` 为 `2660547 × 1`，`[viewCnt]` 为 6。硬币类型为 `[material] 0`，原生抓取路径从主背包查找其槽位。当前证据支持消耗一枚硬币对应一次开局。 [开局协议](../../../protocol/game/client-to-server/0x01E6.md#a21-开局与应答) | 二次开局、未抓即关窗、失败以及断线是否消耗或返还硬币，是否另有次数限制。 |
| 选格与动效 | **ContentStatic / ClientStatic**。专用表有 114 项，每项含物品、数量、`viewRatio` 和 `pickRatio`。客户端可读取六个展示条目值，选中后发送索引及物品 ID。PVF 有待机、落爪、抓中和抓空的资源声明。 [抓取协议](../../../protocol/game/client-to-server/0x01E7.md#a21-抓取结果) | 开局应答与实际格位的对应，抓中、抓空和错误的结果分支及动画，展示是否加权无放回。 |
| 发奖与后续兑换 | **ContentStatic / Confirmed**。专用表声明 `[send mail]`。奖池含钢铁碎片 `10000066`，商店四种装备各声明 `10000066 × 30`。 | 背包有空位和满包时的入账渠道，邮件读取和重登持久化，装备兑换实际余额变化。 |
| 退出和并发 | **Unknown**。协议资料中已定位开局和抓取两个请求。 | 关窗、离开 NPC、换区、换角色及重连后本轮是否作废。确认同地图第二角色可否独立使用，是否有机台占用和队伍同步。 |

本轮由 `PvfProbe` 只读核对 `content:0.3.3-dev.1`（SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`）及 `content:upstream-ref`（`8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`）。两者已核字段一致，release `content:0.3.2` 的抓取材料及兑换档对照一致。可复核命令为 `lst npc/npc.lst 79`、`dump town/slough.twn`、`dump map/town/slough/slough_down_street.map`、`lst itemshop/itemshop.lst 60`、`lst stackable/stackable.lst 2660547` 和 `dump etc/craneminigameitem.etc 2000`。

**WireCaptured** 范围限入场 `NOTI 0x01A8`，body 为 `00`。搜索范围包括本仓 `protocol/patterns/data/traces`、`ClientEvidence/traces` 与 ServerS4A21 的 `bin/Debug/packet_log*.txt`、相关 `server*.log`。这些资料未提供能定位到抓娃娃开局或抓取的双向样本。**ClientVerified** 尚空缺。

## 服务端参照与现行覆盖

### 70Reference

本机 `Research/1995chen-dnf@504b4a3721dea6eb151d3fd536549ba3edbcdeeb` 的 70 档 `other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。台服独立内容用旧版只读工具 `read_legacy_pvf.py` 校验 `Script.20130704.pvf`，SHA-256 `7D136C6AB1D2EF67A02662C5265B9453A9EFA7EC2227F20BAF5BC93E21CC2FCF`。两份资料分别提供程序和内容参照。

- `Dispatcher_UseCraneStart::dispatch_sig` VA `0x0821D2C4` 检查角色状态 3。`startUseMaterial` VA `0x080EBE06` 按主背包槽位校验模板和足量后扣币。开局写 `[成功字节、槽位、余量]` 并标记已开局。A21 成功分支还读取六个 `u32`。
- `Dispatcher_CranePickUp::dispatch_sig` VA `0x0821D508` 检查并清本轮标记，读取条目索引和物品 ID。`isPickSuccess` VA `0x080EBCE0` 根据索引、物品匹配和随机结果判定。`sendItem` VA `0x080EBD7A` 调用配置化发奖邮件路径。A21 发奖渠道仍需独立对账。
- `updateCraneItemNeedMaterial` VA `0x080EBEBC` 按输入对材料对数取余，同一选中项写入 `NeedMaterialDataManager`。`SendCraneItemNeedMaterial` VA `0x080EBF2E` 发 `NOTI 0x01A7`，body 为单字节索引。A21 接收号为 `0x01A8`。70 PVF 首档为 `3332 × 3`，A21 dev 为 `3332 × 5`。

### ServerS4A21 与旧单体

`ServerS4A21@5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `CraneMiniGameHandler`、`CraneMiniGameStartService`、`CraneMiniGameSessionCoordinator` 和 `InventoryShopRuntimeService` 提供完整参照。它按模板扣币、从有权重的池中选六个不同条目、绑定会话、核对本轮条目、按 `pickRatio` 判定，命中优先写背包，满包改走邮件。其开局字段叫 `machineId`，判定时要求非零，并未按请求槽位校验硬币。该路径可用于取样，实施时应跟从 A21 客户端的槽位读写。参照的兑换解析覆盖为 `[need material]` 最后一对，A21 能接收可变索引。其 `0x01E7` 抓空使用错误 `0x04`，A21 还接受成功分支的数量非正路径。

旧单体 `E:/Project/86JP@25e6f0af` 的 `92e0e77ac` 和 `461412b64` 可复用作阅读参照，分别提供专用流程及硬币兑换、满包寄信修订。现行仓也保留这些历史，`d98cec633` 建立分层基线后，当前树已无旧实现。未找到可合入的同名远端分支或覆盖整项的 PR，旧代码无需作为依赖合入。

### CurrentImplementation 和实施边界

现行 `Server/src` 无 `CRANE_START_USE`、`CRANE_PICKUP` 专用切片。选角流程以账号 `PcRoomPlayTimeState` 写 `NOTI 0x01A8`。`PvfNpcShopDefinitionSource` 解析单件商品的通用 `[need material]`，`NpcShopDomainService` 执行材料兑换。以上是主线已有的能力，是否可以从 A21 原生界面完成本活动的两类兑换仍待核对。

接入时由 Infrastructure 读取同版 PVF，领域规则决定兑换档、展示与抓取判定，专用开局和抓取命令通过 GameplayExecutor 工作单元提交。扣币时使用请求槽位并验证当前角色和物品模板，单一场次状态持有已展示条目与最终结果。关窗、切区及关闭会话的处理按实测生命周期确定。库存仍由现有库存能力负责，发奖按确认的渠道复用库存与邮件所有者，完成记录和奖励必须具有同一提交边界，同一已结算场次的重试只能复用既定结果。NPC 商品兑换复用现有报价和扣费，档位投影须与服务端报价使用同一来源。

本轮交付限于已证实的协议字段与取证路径。实际扣币事务、奖品持久化和兑换档投影的决定需要下面的资产对账。尤其要确认 A21 是否所有奖品都邮寄，以及入场档位是否在实际购买时变化。

## 下一次 A21 实机取证

1. 获准后通过 ClientStore 使用 `trace` 配置，记录 A21 客户端、服务端提交及两端 PVF 哈希。在隔离测试角色上用等级至少 79 的正常城镇路径进入斯洛特下街，点 NPC 79。先用零硬币记录菜单、窗口、拒绝提示及是否发 `01:01E6`。优先对 ServerS4A21 参照服取样，或使用明确标记的独立候选。现行主线仅能用于记录入口和已有兑换投影。
2. 对同一个角色准备两次各一枚硬币，并把硬币放在不同主背包槽位。每次从 NPC 菜单开局，记录显示的材料、开局前后余额，采 `01:01E6` 双向包和六项展示。再测硬币不足及已开局时重新按开始。
3. 等待原生路径出现抓中和抓空各一次，记录所选格位、展示物品、`01:01E7` 双向帧与动画。分别用有空位和满包条件验证背包与邮箱变化。领取邮件后重登再对账。抓空应观察是否只花已支付的开局硬币，奖品数量应保持不变。
4. 购买硬币前分别准备三档材料和 `3170`，记录登录时 `00:01A8` 的档位、商店报价、原生购买请求及响应、各材料和硬币变动。验证一种钢铁碎片商品的正常和不足拒绝。若样本只有档位 0，将轮换保留为待验证。
5. 同一角色测试开局后关闭窗口、离开城镇区域、换角色和断线重登各一次，记录能否重进旧局及硬币余额。另用两个角色同时打开、各抓一次，确认局面和奖励归属，观察是否存在共享机台限制。隔离自动测试覆盖重复结算、并发和事务失败重试，实机记录正常退场和恢复。
6. 原始证据通过 ClientStore 归档。只保留游戏相关帧、状态变化和物品差额。以用户确认的原生界面与资产结果为 `ClientVerified`，再按 #93 的完成条件逐项验收。

## 本轮自动核验

`PvfProbe` 构建成功，三个 A21 内容版本的 NPC 角色、地图放置、货单、奖池容量、币耗、兑换材料和邮件声明断言通过。两条 CMD 机械区已从字段表重新生成，专项 Markdown 链接和 `git diff --check` 通过。协议对账工具自测通过，全仓对账在任务基线和本轮文档上均返回相同的 833 项失败与相同输出。本轮没有启动游戏服务或客户端。
