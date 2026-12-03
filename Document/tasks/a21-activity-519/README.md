# #519 赛丽亚房间活动装饰

[Issue #519](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/519) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 44 项。远端 `main` 和独立分支 `task/a21-activity-519` 的调查基线同为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。Issue 开放、无评论及明确前置。主线已有静态协议记录、通用城镇商店、独立掉落、赛丽亚房间判定、背包和邮件能力。检查消息注册、活动声明、提交历史、候选分支及关联 PR 后，未见这三条专属玩法的开放、状态写入或入场投影。已合入的 #371 [PR #385](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/385) 与 [PR #473](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/473) 提供消耗品基础，[A069 矩阵](../consumable-actions-371/action-matrix.md) 仍列作活动项。

## A21 玩家路径与内容

| 候选 | 已证行为 | 阻塞 |
| --- | --- | --- |
| 圣诞八槽 | **ContentStatic / Confirmed**。`monster/monster.lst` 把 `110370` 注册为国服历史活动哥布林，`etc/independent_drop.etc` 把它关联到兑换物 `490003503`。活动 NPC `20206` 绑定商店 `101216`，店内登记八种材料，每种售价 `490003503 × 1`，模板声明账号每日限购一件。`event/eventetc.evt` 按槽索引 0–7 列出 `490003493`、`490003494`、`490003495`、`490003498`、`490003499`、`490003501`、`490003502`、`490003500`。**ClientStatic / Confirmed**。背包使用材料会进入 [CMD `0x01D4`](../../../protocol/game/client-to-server/0x01D4.md)，成功时客户端扣一件并同步八槽。[NOTI `0x0196`](../../../protocol/game/server-to-client/NOTI-0x0196.md) 可投影全部槽。 | dev 内容只在 `map/common/(r)gate_seria.map` 的 NPC 段找到 `20206`，同名普通地图无该 NPC。扫描的 `dungeon/`、`map/`、`event/` 中未找到 `110370` 的直接放置，怪物动态生成条件待证。还缺同版运行的槽值上限、同槽重复、完成后是否另发奖、活动结束后退出和重登行为。 |
| 周年动画 | **ContentStatic / Confirmed**。`event/seriaroomdecoanimation.evt` 配置九个阶段，统一使用 `10000075`。**ClientStatic / Confirmed**。背包使用入口以当前阶段加一找所需模板，发 [CMD `0x0201`](../../../protocol/game/client-to-server/0x0201.md)。成功扣一件并同步一个进度，[NOTI `0x01C4`](../../../protocol/game/server-to-client/NOTI-0x01C4.md) 可单独投影进度，渲染端遍历已达阶段并另有完成效果。 | A21 当前开关、发料日界、账号或角色范围、结束重置及出包时机缺原生证据。release 和 upstream PVF 还保留阶段 9 发 `10000074 × 1`，dev 依 [#340 内容修订](../pvf-package-content-340/README.md) 删掉礼包和奖励条目。恢复 dev 发奖须先确认现行内容规则。 |
| `8493` 旧疲劳装饰 | **ContentStatic / Confirmed**。`event/seriaroomdecoevent.evt` 声明 `8493`、疲劳 `40`、最多 `56` 个物件及奖励档位，邮件期限字段为 `1339686000`。`stackable/event/common/event_8493.stk` 声明 `[seria room deco]` 及 `[seria room]`。`10000075` 也声明同一动作标签。 | A069 标签只识别模板家族。70 的旧玩法报文为 CMD `0x01EF`，NOTI 名指 `0x01AD`。A21 的对应方向未见这两个注册项，不能据枚举判断 `8493` 的原生发料、使用报文和发奖时机。需要单独采 `8493` 的右键动作。 |

圣诞模板带国服命名和历史配置。日服 2012 年公告确有地下城货币、城镇 Santa 兑换、圣诞树和赛丽亚换装。2014 年日服公告的圣诞活动则为礼物交换、限时礼品和疲劳增益。两份公告提供各自期次的历史背景，当前八槽和动画入口需用日服 A21 客户端核实。另有圣诞树成长的阶段、材料和奖励族，见 [CMD `0x01D5`](../../../protocol/game/client-to-server/0x01D5.md) 与 [NOTI `0x0197`](../../../protocol/game/server-to-client/NOTI-0x0197.md)。婚房由现有住房模块单独管理。[日服 2012 年公告](https://arad.nexon.co.jp/news/update_view.aspx?no=3680) · [日服 2014 年公告](https://arad.nexon.co.jp/news/update_view.aspx?no=5683)

## 服务端参照

- **70Reference**。`Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。`SeriaRoomAniDecoEvent::StartEvent/EndEvent`（VA `0x0827B4FA/0x0827B59E`）切活动标志，`StartAction` 遍历在线角色下发状态，`dailyresetData` 遍历登录角色尝试邮寄分阶段材料。`SendAniDecoItem` 累计发放阶段，达到表上限后停止发料。`Dispatcher_SeriaRoom_Ani_Deco_Event::read/process/send`（`0x081E8814/0x081E886A/0x081E8B64`）读取一个背包索引，在事件 `105` 开启且仍有下一阶段时校验模板，扣一件、进度加一、提交存档请求，然后查阶段奖励表并走系统邮件。`LoadSeriaRoomAniDeco` 和 `DB_UpdateSeriaRoomAnimationDeco::dispatch` 使用账号、服组、角色三键读写 `event_1208_seriaroom_anideco` 的发料和装饰两项计数。该包的 21 份初始化 SQL 没找到这张表的建表语句。70 请求/回执 CMD 同为 `0x0201`，该版本主动投影用 NOTI `0x01C1`，A21 用 `0x01C4`。旧 `Dispatcher_SeriaRoom_Deco_Event` 有 `0x01EF` 独立读槽、扣料和回执。
- **70Reference / ContentStatic**。`Research/tw70-pvf-archive/Script.20130704.pvf` SHA-256 `7D136C6AB1D2EF67A02662C5265B9453A9EFA7EC2227F20BAF5BC93E21CC2FCF`。该历史格式用 `read_legacy_pvf.py` 检查。周年动画材料和 9 阶奖励与 upstream 一致，旧疲劳装饰也含 `8493`。台服 70 的八种圣诞材料是 `8362–8369`。本次未在 70 符号、字符串及活动分发路径中定位八槽 `0x01D4/0x0196` 对应的业务实现，保留客户端和台服 PVF 证据。
- **ServerS4A21 参照**。`5ea893b6056426d3e0167963d229a2a7efb7376c`。在 `Server/DfoServer` 和 `Docs` 查活动名称、事件文件名、六个对应协议枚举及四个主要数值。`PacketTypes.cs`、`PacketTypesA21.cs` 有名称，`Game/Events` 有通用 `EventManager`，未找到专用 dispatcher、开关、进度表、材料发放或房间/登录投影。upstream 参照 PVF 的配置只能说明该套素材存在。

## 实施边界

生产接线的前提是确定适用期次、真实材料来源和状态所有权。可以复用[托管活动](../../ManagedEvents.md) 的期次和选角/在线刷新/回城投影、[角色用物位置](../../../Server/src/Dfo.Server.Application/Characters/CharacterItemUseDomainService.cs)、现有 NPC 商店和独立掉落。玩法状态由各自的活动领域持有。经证据确定相应事务后，将材料扣减、进度更新和本阶段权益一并提交，随后发送回执及必要投影。先用同账号的第二角色区分作用域，再设计状态键。奖励需按实际期次的有效 PVF 和已确认领取规则处理。通用 `0x0204`、普通通关和婚房均没有这些状态或报文。

当前交付为已确认的协议修正及验收路径。缺失证据直接决定活动能否开始、资产会怎样变化以及期末如何清除，生产路径保持未接入。

## 用户接手取证与验收

1. 使用 ClientStore 管理的 A21 `trace` 客户端，记录客户端 SHA、PVF 组件、服务器版本、区域和活动期次。用户安排测试时，用获准的隔离环境及两个测试角色。可信样本服应能自然发下活动或具备有来源的原生开启配置。先对照关闭状态，记录选角、首次进房，检查 NPC 和动画。只有地图或模板注入的会话可用于验证显示及构包。
2. 圣诞路径在有原生开启条件时确认活动哥布林出现、掉落来源和实际数量，再通过赛丽亚房间活动 NPC 换一类材料。采购买前后库存和限购，随后从背包使用，保存 `CMD 0x01D4` 双向正文和 `NOTI 0x0196`。继续测同槽重复、按索引选另一种材料、最后一槽及可能发奖。分别记录离房再进、正常退出重登、同账号换角色、活动结束前后是否显示和是否仍可消费。NPC 或活动怪缺失时，下一步补同版活动启停、生成/放置或原生抓包样本。
3. 周年路径先采活动开启与登录时的 `NOTI 0x01C4`，记录 `10000075` 是即时取得还是系统邮件取得、角色资格与跨日边界。背包使用一件后保存 `CMD 0x0201` 双向正文和库存变化，再测重进、重登、同账号换角色、第九阶段、重复消费和停用。分别保留材料计数、阶段和邮件证据。要复核历史完成奖励，选择已登记且含 `10000074` 的 release 或 upstream 参照组件作为单独对照。
4. 有 `8493` 原生样本时单独记录疲劳前后、领取入口和右键的真实命令族与类型，核奖励投递和到期。采集应记录帧族、方向、长度及正文。当前没有本活动 `WireCaptured` 或 `ClientVerified` 记录。

## 本地验证

- A21 镜像 `dnf-dump-20260922-194214-883-23144`（`AAAE2421…`）与 `dnf-dump-20260906-224501-769-42528`（`C85A7AE8…`）各通过 21 个 Capstone 指令锚点断言。仓库样本目录、`protocol/patterns/data/traces` 与 ClientEvidence 归档中未定位本活动对应帧。拾取日志字串中的 `8493` 处于其他报文的十六进制数据内，无法归为该模板的使用样本。
- `PvfProbe` 构建通过。`content:0.3.3-dev.1`（`A97132DD…`）、`content:0.3.2`（`E1F3A25C…`）和 `content:upstream-ref`（`8FA275A3…`）各通过 18 项内容断言，覆盖 EVT、道具、NPC、店铺、独立掉落和普通房间的静态引用。
- 现有 `UseStackable` / `ManagedEvent` 协议筛选 6 项通过。基础设施的用物、独立掉落、NPC 商店筛选在 dev 和 release 均为 30 通过、2 失败。基线失败包括独立掉落总行数预期 3046、实为 3179，以及普通赛丽亚商店页缺测试商品 `490003532`。
- Markdown 相对链接、四份协议页的生成区比对和 `git diff --check` 通过。仓库协议对账检查器报告 833 项既有差异，重新以基线 catalog 运行所得输出逐字相同。工作树没有生产代码改动。
