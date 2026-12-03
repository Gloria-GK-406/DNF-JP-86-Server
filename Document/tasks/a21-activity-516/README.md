# A21 拼块放置与翻牌配对（#516）

[Issue #516](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/516) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 30 项。检查基线为远端 `main@6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。议题开放、无评论、无正式阻塞依赖。按名称、协议符号与议题关联查阅本地 refs、远端分支和 PR 后，未找到可集成的本仓拼图交付。前序 #499 的 `15928c28d` 是周签到测试与文档，拼图能使用的活动机制已在主线。

## A21 原生路径与内容

静态复核使用 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`，SHA-256 `aaae24216e0e260afa528445775e767d104f658fd68fdad21ec7bb601b9c8a3d`，镜像基址 `0x00400000`。客户端身份见 [A21 普查锚点](../../../protocol/patterns/data/probes/a21-census-anchors.md)。`PvfProbe` 只读核对 `content:0.3.3-dev.1`（`a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`）和 `content:upstream-ref`（`8fa275a3fc91b482d66a2dcd744acf3d309ba95eadc23bbbb0c209e9c2dedfd7`）。两档都保留以下两组资源。

| 玩家阶段 | 拼块放置 | 翻牌配对 |
| --- | --- | --- |
| 资格与入口 | **ClientStatic / High**。背包操作中的专用分支查询活动 `229`，把物品相关值交给对象，尝试打开窗口 `0x99`。活动期、角色等级和选角后第一次初始化顺序待采。 [入口与提交](../../../protocol/game/client-to-server/0x02EE.md#516-拼块放置入口与提交) | **ClientStatic / High**。窗口 `0x62` 的开窗路径查询活动 `2200` 并走等级读取与内容判定。`event/chn_event/chn_puzzleinfo.evt` 声明 17–86 级和每日初始机会 0。活动图标或日历链接的当前可达性待采。 [窗口与盘面](../../../protocol/game/server-to-client/NOTI-0x0420.md#516-翻牌配对盘面) |
| 拼块或机会来源 | **ContentStatic / Confirmed**。`event/dnfpuzzleevent.evt` 的随机箱 `10149028` 在物品索引内，候选为 30 种拼块 `10148997–10149026`，同权重。日服历史期从适正地下城掉箱。**Unknown**。当前活动 `229` 使用何种掉落条件和投放表。 | **UpstreamReference / Hypothesis**。v3.3 按适正地下城结算发机会。每次给 1、每日 20 的上限是其默认参数。**Unknown**。对应期次的发放触发、上限及角色或账号共用范围。 |
| 盘面与操作 | **ContentStatic / Confirmed**。EVT 声明 6×5、10 板。**ClientStatic / High**。放入所选格触发 `CMD 0x02EE`，服务端的拼块占位与板序由 `NOTI 0x02C1` 投影。 | **ContentStatic / Confirmed**。EVT 声明 14 套配对盘面，每套 16 格。**ClientStatic / High**。窗口选两格触发 `CMD 0x0436`，`NOTI 0x0420` 携盘面相关状态，`CMD 0x0437` 携奖励表键。 [选择](../../../protocol/game/client-to-server/0x0436.md#516-翻牌选择) · [领奖](../../../protocol/game/client-to-server/0x0437.md#516-配对奖励按钮) |
| 进度与完成 | 日服历史活动按账号参加，错放也消耗拼块，正确放置给临时 Buff，完成一板解锁下一板。**Unknown**。当前 A21 的错放扣除、Buff、重登持久化、账号共享及终板状态。 | v3.3 以角色及期次持久化点数，跨日换板并清空翻开记录和机会，配对成功加点，错配也耗机会。**Unknown**。原期次的状态归属、每日切换与完成盘面的效果。 |
| 发奖与兑换 | 日服历史活动每板寄完成箱，开箱得兑换物，另设拼块交换。EVT 声明 10 个板奖励与 `10149691` 终奖。两档的对应 `.stk` 都在归档内，11 个奖励 ID 均缺少 `stackable.lst` 登记。NPC `3047` 在 `npc.lst` 内，归档中的拼图 `.shp` 声明该 NPC，NPC 的店号 `124` 在 `itemshop.lst` 实际指向 NPC `3044` 的商店。归档的 `10149223–10149225` 使用 `10149222` 兑换，限购为 `account 2/2/4` 的日限，仍需对应期次确认。46 份 dev `.twn` 的脚本转储未匹配到独立数值 `3047`，动态出现条件待采。 | **ContentStatic / Confirmed**。奖励表两档 `30 → 490000684`、`150 → 490000685`，两件箱均登记。**UpstreamReference / Hypothesis**。v3.3 按领取档扣点并寄奖励。原期次是否扣点、可否重复领取、满包与邮件归属待采。 |

日服 Nexon 的 2016-12-07 至 2016-12-21 公告提供适正副本、拼块箱、背包开窗、放置、逐板解锁、邮件及 NPC 兑换的历史流程。盘面形状与当前 PVF 中的同类玩法可互证，EVT 内键 `event_1507_dnf_puzzle_event` 与上游 PVF 中 `10149028` 的 2015-08-13 期限指向更早的内容。两期道具清单、限购及奖励归属须独立核验。开发 PVF 移除历史期限后，道具也仍受活动与目录登记约束。 [日服官方历史公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7803)

`NOTI 0x0393` 有独立的 6 字节读取路径，暂无证据挂到 `229` 或 `2200`。`10006056` 是另一个国服勇士徽章主题的候选道具，原上游 PVF 标有 2015-09-22 期限，资源说明和 `[give goldcoin]` 标签无法提供本题的原生路径。#528 的 `chn_cardgame.evt` 和 `CMD 0x04BD` 是另一套卡片合成。 [0x0393 证据](../../../protocol/game/server-to-client/NOTI-0x0393.md#516-独立拼图状态候选) · [#371 消耗品调查](../consumable-actions-371/investigation.md) · [#528](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/528)

## 参照与主线覆盖

- **70Reference**。`Research/1995chen-dnf@504b4a3721dea6eb151d3fd536549ba3edbcdeeb` 的 `build`、`deploy`、`doc`、`other`、`plugin` 下已跟踪文本，以 `puzzle|jigsaw|拼图|パズル` 检索未定位相应处理。另查 `other/等级补丁/70/df_game_r`（SHA-256 `cf45f4e8514c3bf560dd322c146f8441249f6c28246ec8566dcf9ebc4e1b2eb7`）的 349389 个静态符号、3305 个动态符号及 `.rodata`、`.data.rel.ro` 可打印字符串，未找到 `puzzle|jigsaw` 命中。这个范围内无法确认 70 的独立入口、存档或奖励行为。
- **上游参照**。`ServerS4A21@5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `Server/DfoServer/Network/Core/PacketTypes*.cs` 登记协议名称。检索其已跟踪源码、`Docs` 和全仓同名文本，实际命中集中在枚举，未找到拼块放置或配对运行路径。旧 `86JP@25e6f0af600b32e550a9126fff5758b602f42ce4` 也仅命中相关枚举，且编号不同。独立的第三方 `Research/third-party-s4a21-v3.3/decompiled/DfoServer` 有配对重建。入口是 `GameProtocolHandler` → `InventoryHandler.HandleNativeMiniGame` → `NativeMiniGameService.TryPair/TryPairReward`，`NativeMiniGameRuntime.BuildPair` 组 `NOTI 0x0420`，服务把状态存到 MySQL 的角色、活动、期次记录。它能提供候选组包、配对及邮件流程，无法确认原生给次、点数或归属。拼块 `229` 未找到该分支可复用的处理。
- **CurrentImplementation**。主线有 [托管活动与投影](../../ManagedEvents.md)、[活动列表](../../../protocol/game/server-to-client/NOTI-0x006C.md)、[周签到适正判定](../../../Server/src/Dfo.Server.Application/Events/Features/WeeklyAttendance/WeeklyAttendanceRuleService.cs)、[邮件领域](../../../Server/src/Dfo.Server.Application/Mail/MailboxDomainService.cs) 和 [NPC 商店目录](../../../Server/src/Dfo.Server.Infrastructure/Content/PvfNpcShopDefinitionSource.cs)。现有商店解析会核对 `.shp` 内 NPC，故已观察到的 `3047 → 124 → 3044` 无法走通。未找到拼图的活动登记、专用收发注册、进度持久化或结算。同号 `CMD 0x02C1`、`CMD 0x0393`、`NOTI 0x02EE` 分属其他玩法。
- **WireCaptured / ClientVerified**。检索 `ClientEvidence/traces`、`protocol/patterns/data/traces` 和议题历史，未找到能同时核对包族、操作和客户端表现的拼图实帧或验收记录。

## 实施边界

本轮可独立交付的差额是 A21 字段、原生分流和内容断点。拼块放置缺已登记的板奖励、可达的兑换店与真实掉落来源。翻牌配对缺机会来源、进度归属、奖励规则及入口实帧，第三方默认参数无法解决这些缺口。两个活动均保留待取证，暂不登记运行时活动或发奖。补证后将 `229` 和 `2200` 分别接到托管活动声明及专用协议切片。进度由各玩法按证实的归属和期次持久化。玩法命令在现有事务内处理放置／配对、扣除和进度提交，使用邮件或经证实的既有发奖路径，并登记提交后的投影。适正通关作为取证确认后的来源事件，完成或领奖仍由各自的专用操作驱动。

[下一轮取证与验收](user-test.md)

## 本地验证

- `dotnet build Tool/PvfProbe/PvfProbe.csproj --no-restore --nologo` 通过。两份 PVF 的独立断言均通过，覆盖 10 板各 30 格、随机箱的等权拼块池、11 个未登记奖励、`3047 → 124 → 3044` 的索引冲突，以及 14 套翻牌盘面和两档奖励。
- 专项 Markdown 链接与锚点检查、六份协议机器区的基线比对、`git diff --check` 均通过。全库协议对账在本次文档和基线 catalog 上都报告相同的 833 项错误，其中包括无法从 Protocol 项目扫描解析 Data 项目的 `ClientMessageType` 值。检查器自测通过。
- 本轮交付针对静态证据。玩法运行、实际落库与实机验收待完成。
