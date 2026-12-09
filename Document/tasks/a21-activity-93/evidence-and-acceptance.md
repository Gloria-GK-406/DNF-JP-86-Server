# #93 抓娃娃取证与验收

[#93 抓娃娃／抽取](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/93) 属于 M27，是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 23 项。远端 Issue 为 `OPEN`，无评论、无 GitHub 阻塞依赖。核对基线为远端 `main` 的 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`，工作分支为 `task/a21-activity-93`。

本分支接入了可配置启用的首版。原生菜单、动画与两个命令由 A21 客户端现有路径承接，服务端负责扣币、奖池、一次性结算和邮件。A21 的开局、抓取、兑换扣料和发奖画面仍待实机验收。

## 历史资料

- 日服 2013 年更新公告记载，马蒂亚斯商店出售游戏卡，持卡可玩，稀有奖品的抓取概率较低。2018 年 ORIGIN 维护公告宣布关闭该 NPC 的抓娃娃功能。 [日服上线公告](https://arad.nexon.co.jp/news/update_view.aspx?no=3804) · [日服停用公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=8857)
- 韩服官方更新说明和开发方演示记载硬币兑换材料按日变化，启动时消耗门票，玩家有 20 秒操作，抓到目标仍可能掉落，已开局关窗会失去本次机会。2015 年韩服玩家实录补充了六个展示项、到时自动下爪及钢铁碎片兑换。 [韩服更新说明](https://df.nexon.com/pr/actupdate/MDAwMzc/?cat=105) · [韩服官方实录](https://df.nexon.com/community/news/magazine/121137) · [2015 年玩家记录](https://www.inven.co.kr/board/df/4307/33)

## 候选规则

在隔离服务设置 `CraneMinigame__Enabled=true`，默认关闭。启用时 `CraneMinigame__ExchangeIndex` 默认 `0`。档位由同版 PVF 读出，dev 的 0、1、2 档分别是 `3332 × 5`、`3341 × 10`、`3333 × 3`。首版采用固定档位，选角发送的档位与商店实扣共用此规则。装备兑换仍使用各商品声明的钢铁碎片成本。

等级至少 79 且在城镇 14 区域 0 的在线角色可以启动。每次开始按请求槽位扣一枚硬币，服务端按 `viewRatio` 加权无放回选六项，保留 PVF 原始条目索引，仅选用当前内容能交付的物品。服务端对可选条目的 `pickRatio` 在开局时独立判定并保存，客户端决定何时下爪。抓取请求必须匹配当局展示的索引和物品 ID，第一笔有效选择即结束该局。普通抓空与拒绝沿用参照应答 `00 04`。

首版命中一律邮件投递，邮件和局面关闭随同一事务提交。断线、回选或离开区域销毁未结算局面，已付硬币保留扣除，已提交邮件重登可领。两角色在同一地图也各玩各的。客户端关窗缺独立通知；30 秒是结算的宽限期，不是开局冷却。新的合法开局扣一枚硬币并替换未结算局；同序号重放不重复扣币。背包无硬币、请求错槽、错物、过期和重复抓取都不发奖。

## A21 玩家流程与证据

| 环节 | 已确认 | 待确认 |
| --- | --- | --- |
| 入口 | **ContentStatic / Confirmed**。城镇 `14` 的 `town/slough.twn` 将 area `0` 指向斯洛特下街，准入声明为等级 `79`。该区域的地图放置 NPC `79` 马蒂亚斯。`npc/nessman.npc` 声明 `[item shop] 60`、`[crane minigame] 2`，并提供娃娃机菜单角色。 | A21 通过正常城镇路径抵达后的菜单可见性、开启条件和角色资格。 |
| 硬币兑换 | **ContentStatic / Confirmed**。`itemshop/nessman.shp` 即商店 `60`，列出硬币 `2660547` 和装备 `100320079` 至 `100320082`。硬币 `.stk` 的通用 `[need material]` 是 `3170 × 1`。专用 `etc/craneminigameitem.etc` 列出三组 `3332 × 5`、`3341 × 10`、`3333 × 3`。A21 有选档接收逻辑和入场值 0 的样本。 [兑换协议](../../../protocol/game/server-to-client/NOTI-0x01A8.md#a21-娃娃机兑换材料档位) | 正常商店显示和实际扣除哪一组，槽位选择来源、是否轮换与切换边界。 |
| 开局 | **ContentStatic / ClientStatic**。专用表 `[material]` 为 `2660547 × 1`，`[viewCnt]` 为 6。硬币类型为 `[material] 0`，原生抓取路径从主背包查找其槽位。当前证据支持消耗一枚硬币对应一次开局。 [开局协议](../../../protocol/game/client-to-server/0x01E6.md#a21-开局与应答) | 二次开局、未抓即关窗、失败以及断线是否消耗或返还硬币，是否另有次数限制。 |
| 选格与动效 | **ContentStatic / ClientStatic**。专用表有 114 项，每项含物品、数量、`viewRatio` 和 `pickRatio`。客户端可读取六个展示条目值，选中后发送索引及物品 ID。PVF 有待机、落爪、抓中和抓空的资源声明。 [抓取协议](../../../protocol/game/client-to-server/0x01E7.md#a21-抓取结果) | 开局应答与实际格位的对应，抓中、抓空和错误的结果分支及动画，展示是否加权无放回。 |
| 发奖与后续兑换 | **ContentStatic / Confirmed**。专用表声明 `[send mail]`。奖池含钢铁碎片 `10000066`，商店四种装备各声明 `10000066 × 30`。 | 背包有空位和满包时的入账渠道，邮件读取和重登持久化，装备兑换实际余额变化。 |
| 退出和并发 | **Unknown**。协议资料中已定位开局和抓取两个请求。 | 关窗、离开 NPC、换区、换角色及重连后本轮是否作废。确认同地图第二角色可否独立使用，是否有机台占用和队伍同步。 |

### 实机：旧局未结算时再次开局

- **ClientVerified 与服务端出站编码日志（非 WireCaptured）**：2026-12-09 22:54:14.747 第一次 `01:01E6` 成功（46 B 帧）；22:54:24.292 第二次 `01:01E6` 被拒（17 B 帧），中间无 `01:01E7` 响应。窗口倒计时停在 `0`，两按钮置灰，仍显示四枚硬币。证据位于隔离目录 `artifacts/a21-activity-93/live/crane-225424-repro.log`。
- **ClientStatic**：`0x011025F0–0x01102660` 无抓取目标时只更新本地文案，不发抓取请求；`0x011033ED–0x0110341D` 发开局后禁用按钮；开局失败分支 `0x0110375B–0x011037CD` 只报告失败，不走成功分支的界面状态切换。
- **CurrentImplementation**：新开局只在扣币成功后替换旧局。抓取协议没有局 ID，在被替换局的原结算期内，新局不抽取其条目，晚到的旧抓取也不发会推进界面状态的应答；扣币失败不破坏旧局。回归以实测 9.5 秒时差模拟重开，覆盖扣币和后续发奖，保留实机复测。
- **ClientVerified（用户复测）**：用户使用隔离服 1123 在斯曼工业基地找到原生马蒂亚斯 NPC，进入抓娃娃窗口并复现上述卡窗。应用重开修复后重新启动同一隔离服和免登录客户端；用户回复「ok，符合预期」，同意创建 PR 并合并。确认范围为原生入口和卡窗复测；三档轮换时序、独立多人对照及所有失败动画未逐项实测，不据此标记通过。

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

主线基线无专用开局和抓取切片。首版在独立分支接入两条命令，采用 GameplayExecutor 的工作单元，将精确会话的单局状态与背包／邮件变更一起提交。商店复用通用购买事务，只在启用时覆盖 NPC 79 商店 60 的硬币价格。关闭开关时，选角通知保留基线字节来源。

## 下一次 A21 实机取证

1. 在获准的隔离服务启用首版，确认服务端与 ClientStore `trace` 客户端使用同一 PVF。用等级至少 79 的测试角色，沿正常城镇路径进入斯洛特下街，点 NPC 79。先用零硬币记录菜单、窗口、拒绝提示及是否发 `01:01E6`。
2. 对同一个角色准备两次各一枚硬币，并把硬币放在不同主背包槽位。每次从 NPC 菜单开局，记录显示的材料、开局前后余额，采 `01:01E6` 双向包和六项展示。再测硬币不足及已开局时重新按开始。
3. 等待原生路径出现抓中和抓空各一次，记录所选格位、展示物品、`01:01E7` 双向帧与动画。抓中时验证邮件，抓空时确认余额只消耗开局硬币且没有新邮件。满包抓中后清空一格再领取，重登复核。
4. 档位 0 下准备 `3332 × 5`，从马蒂亚斯商店换一枚硬币并对账。配置改为 1 或 2 后重启隔离服务并重新登录，重复检查 `00:01A8`、界面报价、实扣和硬币变化。准备 30 个钢铁碎片，验证商店装备兑换以及不足时的拒绝。
5. 同一角色测试开局后关闭窗口、离开城镇区域、换角色和断线重登各一次，记录能否重进旧局及硬币余额。另用两个角色同时打开、各抓一次，确认局面和奖励归属，观察是否存在共享机台限制。隔离自动测试覆盖重复结算、并发和事务失败重试，实机记录正常退场和恢复。
6. 原始证据通过 ClientStore 归档。只保留游戏相关帧、状态变化和物品差额。以用户确认的原生界面与资产结果为 `ClientVerified`，再按 #93 的完成条件逐项验收。

## 本轮自动核验

本轮隔离回归入口如下。测试使用临时 SQLite 数据库及已注册的协议解码、命令、商城、库存和邮箱。

```powershell
$env:PVF_ARCHIVE_PATH = 'E:/Project/DNF/ClientStore/mounts/dev/content/Script.pvf'
dotnet test Server/tests/Dfo.Server.Application.Tests --filter 'FullyQualifiedName~CraneMinigameTests'
```

解决方案构建通过，Application、Protocol、Host 定向回归共 165 项通过。含 5 个玩法用例和 3 个选角档位用例，覆盖真实 dev PVF 硬币及钢铁碎片兑换、原生帧形状、扣币与库存投影、抓中和抓空、重复请求、越区、超时、回滚后重试及新会话领取。

扩展回归中有 1 个既有商店断言失败，`PvfNpcShopDefinitionSourceTests.The_two_sampled_npcs_resolve_their_actual_shop_pages` 在同一 dev PVF 的基线独立构建中同样失败于赛丽亚商品 `490003532`。静态协议对账工具无法解析位于 Data 的入站枚举。两条新增命令因此各新增 2 条诊断，输出由 833 变为 837。真实注册表的 opcode 测试和从注册解码器进入的玩法测试均通过。

本轮使用隔离测试数据，真实 A21 客户端留待验收。

## 2026-12-09 主线变基及实机准备

- 基线更新至 `b6e6574a4`。保留主线既有活动的 NPC 投影及商店分支。
- **ContentStatic / Confirmed**：当前 dev PVF 中 `map/slough/slough_down_street.map` 和 `map/town/slough/slough_down_street.map` 的 NPC 列表均包含 `79`。该 NPC 同时承担普通商店和任务功能，不是活动专用动态 NPC。启用和关闭抓娃娃不应额外发送动态 NPC 添加/移除；应保留原生地图放置，只由服务端活动开关控制抓取及兑换规则。新增真实 PVF 城镇入口回归，实机菜单显示仍待确认。
- **CurrentImplementation**：命中奖励改用变基后主线 `GrantByMailAsync` 的物品写入边界，并显式开启在线投递通知；继续使用局 ID 对应的唯一邮件投递键，邮件和局面结算同一事务。不开直接物品表写入旁路。
- 隔离 dev PVF 验证：玩法 5 项、协议 3 项、原生 NPC 内容 1 项均通过；发布 Host 成功。测试库从独立 1123 快照复制并经 `DbMigrate` 升至 v87，隔离 Host 只监听回环地址，登录 HTTP 200，GM 正常邮件接口成功发放测试材料且数据库读回一致。未启动游戏客户端，未取得新的 ClientVerified 证据。
