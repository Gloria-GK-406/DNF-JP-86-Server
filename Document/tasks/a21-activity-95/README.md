# #95 钓鱼取证与验收

[Issue #95](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/95) 是 [#547](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/547) 的第 24 项，归属 M27。调查基线为远端 `main@6352d39b21a419f3f3a3a1788d1590beac0ec2b0`，工作树分支为 `task/a21-activity-95`。Issue 为 OPEN，无评论、子任务或显式前置依赖。调查确认了历史玩家流程和 A21 的相关协议分支。当前尚缺原生入口、扣料和实际结算样本，处置为取证受阻。

## 日服历史流程

2016 年 8 月 3 至 17 日的活动期间，玩家在暗黑城广场点击池塘，选饵后开始手动或自动钓鱼。每日 06:00 后首次登录的角色收到鱼饵箱，每账号一天一次。适正地下城掉落前三档鱼饵，金币可购四档鱼饵。鱼饵档位影响鱼获池，产出包含空罐、普通鱼、章鱼、蟹和金枪鱼。[日服 2016 官方公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7467)

手动需逐轮操作，缺饵或满包无法开始，关窗停止。手动钓到护符可加速五分钟，切角色、切频道或开始自动钓鱼会清除该效果。自动逐轮继续，缺饵、满包、再点自动或关窗时停止。鱼获可找乔安·费雷罗兑换，部分奖励有账号购买上限，期末关闭兑换。公告明确的是每日领饵与部分奖励限购。每日本身的抛竿次数、独立鱼种图鉴和多人同步规则仍待确认。[日服 2016 官方公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7467)

2015 年同名活动也有池塘、账号每日邮寄鱼饵箱、手动与自动钓鱼、鱼获兑换，可作为同地区的历史对照。鱼种分布、等级条件和奖励规则应按对应期次核定。[日服 2015 官方公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=6568)

## A21 客户端与现行 PVF

- **ClientStatic / Confirmed。** 小池塘发包已定位至 [CMD 0x01B2](../../../protocol/game/client-to-server/0x01B2.md)。定时结算发送鱼饵槽和手动／自动位。客户端成功回执消费一件并读取变长物品更新，失败走提示及窗口状态处理。自动确认回调和 [NOTI 0x03FD](../../../protocol/game/server-to-client/NOTI-0x03FD.md) 共同引用窗口 `0x1CB` 的护符状态。DSTR 日文表的 `0x11EE8` 自动确认与 `0x11CF5/0x11CF6` 护符计时证明这部分行为已有日文本地化。镜像、字符串表 SHA-256 和 RVA 见协议页。
- **ClientStatic / ContentStatic。** 鱼饵制作／领取提示属于另一个窗口 `0x352`，可由 [CMD 0x04B0](../../../protocol/game/client-to-server/0x04B0.md) 应答或 [NOTI 0x048A](../../../protocol/game/server-to-client/NOTI-0x048A.md) 更新。dev `event/chn_event/chn_fishing2nd.evt` 还定义了 `900/900/1800` 秒阶段时长及鱼饵奖励，简中 DSTR 有鱼饵完成提示，日文同号为空。2016 日服公告的账号日首登邮件与这条进度链分别取证。[日服 2016 官方公告](https://arad.nexon.co.jp/news/notice_view.aspx?no=7467)
- **ContentStatic。** dev PVF（`A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2`）和 upstream 客户端 PVF（`8FA275A3FC91B482D66A2DCD744ACF3D309BA95EADC23BBBB0C209E9C2DEDFD7`）含同一 `chn_fishing2nd.evt`，有鱼饵 490003446–449、关联池 490003475–478、特殊鱼 490003454 和 300 秒音乐盒加速。dev 的 490003451–454 对应青花鱼、黑鲷、鲨鱼、鲸鲨，前三档鱼饵的物品价格为 2000/5000/10000。日服公告列另一组鱼种与前三档价格 3000/7000/12000。目前不能用这些道具和奖池 ID 指定日服 2016 结算。
- **ContentStatic。** dev `npc/npc.lst` 中的 20205 为池塘候选（`[event fishing] 0`），20204 为商人候选（`[fishing info] 0`、商店 101215）。二者均带 `[open visible event] 2155`。商店脚本的 NPC 是 20204。乔安是 146，常规商店 71，在本次读到的货单上没有该组鱼获。暗黑城 2 号城镇的活动区域 2 与 NPC 广场区域 4 有 17 级通行门槛。所查地图中 `Underfoot_Event.map` 的 20204/20205 数字命中属于 `[day specific attacked monster info]`，不能据此当作同 ID 的 NPC 放置。没有查到 2155 已在现服给玩家开放的证据。
- **ContentStatic / CurrentImplementation。** [#340 的 PVF 修订](../pvf-package-content-340/README.md#第-12-类过期奖励6-个物品去掉到期时间)去除了 490003449、490003451–454 原 2016-12-15 的道具期限。这次修订涉及物品自身。490003450 是鱼饵礼包，顶层 `[need material]` 记录兑换成本，包内产物另由 `[booster info]` 指定。
- **WireCaptured / ClientVerified。** 在协议页、同目录样本、`ClientEvidence/index.md` 和 `traces/` 查找钓鱼主题及四条现行候选身份，未找到能对应玩家钓鱼动作的完整样本。从归档缺失无法判定运行时从未发送。尤其 `0x03FD` 要验帧族，CMD 属婚房。

## 70 服务端与上游参照

| 来源 | 可复核结果 | 版本边界 |
| --- | --- | --- |
| **70Reference / Confirmed**。 `Research/1995chen-dnf/other/等级补丁/70/df_game_r`，SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7` | `llvm-nm -C` 和 `llvm-objdump -d -C` 核对。 `DisPatcher_Fish::dispatch_sig@0x081EDDF6` 只接受用户状态 4，直接调用 `GameWorld::fishing@0x086C7AF8`。该函数校验村庄与区域，调用 `Area::take_fish@0x086C21E2`。区域类型 2 才使用加权表按 100000 刻度取鱼，结果通过库存插入函数写入。响应为 70 CMD `0x0027`，`0x086C7E6F` 发 NOTI `0x0019` 向区域广播角色与鱼种。 | 这条调用链无鱼饵槽、手动／自动位和活动签到进度。A21 的 CMD `0x0027` 已用于怪物死亡，[NOTI 0x0019](../../../protocol/game/server-to-client/NOTI-0x0019.md) 为空处理器。使用 70 二进制的准入、结算与广播作历史对照。 |
| **70Reference / ContentStatic**。台服 2013-07-04 PVF，SHA-256 `7D136C6AB1D2EF67A02662C5265B9453A9EFA7EC2227F20BAF5BC93E21CC2FCF` | 用该档案配套的 `read_legacy_pvf.py … files fishing` 查询 321277 个文件的路径，未找到对应命名。 | 路径检索不能排除通用区域脚本持有旧玩法配置。未定位与日服 2016 匹配的池塘、鱼饵或商店。 |
| **上游参照**。 `ServerS4A21@5ea893b6056426d3e0167963d229a2a7efb7376c` | 搜查 `Server/DfoServer` 的 `fishing`、`USE_CHESTNUT_STONE_ITEM`、`0x01B2/0x03FD/0x048A/0x04B0`，仅在 `Network/Core/PacketTypesA21.cs` 与 `PacketTypes.cs` 枚举中找到相关身份及同号其他族。旧单体 `E:/Project/86JP/Server` 的钓鱼名称也只命中枚举。 | 枚举提供命名线索。上游未找到可移植的池塘交互、鱼饵扣除、奖池或持久化处理。 |

## 主线覆盖与实现边界

**CurrentImplementation**。主线已合入 [#553 托管活动框架](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/553)，可复用开放判定、期次、GM 排期和已确认的客户端投影锚点。通用 NPC 商店 [CMD 0x0015](../../../protocol/game/client-to-server/0x0015.md) 已具备材料消费和限购，鱼饵礼包可沿用既有开包规则。钓鱼相关注册、活动权威状态、来源投放、库存结算和兑换开放条件在主线均未查到。静态分类提交 `dff37e5dd` 已在主线。核对本地及远端分支和 PR 搜索，未发现独立钓鱼实现候选；#372 的相关记录是共用历史道具协议的取证入口。

**建议的接线边界**。取得原生入口和对应日服内容后，在活动领域用自注册托管活动提供唯一开放期权威。钓鱼领域拥有参加资格、尝试状态、状态清理与奖池规则，内容层提供对应期次的道具和兑换配置。协议切片通过已选角色会话进入玩法执行器。鱼饵消耗、产物入包和防重复结算要在同一工作单元完成，再投影结果和背包更新。若单次邮件采用历史规则，应按活动期次、账号及以当地 06:00 切日的业务日持久去重。关闭、断线后半轮如何处理以及增益实际恢复语义，待采样确定。可复用现有 [托管活动](../../ManagedEvents.md)、[玩法执行与事务](../../GameplayExecution.md)、[物品与容器](../../ItemContainers.md) 和商店能力。

现有证据足以更新协议和取证路径。由于当前档案的候选道具、兑换对象与历史日服规则不一致，未给钓鱼新增活动开关、生产处理器、库存写入或合成奖池。#95 的端到端验收仍依赖下列取证。

## 用户接手步骤

1. 用户安排实机时，选用 ClientStore 登记的 A21 `trace` 客户端，连接用户批准的隔离测试端点。记下 EXE、PVF、Host 提交及活动配置。使用 17 级及以上的专用角色和隔离测试账号。首选可证已开启活动的同版本合法环境。若只有当前 dev，先查暗黑城活动区和 NPC 广场，记录实际池塘及乔安商店可见性。池塘不可用时，登记区域、入口状态和世界进入投影，先定位原生可见事件与日服 PVF，再进入后续步骤。
2. 实际点击池塘，记录首开是否发帧及鱼饵选择的道具与槽位。用一份饵做手动成功、手动未命中各一轮，再固定一种饵做自动两轮。保存带帧族的发送与接收记录，核对 CMD `0x01B2` 的发送时点、结果码、库存差值与奖励条目。护符出现时补录 NOTI `0x03FD`、时钟和实际增益变化。
3. 逐项验证无饵、背包满、窗口关闭、停止自动、切角色、切频道、抛竿中断线、应答后断线。对照重登前后的鱼饵与鱼获，查同一尝试是否重复扣料或发奖。若入口显示同区他人动画或结果，用第二个观察角色采样同步和离场。
4. 走真实来源验证日首登领饵，切同账号角色核查去重，安排跨过日切或使用隔离时间夹具。补查适正图掉落与购饵。持有鱼获后走 NPC 兑换，验证材料不足、满包、账号限购与活动结束拒绝。观察是否存在独立图鉴和每日钓获次数限制。遇到窗口 `0x352` 再独立记录 `0x048A`、`0x04B0` 与实际领饵，不以此替代池塘操作。

## 本轮本地验证

- `PvfProbe` 构建通过，0 警告、0 错误。dev、upstream 两套 PVF 均通过只读文件表和钓鱼脚本抽查。A21 登记 RVA 镜像复核了小池塘构包、回执、两种活动窗口及旧通知裸返回。70 二进制和配套台服 PVF 均使用只读工具。
- 使用 dev PVF 跑 Application 的 `NpcShop|PackageOpeningTests` 筛选，79 项通过。Infrastructure 的 `PvfNpcShopDefinitionSourceTests|PvfPackageOpeningParseTests` 在 dev 下 16 通过、1 失败。失败是赛丽亚商店 15 的测试硬编码商品 490003532，当前 dev `itemshop/(r)equipmentshop7.shp` 的实际货单不含该项。上游客户端 PVF 含该项，相同筛选 17 项通过。[既有基线记录](../consumable-actions-371/investigation.md)
- 新增相对链接及标题锚点检查通过。`check-server-documentation-sync.py` 的全量对账在工作树和基线 catalog 上均报相同的 833 项，完整输出相同。检查器扫描 Protocol 源码，未解析出 Data 中的 `ClientMessageType`，此处保留基线结果。
- 自动化覆盖通用容器和商店能力。无钓鱼实现测试、客户端实测或玩家数据库操作。
