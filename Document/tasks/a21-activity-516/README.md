# A21 拼块放置与翻牌配对（#516）

[Issue #516](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/516) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 30 项。合入候选基于 `main@906ced4c3`，主线数据库迁移为 v98 → v99。

## 首版玩家流程

首版选用国服翻牌配对 `2200`。2016 年同期报道能确认活动存在，2017 年后续版本报道描述了机会和牌面日更、点数跨日保留。规则候选另参考 v3.3 的服务端实现。日服 Nexon 公告的拼块放置是独立玩法，保留在下文取证。 [2016 年同期报道](https://dnf.17173.com/content/02292016/150742555_all.shtml) · [2017 年玩法说明](https://dnf.52pk.com/xinwen/6989502.shtml) · [日服拼块活动公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7803)

1. GM 在「翻牌配对」配置有效期并启用。默认关闭，启用前从现行 PVF 检查盘面、适用等级和两档奖励是否可投递。活动日历以 `0x006C` 发布或移除 `2200`，启用时选角、活动刷新及回城发送 `0x0420`。入口为 A21 内置活动图标，日历条目未配置窗口链接键。`3047` 属于拼块放置 `229`，本活动没有城镇 NPC 显隐登记。
2. 活动期间，账号每天首次使用 17–86 级角色成功选角进入游戏时领 5 次，同账号重登或换角色不会重复发放。普通非练习适正地下城结算，每个账号同一趟加 1 次，每日获取次数不限。适正判定复用服务端的地下城等级规则。机会与盘面在服务端游戏日切换时重置（默认北京时间 06:00），通过托管活动刷新向当时在线的合格玩家推送。保持在线跨日时，重新选角可领取新一天的赠次。服务器只采用牌面素材齐全的盘面。当前 A21 素材覆盖第 1 板，因此每日重开第 1 板。账号同一期次内保留点数。
3. 城镇中一次选两个不同且未配对的格子，配对成功或错配均消耗一次。成功保留这对牌并加 10 点，重复选同一格、选已配对格和没有机会时拒绝。完成当日八对之后等次日换盘。账号下角色共享状态，资格按当前角色判定。
4. 选 30 或 150 点奖励可兑换当前 PVF 表中的 `490000684` 或 `490000685`。兑换在同一事务内扣相应点数，并由 `GrantByMailAsync` 向操作角色的邮箱寄送一件箱子。投递未确认一封、一件时回滚。点数不足时拒绝。余额仍足时可继续按档兑换，重传的过期帧不重复处理。

上述给次、每对点数、状态归属、换板和兑换政策是本服候选规则。GM 可设期次、有效期及启停。盘面和档位奖品由候选服务端所用 PVF 提供，启用时冻结校验，内容变动需要显式新期开启。用户已实测打开窗口及翻牌操作，隔离服读回 150 点扣为零及一件 `490000685` 邮件附件。2026-12-10 以 1123 实测适正通关一次给 1 次，界面显示 496 → 497，账本仅新增一条。实机当时使用登录赠 10 次的构建，现行 5 次由选角回归测试核对。跨日表现仍待实机核验。 [本地演练与实机步骤](user-test.md)

## A21 原生路径与内容

静态复核使用 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`，SHA-256 `aaae24216e0e260afa528445775e767d104f658fd68fdad21ec7bb601b9c8a3d`，镜像基址 `0x00400000`。客户端身份见 [A21 普查锚点](../../../protocol/patterns/data/probes/a21-census-anchors.md)。`PvfProbe` 只读核对 `content:0.3.3-dev.1`（`a97132dda0970b3e0ce7c3de8052acf0be2664f52e26c819b1d8cb6d427cfcd2`）和 `content:upstream-ref`（`8fa275a3fc91b482d66a2dcd744acf3d309ba95eadc23bbbb0c209e9c2dedfd7`）。两档都保留以下两组资源。

**牌面素材兼容性**。实机在第 3 板出现翻开空白、牌背和奖励图标正常的现象。`pairpuzzle.xui` 的牌面控件使用 `Interface2/event/chn_PairPuzzle/card.img`，A21 b1 的 RVA `0x00B5105C` 和 `0x00B513D9` 将格子里的牌号直接传给按零基索引取图的 `0x023D7F30`。Client-516、dev、0.3.2 和上游客户端的 `sprite_interface2_event_chn_pairpuzzle.NPK` 哈希一致（SHA-256 `24527ffd0ba340c91d75959d2c2c1206bd81591d8526c5c072cce0af578414cf`），`card.img` 只含 9 帧，第 3 板的牌号为 17–24。现行 PVF 的 14 板中，仅第 1 板全部使用 1–8。服务端过滤无完整素材的盘面；从旧测试版升级时，GM 新建期次再启用，原期次记录保留。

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
- **CurrentImplementation**。首版沿用 [托管活动与投影](../../ManagedEvents.md)、[活动列表](../../../protocol/game/server-to-client/NOTI-0x006C.md)、[适正判定](../../../Server/src/Dfo.Server.Application/World/DungeonRecommendation.cs) 与 [邮件领域](../../../Server/src/Dfo.Server.Application/Mail/MailboxDomainService.cs)。翻牌的期次和账号进度由专属 SQLite 表保存，已结算通关沿用活动去重表。拼块活动的 [商店目录](../../../Server/src/Dfo.Server.Infrastructure/Content/PvfNpcShopDefinitionSource.cs) 对 `.shp` 内 NPC 有一致性检查，`3047 → 124 → 3044` 无法走通。同号 `CMD 0x02C1`、`CMD 0x0393`、`NOTI 0x02EE` 分属其他玩法。
- **WireCaptured / ClientVerified**。检索 `ClientEvidence/traces`、`protocol/patterns/data/traces` 和议题历史，未找到能同时核对包族、操作和客户端表现的拼图实帧或验收记录。

## 本地验证

- `dotnet build Tool/PvfProbe/PvfProbe.csproj --no-restore --nologo` 通过。两份 PVF 的独立断言均通过，覆盖 10 板各 30 格、随机箱的等权拼块池、11 个未登记奖励、`3047 → 124 → 3044` 的索引冲突，以及 14 套翻牌盘面和两档奖励。
- 隔离宿主覆盖 GM 配置、原生状态投影、真实结算命令、错配、重传和重连。翻满八对后旧盘面不可再翻，06:00 的在线刷新将剩余机会和已匹配记录清零并推送下一板，点数跨日保留。30 点和 150 点领取均核对扣点、单封邮件及余额不足时拒绝。现行真实 PVF 通过两档奖励的启用检查。
- 1123 的隔离快照由 SQLite backup API 创建，沿候选分支迁移至实验服 v84，完整性检查、客户端版本校验、Gate 登录及活动启用读回通过。实验服版本号与后续主线同号版本的结构不同，合入版验收使用主线基线的独立数据库。
- 拼块放置 `229` 的专用提交、板完成与兑换尚未接入。首版的真实 A21 玩家操作见 [实机用例](user-test.md)。
