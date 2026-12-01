# #439 组队共享装备掷点任务契约

## 范围与验收

[Issue #439](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/439) 开放，核对时无追加评论。任务基线为 `d51f0f5b367f137ff3db275be73098bd74918fa8`，包含 #145/#438 合并提交 `8cdeef1538af4216fb9e79b5d58c0956e5e22706`。

- 核对共享地面装备的选择、资格、点数、胜者和通知。同一地面物最多成功结算和发放一次，提交后向仍在场的队员投影结果。
- 保持单人、普通确认、任务物品直发和金币路径。史诗竞标另见 [#458](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/458)。
- 自动验证覆盖发起者与队友分别获胜、并发与重复请求、离队、满包、提交失败回滚及房间重访。双 A21 实机还须核对两端的点数、胜者、地面移除和背包持久化。
- 本轮在已分配的独立服务端工作树内取证、做自动验证并本地提交。工作区外的客户端、文件和运行环境仅读。实机窗口由用户安排。

## 本服规则

2026-12-01 用户确认直接实现。真实队伍中，拾取怪物掉落的共享勇者装备，按「掷点」即结算。发起者和当前房间已加载、存活且在线的队员各掷 1–100。最高点并列时，仅并列者重掷，直到唯一胜者。双方系统栏显示每轮点数和结果。胜者满包时装备留在地面，新的掷点请求重新结算。

本服规则采用已证的 A21 请求和背包接收字段。原生资格、点数算法、专用结果窗及对应消息仍为 Unknown。实施前的 A21 双端同模板样本中，选择 0、1 都直接发给请求者。

## 参照服与内容

**70Reference。** `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。`CParty::get_item` VA `0x085A3B98`。`0x085A57C9–0x085A5890` 按队伍人数及物品路由条件分支。`0x085A5904–0x085A59FD` 检查队伍槽、运行态标记与入包容量，再生成点数。普通参掷基础为 1，存在轮转 `+40`、条件职业 `+30` 和指定接收者修正。`0x085A5AE1–0x085A5AF7` 按 `base + get_rand_int(100 - base)` 计算，上界参数为 100。`0x085A5BC6–0x085A5C28` 取严格更高的点数，后续同点正值在公布前减 1。无接收者时 `0x085A5C84–0x085A5CDB` 发 `00 16`，入包失败路径 `0x085A606E–0x085A60CA` 回 `00 04`，均在消耗地面物的调用前。`0x085A6246–0x085A632D` 以 NOTI `0x0027` 写四个 `u8` 槽位点数、胜者角色和槽位，广播给队伍。其正文是 `u16 ground + u16 picker + u8[4] scores + u16 recipient + u16 slot + u8 tail`。A21 多了 `+4` 分支字节，随后读八字节，且 A21 比对的接收者偏移为 `+13`。

**UpstreamStatic。** `ServerS4A21` `5ea893b` 的 `GetItemRequest.Parse` 只取前两字节，`DungeonCombatHandler.HandleGetItem` 在既有领取路径发成功 ACK 后转 `DropItemBuilder.BuildPickupItem`。构包器写八个零并将拾取者角色写入两个角色字段。第三方 `Research/third-party-s4a21-v3.3/decompiled` 的同名解析和拾取处理也只提供普通领取参照。

**ContentStatic。** dev `Script.pvf` SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。`PvfProbe lst equipment/equipment.lst` 核对 170200 为 `pant_lt_2choro201.equ`、`[rarity] 5`，17699 为 `belt_17699.equ`、`[rarity] 0`。测试端及 A21 upstream 的 `dstr.dat` 均有中、日、英的 `0x539D` 掷点按钮及 `0x028D` 结果标题。标题资源的存在尚未证明本副本的显示链。dev PVF 也含 `ui/bluemarble/` 及 `ui/event/chn_marble_dice_2014/` 旧活动骰子资源，相关事件协议如 `NOTI 0x01B0` 和 `CMD 0x0277` 单独解释。

## 实现

**CurrentImplementation。** 18 字节 CMD `0x002B` 正文仅在 `+2 = 1`、`+3 = 4` 时请求掷点。[地面拾取领域服务](../../../Server/src/Dfo.Server.Application/World/GroundPickupDomainService.cs) 取得当前房间的地面物和在场队员事实，由 [掷点规则服务](../../../Server/src/Dfo.Server.Application/World/GroundPickupDiceRuleService.cs) 判定资格，并使用显式种子结算。队伍外、未加载、死亡及已离场角色不参掷；发起者必须合格。原有拾取窗口选择 0 沿普通路径。

[地面领取存储](../../../Server/src/Dfo.Server.Application/World/DungeonRunStore.GroundDrop.cs) 依副本、房间版本和地面编号排他领取，成功提交后消耗装备。发起者收到 `01`，在场双端收到 [NOTI `0x0027`](../../../protocol/game/server-to-client/NOTI-0x0027.md) 和 [NOTI `0x01F7` mode 2](../../../protocol/game/server-to-client/NOTI-0x01F7.md)。`0x0027` 的 `+2` 为发起者，`+13` 与 `+15` 为实际胜者和其背包槽，中间八字节保持零。满包时向发起者回 `00 04`，双方收到点数及留地提示，地面编号可再次拾取。

**#458 对照。** `46115b949` 的史诗归属路径先给胜者发送库存更新，随后用 [NOTI `0x011D`](../../../protocol/game/server-to-client/NOTI-0x011D.md#458-地面对象和胜者背包查询) 投影史诗结果窗。其多人点数播报使用通用公告 [NOTI `0x01F7` mode 2](../../../protocol/game/server-to-client/NOTI-0x01F7.md)，由服务端组好文字，发给本次参与者。`bd92d7a74` 把史诗裁决移到领域层并保留这条播报。本服 #439 复用通用系统行。原生专用点数消息仍待取证。

## 已执行的隔离验证

Release 回归通过 2333 项，0 失败、0 跳过。范围包括 Unit、GroundPickup 和 DungeonPickupTransactionTests。新增用例验证通知的发起者与接收者字段、18 字节入口识别、最高点平局重掷、范围端点及未加载、离场、死亡排除及重访时满包保留、发放成功后不再出现。既有用例覆盖普通及重复领取、事务回滚、任务物品和金币。

隔离 Host 使用当前 dev PVF、临时 SQLite 和端口 54430–54434。DGN144 的测试专用掉落钩子让每只怪固定掉共享勇者装备 170200。双连接先确认选择 0，随后竞争和重发同编号请求，观察到发起者获胜和队友获胜。两端各收到同一拾取通知及点数行，逐件核对 SQLite 背包增量。另用双方满包的临时库两次请求同一编号，两次均回 `00 04` 与留地提示，背包持久化计数不变。固定掉落钩子仅用于隔离测试。

五份归档正文与双端原始记录逐字节比对通过，并核对了选择字节、地面编号、角色字段和目标槽。两份协议页的机器生成区逐字相同，本轮新增本地链接均可解析。全仓 `check-server-documentation-sync.py` 返回 786 条问题，包含注册映射无法解析等基线项。以主线原始 catalog 复跑的输出与本轮完全相同。

自动验证使用 `dotnet test Server/86JP.Server.slnx -c Release -m:4 --filter 'Category=Unit|FullyQualifiedName~.GroundPickup.|FullyQualifiedName~DungeonPickupTransactionTests'`。独立打线日志位于本地 `artifacts/a21-439/live/wire-fixture/`。

## 双 A21 验收

2026-12-01，用户在两台 A21 测试客户端确认掷点流程正常。14:32:19，B（`14502 / 0x38A6`）对地面编号 19 点「掷点」，[实帧](../../../protocol/game/client-to-server/samples/0x002B-2026-12-01-03.hex) 为选择 1、确认表单 4，ACK 为 `01`。A、B 收到[相同的拾取通知](../../../protocol/game/server-to-client/samples/NOTI-0x0027-2026-12-01-03.hex)，该通知保留 B 为发起者，指定 A（`14501 / 0x38A5`）为胜者、槽 17。服务日志与只读 SQLite 查询确认 170200 入 A 的槽 17。

按用户验收后的文案要求，勇者装备与史诗共用 `[Roll] [装备名] 角色:点数点 …` 点数行格式。每轮各发一条，胜者或满包留地另发系统行。发起者获胜、并发重发、离场、满包及房间重访以隔离自动验证覆盖。原生资格、专用结果窗及原生结果消息仍待取证。

格式调整后，Release 回归再次通过 2333 项，双连接分别验证了成功与满包时每轮点数行与独立结果行的顺序、正文和受众。

审核后的规则服务拆分通过 Release 回归 2334 项。测试用固定种子验证 1、100 和最高点并列重掷，双连接再次验证普通确认、掷点发放、重复请求及满包留地。
