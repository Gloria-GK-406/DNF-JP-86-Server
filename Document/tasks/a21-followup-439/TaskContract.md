# #439 组队共享装备掷点任务契约

## 范围与验收

[Issue #439](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/439) 开放，核对时无追加评论。任务基线为 `d51f0f5b367f137ff3db275be73098bd74918fa8`，包含 #145/#438 合并提交 `8cdeef1538af4216fb9e79b5d58c0956e5e22706`。

- 核对共享地面装备的选择、资格、点数、胜者和通知。规则与线序确证后，同一地面编号只结算和发装备一次，提交后向仍在场的队员投影结果。
- 保持单人、普通确认、任务物品直发和金币路径。史诗竞标另见 [#458](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/458)。
- 自动验证覆盖发起者与队友分别获胜、并发与重复请求、离队、满包、提交失败回滚及房间重访。双 A21 实机还须核对两端的点数、胜者、地面移除和背包持久化。
- 本轮在已分配的独立服务端工作树内取证、做自动验证并本地提交。工作区外的客户端、文件和运行环境仅读。实机窗口由用户安排。

## 实现判定

**本轮交付为证据与阻塞记录。** A21 按钮、现行服双端线证和通知的装备接收者字段已闭合。取得原生结果帧或受控差分之前，真实参与资格和点数显示仍缺证。按 [CMD `0x002B`](../../../protocol/game/client-to-server/0x002B.md#2026-11-29-拾取确认与掷点选择) 与 [NOTI `0x0027`](../../../protocol/game/server-to-client/NOTI-0x0027.md#2026-12-01-同款勇者装备对照) 的证据边界，现行代码仍办理普通拾取。2026-12-01 双端同模板对照取得勇者确认与掷点的实帧，分别落入选择 0、1，均直接发给请求者。

| 决定实现的事实 | 当前证据与所缺样本 |
| --- | --- |
| 参掷资格 | `ClientStatic` 只证实客户端发起条件。需核在场、死亡、职业限制、拾取保护和满包是否改变候选集，及其他队员是否需要提交请求。 |
| 点数与平局 | `70Reference` 有上限和规则线索。A21 的取值范围、加权、同点和等待时间仍为 `Unknown`。少量实帧可确认传值与显示，范围端点和同点还需更多观测、原生实现或裁定。 |
| 获得者与出站顺序 | `ClientStatic` 已证 `NOTI 0x0027` 的 `+13` 决定入包客户端、`+15` 决定槽位。需采一份发起者落选的原生双端成功序列，确认非零结果、通知身份、槽位映射与 ACK 顺序。 |
| 离队、超时与满包 | `Unknown`。需区分领取前排除、发起后离场、无合格者、有合格者但入包失败，及地面装备能否再次发起。 |

## 参照服与内容

**70Reference。** `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。`CParty::get_item` VA `0x085A3B98`。`0x085A57C9–0x085A5890` 按队伍人数及物品路由条件分支。`0x085A5904–0x085A59FD` 检查队伍槽、运行态标记与入包容量，再生成点数。普通参掷基础为 1，存在轮转 `+40`、条件职业 `+30` 和指定接收者修正。`0x085A5AE1–0x085A5AF7` 按 `base + get_rand_int(100 - base)` 计算，上界参数为 100。`0x085A5BC6–0x085A5C28` 取严格更高的点数，后续同点正值在公布前减 1。无接收者时 `0x085A5C84–0x085A5CDB` 发 `00 16`，入包失败路径 `0x085A606E–0x085A60CA` 回 `00 04`，均在消耗地面物的调用前。`0x085A6246–0x085A632D` 以 NOTI `0x0027` 写四个 `u8` 槽位点数、胜者角色和槽位，广播给队伍。其正文是 `u16 ground + u16 picker + u8[4] scores + u16 recipient + u16 slot + u8 tail`。A21 多了 `+4` 分支字节，随后读八字节，且 A21 比对的接收者偏移为 `+13`。

**UpstreamStatic。** `ServerS4A21` `5ea893b` 的 `GetItemRequest.Parse` 只取前两字节，`DungeonCombatHandler.HandleGetItem` 在既有领取路径发成功 ACK 后转 `DropItemBuilder.BuildPickupItem`。构包器写八个零并将拾取者角色写入两个角色字段。第三方 `Research/third-party-s4a21-v3.3/decompiled` 的同名解析和拾取处理也只提供普通领取参照。

**ContentStatic。** dev `Script.pvf` SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`。`PvfProbe lst equipment/equipment.lst` 核对 170200 为 `pant_lt_2choro201.equ`、`[rarity] 5`，17699 为 `belt_17699.equ`、`[rarity] 0`。测试端及 A21 upstream 的 `dstr.dat` 均有中、日、英的 `0x539D` 掷点按钮及 `0x028D` 结果标题。标题资源的存在尚未证明本副本的显示链。dev PVF 也含 `ui/bluemarble/` 及 `ui/event/chn_marble_dice_2014/` 旧活动骰子资源，相关事件协议如 `NOTI 0x01B0` 和 `CMD 0x0277` 单独解释。

## 已有实现与后续接入边界

**CurrentImplementation。** [地面拾取领域服务](../../../Server/src/Dfo.Server.Application/World/GroundPickupDomainService.cs) 经现有容器接口授予物品。[地面领取存储](../../../Server/src/Dfo.Server.Application/World/DungeonRunStore.GroundDrop.cs) 按副本、房间版本和地面编号排他领取，并在写事务落定后消耗地面物。[拾取协议投影](../../../Server/src/Dfo.Server.Protocol/Game/GroundPickup/GameGetItemCommandHandler.Pickup.cs) 使用 `DungeonPickupChange.Picker` 同时表达命令发起者和入包角色，结合 `DungeonPartyRecipients` 复核当前受众。

后续接入时，副本继续拥有地面领取状态，领域事务分别记录发起人、入包角色和获奖结果。用同一领取与入包事务持久化装备，复用既有槽位、耐久和实例值映射。协议层按实际入包者投影，两端发帧次序及附带刷新由取证确定。涉及随机重试或失败时须根据裁定确定是否保留原结算，避免因并发请求、离队或写失败而重复发奖。

**#458 对照。** `46115b949` 的史诗归属路径先给胜者发送库存更新，随后用 [NOTI `0x011D`](../../../protocol/game/server-to-client/NOTI-0x011D.md#458-地面对象和胜者背包查询) 投影史诗结果窗。其多人点数播报使用通用公告 [NOTI `0x01F7` mode 2](../../../protocol/game/server-to-client/NOTI-0x01F7.md)，由服务端组好文字，发给本次参与者。`bd92d7a74` 把史诗裁决移到领域层并保留这条播报。通用系统行可用于隔离差分，原生 #439 点数消息仍待取证。

## 已执行的隔离验证

Release 定向测试共 48 通过，0 失败、0 跳过。Protocol 的 `FullyQualifiedName~.GroundPickup.` 46 项，覆盖当前单人、双人共享地面、重复领取、回滚重试、受众代次、任务物品和金币投影。Application 的 `FullyQualifiedName~DungeonPickupTransactionTests|FullyQualifiedName~Death_materializes_shared_loot` 2 项，覆盖领取提交回滚及离队后地面掉落边界。测试临时目录、日志和 TRX 位于本工作树 `artifacts/a21-439/`，无需服务监听。测试结果适用于现行拾取基线。

五份归档正文与双端原始记录逐字节比对通过，并核对了选择字节、地面编号、角色字段和目标槽。两份协议页的机器生成区逐字相同，本轮新增本地链接均可解析。全仓 `check-server-documentation-sync.py` 返回 786 条问题，包含注册映射无法解析等基线项。以主线原始 catalog 复跑的输出与本轮完全相同。

## 待实机验证

1. 沿用已取得的同款「确认」和「掷点」对照。优先取得能观察原生结算的样本。若采用隔离测试服做差分，先单独核 `NOTI 0x0027` 接收者和对应背包槽，再用独立样本改变中间字节观察两端显示。
2. 采集发起者胜和队友胜两例。记录地面编号、队伍槽、双方角色字段、点数、胜者入包槽、ACK 与通知顺序。测试后检查双方背包和回房可见性。
3. 加采一端满包、双方满包、队员离场及已知最高点相同的情况。记录是否有二次输入、失败 ACK 或结果、地面物能否再申请。原生规则无从取得时，将具体未决规则交给用户裁定，再开始依赖它的实现。
