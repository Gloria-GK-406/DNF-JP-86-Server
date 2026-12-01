# #458 组队史诗装备归属选择

## 范围与验收

[Issue #458](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/458) 开放，核对时无追加评论。分支 `task/a21-followup-458` 基线与 `origin/main` 一致，为 `d51f0f5b367f137ff3db275be73098bd74918fa8`。本轮在独立服务端工作树内取证、执行自动验证并本地提交。双客户端采样留待用户安排。

- 核对掉落来源、触发品级、队员资格与开窗至结算的原生线序。证据闭合后接入需求、放弃、超时、离队和满包。
- 同一地面物只能交付给锁定的胜者一次。两端显示、地面状态和胜者背包一致，重登复核物品实例。自动验证覆盖重复或迟到请求、并发、提交失败和房间重访。
- 保留普通拾取、[#439 共享拾取掷点](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/439)、史诗碎片图鉴和翻牌各自的语义。

## 取证结果与接入边界

本轮提交取证。A21 静态复核闭合了结果容器和槽位、客户端等待状态和拾取冲突提示。仍缺原生触发或归属交换的实帧，无法确定应在哪一笔地面事务接管。以下来源和状态需要双端验证。

| 项目 | 证据与未决边界 |
| --- | --- |
| 掉落与开窗 | **ClientStatic。** [NOTI `0x011C`](../../../protocol/game/server-to-client/NOTI-0x011C.md) 传模板号，接收后直接开窗。普通 GET_ITEM 回执有史诗分配占用提示。待采具体掉落来源、是否先拾取，以及给谁、何时发开窗。 |
| 选择与超时 | **ClientStatic。** [CMD `0x012C`](../../../protocol/game/client-to-server/0x012C.md) 需求为 0，放弃为 1，客户端超过 30 秒自动发 1。单队员对象开窗后自动发 0。待证服务端资格、回执时点、截止及同房多件物品与迟到选择的绑定。 |
| 成功与全放弃 | **ClientStatic。** [NOTI `0x011D`](../../../protocol/game/server-to-client/NOTI-0x011D.md) 用地面对象和队伍槽驱动结果，成功尾部查询胜者已有的容器及物品槽，失败清本地拾取标记。待证多需求胜者算法、出站顺序、实际库存投影和全放弃后原物能否再拾。 |
| 离队、断线与满包 | **Unknown。** 确认选择前后、胜者锁定前后分别会排除、取消、改判还是拒绝。失败文案和本地对象状态不能推导入包和地面物留存规则。 |

**抓包检索。** 检索仓内协议 trace 与 `ClientEvidence/traces` 共 49 份日志或 JSON 文本，以及 #145 双端拾取日志和 ServerS4A21 既有 `packet_log.txt`，未找到上述交换可归属原帧。检索十进制 type 与十六进制帧标签。#439 本地证据提交 `0b3a145e4` 的实帧覆盖本服勇者拾取和普通对照。史诗分配仍缺 WireCaptured 与 ClientVerified。

**ContentStatic。** 对照 ClientStore dev `content:0.3.3-dev.1`（PVF `A97132DD…CFCD2`）、release `content:0.3.2`（`E1F3A25C…C123F2`）与 A21 upstream（`8FA275A3…DEDFD7`），三份都有 `ui/epicrouting/dot.ani`，现用与上游 DSTR 均有中日文案。dev `etc/serverparameter.etc` 的档序列为普通、上级、稀有、神器、史诗、勇者、传说。装备模板 `114000088` 铁脊蛇矛和 `114010081` 方天画戟声明 `[rarity] 4`，勇者对照 `170200` 声明 `[rarity] 5`。模板档位用于判读，现场须再确认候选装备确实由该图产出。三份档案同时有 `ui/event/chn_marble_dice_2014/` 旧国服活动资源。友谊深渊另有 [活动配置及协议](../../../protocol/game/server-to-client/NOTI-0x049C.md)，这里的史诗窗口证据来自单独的资源及处理器。资源存在只证明它被打包。

**UpstreamStatic。** ServerS4A21 `5ea893b` 的 `PacketTypes.cs`、`PacketTypesA21.cs` 以及第三方 `third-party-s4a21-v3.3` 反编译保留三个枚举。检索对应名称与编号，拾取业务仍可见普通入包与通知路径，尚未定位专窗发送或选择注册。

**70Reference。** `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7`。以下地址为 ELF VA。

- `CParty::get_item` 的 `0x085A56C9–0x085A572E` 在拾取时检查稀有度 4 或 `IsRoutingItem`（模板字节 `+0xBD`）并进入 `StartRouting`。该函数校验发起者状态和队伍，拒绝重复开窗，保存物品和场景编号后向队伍发 NOTI `0x0119`，正文为模板号。此入口使「原生史诗落地后执行普通拾取」成为优先采样点。
- `0x0860AB2E` 接受未选择队员的 0/1，已选择时拒绝重复提交。`0x085BA1C0` 用 `_checkValidUser` 筛队伍槽再检查是否完成，`0x0860ABDE` 有独立服务端到时路径。`0x085BA294` 为不同模板属性准备候选列表，包含有效队员、选择状态及一条职业条件分支。70 的选择回执是 CMD `0x012D`，`0x082256BA` 可先同步进入结算，再在 `0x08225744` 向选择者发回执。
- `processRouting` 在 `0x0860AD7B–0x0860ADB7` 直接选唯一候选人。多候选时 `0x0860ADF7` 调 `get_rand_int(100)`，`0x0860AE02–0x0860AE25` 比较当前最高值并记胜者队伍槽。这个支路确实比较点数，之后的史诗结果正文写成功标记、胜者槽、地面对象号、容器和入包槽。普通共享掷点的 70 版 `NOTI 0x0027` 则写四个点数，见 `CParty::get_item` VA `0x085A6246–0x085A632D`。A21 史诗多需求的算法及是否另报点数待取证。
- `0x0860B069` 对选定角色尝试入包，返回 -1 则构造失败码 1。成功写物品容器与槽位，在 `0x0860B23A` 向胜者调用 `SendUpdateItem`，之后 `0x0860B25F` 向队伍发 NOTI `0x011A`。A21 有相符的成功字段消费，A21 触发条件、资格、服务端时限和线序仍待原生证据。

**CurrentImplementation。** [深渊组奖励](../../../Server/src/Dfo.Server.Application/World/HellRewardRuleService.cs) 独立抽取装备和碎片，再由 [副本状态](../../../Server/src/Dfo.Server.Application/World/DungeonRunStore.Model.cs) 在符合条件的组内死亡结算释放地面物。它提供深渊候选来源。现有 [地面拾取](../../../Server/src/Dfo.Server.Application/World/GroundPickupDomainService.cs) 经副本实例及房间版本认领，提交后 [按拾取者入包投影](../../../Server/src/Dfo.Server.Protocol/Game/GroundPickup/GameGetItemCommandHandler.Pickup.cs)。[翻牌](../../../Server/src/Dfo.Server.Application/World/CardFlipDomainService.cs) 有自己的结算。主线未注册本族。

证据闭合后，复用副本对地面物的所有权、既有物品容器与提交后投影。归属决定与本次地面实例绑定，同一事务锁定胜者并交付一次。以记录到的线序向双端投影。写入失败、候选退出或满包都应按采样确认的原生结果处理，提交失败须回滚且禁止重复发物。

## 隔离自动验证

- .NET SDK `10.0.302`。Protocol.Tests 筛选 GroundPickup、CardReward 和 MonsterDeath，223 项通过。Application.Tests 使用只读 dev PVF，筛选 GroundPickupFailureBoundaryTests、DungeonPickupTransactionTests、MonsterDropDomainServiceTests、CardRewardDomainServiceTests、PaidCardFlipCostTests、HellRewardSettlementTests 和 HellRewardRuleServiceTests，82 项通过。最终合计 305 通过、0 失败、0 跳过。覆盖现行普通及共享拾取、领取失败与事务回滚、深渊组奖励、翻牌与付费翻牌。
- 日志、临时 SQLite 与探针产物使用本工作树内被 Git 忽略的 `artifacts/a21-followup-458/`。服务端仓 `Document` 是实体目录，外层 `Document`、客户端及历史证据路径指向共享目录并且仅作读取。定向测试无需游戏服务监听。
- 登记内存镜像与 [b1 文件](../../../protocol/evidence.md#内存镜像与解包-exe--证据目录)（SHA-256 `E5A34BBFCF5F7DA99A71CBE6C4A7D10DD8ED700C68059F2C7DDAFA3F141C0EE8`）的五段客户端指令窗口字节一致，起点为 RVA `0x00D616E0`、`0x00D48DB0`、`0x00D06050`、`0x02068690`、`0x012FC991`。三份协议页机器区逐字一致，本轮文档的本地链接均可解析。全仓协议对账器返回 786 条基线问题，包括无法解析现行入站注册常量，改动前后输出一致。

## 待实机步骤

2026-12-01 已准备本机双 A21 [客户端行为测试服](user-test.md)，可重复测开窗、选择、超时、两端结果及资产对账。下面的步骤用于采原生服务的触发与分配依据。

1. 先在能产生原生史诗分配的 A21 环境备两位角色 A/B，记录地图、会话、队伍槽和双方背包起点。优先采已可达的深渊组掉落实物。从击杀前录制到拾取后，先短等观察落地时是否开窗，再由 A 拾取。记录掉落事件和来源、物品模板及品级、地面编号、`CMD 0x002B`、两端 `NOTI 0x011C` 的时点和 selector。以普通共享装备、勇者、史诗碎片与翻牌作为对照。隔离本服可提供对照掉落，原生正样本须来自已实现该分配的环境。
2. 取得 A 需求/B 放弃及反向两次成功，再采双方需求、双方放弃、单侧不操作。记录每端选择、ACK、库存帧、`0x011D` 与地面去留。失败后尝试拾取同一地面物，成功后对账赢家槽和双方重登库存。核对失败码、对象号和成功尾字段的实际线值。
3. 单独复现死队员或未进房、选择前/后离队或断线、单侧/双侧满包，以及同房连续两件史诗。观察开窗资格、谁仍能选择、是否改判、是否可再领和迟到选择归属。若只能做隔离服受控差分，记录其客户端消费结果，原生资格与结算规则待补独立原帧或明确裁定。
