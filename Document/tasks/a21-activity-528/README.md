# A21 三国英豪卡牌小游戏（#528）

[#528](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/528) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 第 32 项。远端 `main@6352d39b21a419f3f3a3a1788d1590beac0ec2b0` 与本工作树起点一致。Issue 开放，无评论、关闭关联 PR 或 GitHub 登记的前置阻塞。按议题号、活动名和协议符号核对两侧分支、PR 及本地提交，未找到可集成的 #528 生产实现。

## A21 玩家路径与证据

| 阶段 | 原生证据与剩余问题 |
| --- | --- |
| 找到 NPC 并进入 | **ContentStatic**。dev 与 upstream-ref 的 NPC `20137` 均声明 `[card game]` 和 `[card game compound]` 两个角色动作。两档含对局、合成、卡牌库存与结果资源。**ClientStatic**。对局菜单检查活动 `2311`，合成菜单独立检查 `2312`。活动名单使用既有 [NOTI 0x006C](../../../protocol/game/server-to-client/NOTI-0x006C.md)。第三方用 [NOTI 0x027F](../../../protocol/game/server-to-client/NOTI-0x027F.md#三国英豪入口的动态-npc-参照) 动态放置 NPC。两档的 `event/eventlist.etc`、`event/ingameeventlist.etc` 与抽查的四份事件窗口索引均未查到对应项，dev 的 `map/town/common/(f)gate_seria.map` 和 `map/town/common/(r)gate_seria.map` 也未列该 NPC。实际进房刷新、开关切换与日服客户端显示仍需采样。 |
| 获得并持有卡牌 | **ContentStatic**。`event/chn_event/chn_cardgame.evt` 有四档各 11 张，共 `490000247–490000290`。卡牌 `[tcg]` 含类别与 LP，和活动奖励、合成概率同属专用内容。初至特级盒 `490000600–490000603` 按各自奖池出牌，合成首奖盒 `490000604` 又含初级盒，`10008905` 可选一张神器卡。**Unknown**。玩家首次取得卡盒的 A21 投放条件、次数、投放对象及落袋路径。与 [#506 三国活动副本](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/506) 的材料供给关联需采样，四个 DGN `4115–4118` 已确认索引存在，直接读取这些 DGN 未见活动卡盒投放行。 |
| 组牌、开局、逐轮出牌、结束 | **ClientStatic**。DSTR 76599–76600 指出选难度和五张牌，每轮比 LP，平局计玩家胜，五轮内先得三胜者赢，貂蝉对吕布有固定优先规则。原生检查所选难度尝试计数小于 5，并检查五个选牌字段。开局、出牌与退出使用 [CMD 0x04BC](../../../protocol/game/client-to-server/0x04BC.md#a21-三国英豪对局与领奖)。**Unknown**。账号或角色归属、重置边界、提前离场结算及第三方平局结果码的兼容性。 |
| 合成 | **ClientStatic**。选两素材并提交 [CMD 0x04BD](../../../protocol/game/client-to-server/0x04BD.md#a21-三国英豪专用合成) 两个库存位置。成功回执携带两个输入和新牌的物品 ID。**ContentStatic**。合成表按四档排列，档内与升一档权重分别为 `8000/2000`、`9000/1000`、`9500/500`、`10000/0`。**Unknown**。混档是否允许、允许时如何选用概率行、同槽和叠堆规则、拒绝原因与库存增量顺序。 |
| 领取并查看资产 | **ContentStatic**。有 10 个奖励行，覆盖合成、当日胜场、参与次数、五档累计胜场和特殊胜场，奖励物品范围 `490000604–490000613`。**ClientStatic**。领奖发 `0x04BC` 动作 4，[NOTI 0x0499](../../../protocol/game/server-to-client/NOTI-0x0499.md#a21-三国英豪奖励状态) 更新独立于 ACK 的进度。**Unknown**。首次进窗同步时点、领取的资产去向和跨角色／日切范围。 |

## 三方来源

- **ClientStatic / ContentStatic**。A21 客户端 SHA-256 `1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。反汇编使用 `ClientEvidence/dumps/dnf-dump-20260922-194214-883-23144/DNF-memory-rva.bin`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，基址 `0x00400000`。读两份 `dstr.dat` 的 `FILE/102/1042` 得到相同的该活动规则语义。PVF 用 `PvfProbe` 对比 dev `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2` 与 upstream-ref `8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`。事件已解码内容一致，两档的 NPC 角色、44 个卡牌文件及初级卡盒均可查。已有协议 trace 与共享 ClientEvidence trace 中按三个协议号、活动名和卡牌名定位，未找到归属于该活动的 **WireCaptured** 或 **ClientVerified** 样本。开发客户端存在区域资源仅说明本地具备内容。
- **70Reference**。用 `llvm-nm` 查符号化 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。检索 `CardGame`、`ThreeKingdom`、`CardCompound`、`PlayingCard` 无命中。查 `MonsterCardBind` 命中 `MSG_MONSTERCARD_BIND` dispatcher 模板和 `STExpertJobScript::GetMonsterCardBindRate`，对应旧版常驻怪物卡合成。符号检索未发现本活动的玩法实现。
- **UpstreamReference / ServerS4A21**。本地上游 `5ea893b6056426d3e0167963d229a2a7efb7376c` 的普通和 A21 枚举给出三个协议名，在 `Server/DfoServer` 内全词搜索及检查 `GameProtocolHandler` 只找到命名。实际注册的怪物卡合成 `0x019E` 是常驻玩法。
- **UpstreamReference / 第三方 v3.3**。只读参考 `Research/third-party-s4a21-v3.3/decompiled/DfoServer`，发布 EXE SHA-256 `DA091EE559C0E615FBDDC8D9FD11BD332EBDB120F12F880959EBC766310AE701`。`KronosNpcBodyBuilder`、`NativeActivityScheduleNotifier` 提供入口投影。`GameProtocolHandler` 将两个 CMD 分派到 `InventoryHandler` 的独立 handler。`ThreeKingdomCardGameConfig` 读取 PVF 五难度对手牌组与奖励，`ThreeKingdomCardGameService` 将牌局与计数记到账号，以游戏日重置部分状态，领取经邮件提交。`ThreeKingdomCardCompoundService` 只接受同档卡，允许同一叠堆数量至少为 2，提交扣发后回 ACK、背包刷新和进度。对局实现在等 LP 时发平局码且未累计玩家胜场，与 A21 的 DSTR 规则不一致。未在该参照的卡牌服务中确认活动卡盒的首投放。参照端的资格、同档限制、重登策略和发奖渠道都需用 A21 样本或项目规则裁定。
- **CurrentImplementation**。[#553](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/553) 已合入通用托管开关、日历和刷新参与者。[#436](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/436) 已合入 #417 常驻怪物卡片合成，其普通路径有实机记录。通用开包、背包事务和邮箱可以复用。主线未发现 #528 的活动声明、动态 NPC 投影、两个命令注册及奖励状态写端。相同 type `0x04BC`、`0x04BD` 的主线 NOTI 分别服务公会红包和安图恩，和本任务分属不同命令族。

## 首版规则

2016 年的区域实录记录了赛丽亚房间入口、五张不同的牌、五档各每天五次、平局计玩家胜及跨档合成。跨档权重由首版规定。同期说明记载三国副本、小游戏和红包可获得卡盒。首版通过现有 GM 邮件投放首副牌，玩家用活动奖励继续补充。三国副本的材料投放由 #506 接续验证。 [当期版本专题](https://dnf.17173.com/zt/2016cjbl/index.shtml?from=2015sy) · [当期玩家实录](https://dnf.17173.com/content/01292016/100543405_all.shtml) · [同期活动说明](https://games.sina.cn/gzone/dnf/2016-01-28/details-ifxnzanh0203049.d.html?vt=4)

- 运营在 GM 活动页分别排期启用 2311、2312，出厂关闭。两者共用赛丽亚房间内的动态 NPC。进房、刷新及选角投影沿托管活动框架。进度和成功回执用此前确认的 A21 布局。
- 对局使用 PVF 的牌面与对手档位。开局核验五张实体牌并扣一次机会，每张卡在同一局只能出一次，出牌不消耗卡片。平局归玩家，貂蝉克吕布，先胜三轮结束。主动退出不计完成。对局最多 30 分钟，随会话和城镇访问失效。
- 合成一次扣两张，允许同叠堆有两张的情况。跨档用较低档的 PVF 权重，同档按本档。提交后的回执和绝对库存更新沿既有投影。
- 进度按账号和 2311 期次保存，游戏日刷新前 4 项奖励和每日计数。其余奖励及档位胜场按期次累计。奖励取 PVF，领取通过既有邮箱，领取标记和发奖同事务。

与 [#506 三国活动副本](../a21-activity-506/README.md) 合并后，两处入口都可用。暗黑城赛丽亚房与莫妮共用 NPC 动态投影编码器及入城通知；两者各发自己的 NPC。营地沿用 PVF 静态放置的克洛诺斯。上一版 `1123` 通关时实际拾到初级牌盒 `490000600`，联测另用 GM 邮件准备一副练习牌及合成材料。

## 本地验证

- `PvfProbe` 构建通过，实读两档活动配置、NPC 角色、卡牌和卡盒。只读调用主线 `IPackageOpeningDefinitionSource.GetAsync`，两档 `490000600–490000603` 分别读出 33、22、22、11 个候选，`10008905` 读出 11 个可选项，`490000604` 都能解析出 `490000600`。核验的是现有内容解析能力，活动投放与资产实录待采。
- 对 A21 镜像哈希和 18 处反汇编锚点的断言通过。7 个 Markdown 文件的新增本地链接及协议页生成区核对通过。全量服务端协议对账输出与本轮基线逐字一致，均报 833 项扫描或登记问题。
- dev PVF 下 41 项 Host 回归通过。隔离 TCP 走通选角、房间往返、三胜结算、混档合成、同槽拒绝、领奖、重放与重登。直接核对临时库中的余额、奖励邮件与进度。隔离 GM HTTP 回归覆盖开关、撤场与日切。upstream-ref PVF 下同一 TCP 路径通过。
- 迁移工具 35 项、应用 65 项、城镇协议 39 项、GM 前端 202 项通过。服务端 Release 与 GM 前端均完成构建。
- 协议项目全测通过 2783 项，跳过 70 项。两项选角用例失败，在未修改的 `main@6352d39b2` 复现相同的第 13 帧摘要差异和 73/74 帧差异。全库协议文档扫描器当前无法直接读消息枚举。显式解析本活动的两个枚举后，6 个实际收发身份和目录链接均通过对账。
- 2026-12-05，`1123` 在隔离客户端完成一局新手对战，以三胜结算，完成两次合成。测试库核实累计首胜、合成次数、已领标记，以及合成奖励和每日首胜奖励进邮箱。单独开关、跨日及其余边界用例见 [隔离演练命令及实机步骤](user-test.md)。
- 合并后使用 #506 候选 PVF 重跑卡牌 3 项。真实 TCP 用暗黑城动态入口打完对局，再到营地完成合成和领奖；核对非法输入、重放、重登与每日次数。GM 回归覆盖显隐和日切，另验证从 v64 迁移时保留四日挑战与三国副本记录。
