# 协议清单

## 2017 新年礼盒商城显隐（2026-12-12）

**ClientStatic**。商品尾字段 100 要求 [NOTI 0x006C](game/server-to-client/NOTI-0x006C.md) 活动表含 132。独立的 [NOTI 0x0044](game/server-to-client/NOTI-0x0044.md) 购买组历史检查 70151–70153。**ClientVerified（显隐）**。选角下发无详情 132 后三款均显示，移除并回选后同页均消失。保持 132，选角模拟历史 70153 时仅感恩礼盒隐藏，回选发送空历史后三款恢复。未验在线刷新与实购，仍拒购。[商城列复核](patterns/data/probes/a21-cerashop-columns-20261113.md)

## 消耗疲劳累计领奖（#523，首版候选）

**ClientStatic**。底部图标检查活动身份 `156`，点击打开窗口 `0xE4`；确认回调发送空体，成功回执刷新活动窗，进度通知读取 `u32 + u8`。**ClientVerified**。隔离服 1123 确认未达标可开窗、待领取时图标显示感叹号、领取后图标消失，数据库核对一封奖励邮件及已取出附件。原服线序待采。[任务证据与验收](../Document/tasks/a21-activity-523/README.md)

| 族 | Type | 服务端注册 | 协议页 |
| --- | --- | --- | --- |
| `0x01` | `0x0281` | `ClaimFatigueRewardDecoder` | [领取请求](game/client-to-server/0x0281.md) |
| `0x01` CMD | `0x0281` | `ClaimFatigueRewardResponse` | [领取应答](game/client-to-server/0x0281.md#a21-原生领取请求与应答) |
| `0x00` NOTI | `0x0239` | `FatigueRewardProgressMessage` | [进度和领取状态](game/server-to-client/NOTI-0x0239.md#a21-累计进度与领取状态) |
| `0x00` NOTI | `0x006C` | `EventInformationMessage` | [底部图标身份](game/server-to-client/NOTI-0x006C.md#疲劳累计领奖-hud523) |

## 2026-12-04 抓娃娃（#93，候选待实机）

**ClientStatic**。A21 [CMD `0x01E6`](game/client-to-server/0x01E6.md#a21-开局与应答) 从背包定位抓取材料，成功应答读取六个展示条目值。[CMD `0x01E7`](game/client-to-server/0x01E7.md#a21-抓取结果) 接收结果后推进窗口状态。**WireCaptured（入场）**。[NOTI `0x01A8`](game/server-to-client/NOTI-0x01A8.md#a21-娃娃机兑换材料档位) 有 1 字节、值 0 的 A21 样本。**CurrentImplementation（候选）**。开局和抓取分别接入 `CraneStartDecoder`／`CraneStartEncoder` 与 `CranePickupDecoder`／`CranePickupEncoder`。启用后按槽位扣币、匹配当局奖池、以邮件发放命中奖品，兑换档位与商店报价共用。原生动画、兑换界面和邮件提示待实机。 [流程、三方证据与验收](../Document/tasks/a21-activity-93/evidence-and-acceptance.md)

## A21 拼块放置与翻牌配对（#516）

**CurrentImplementation（候选）**。活动 `2200` 在启用期发布活动条目与 [NOTI 0x0420](game/server-to-client/NOTI-0x0420.md#516-翻牌配对盘面)，游戏日切换向在线玩家刷新盘面，按 [CMD 0x0436](game/client-to-server/0x0436.md#516-翻牌选择) 结算配对，按 [CMD 0x0437](game/client-to-server/0x0437.md#516-配对奖励按钮) 扣点和寄信。隔离宿主通过，用户已打开 A21 窗口，翻牌效果及邮件待实机。**ClientStatic**。活动 `229` 的物品窗口对应 [CMD 0x02EE](game/client-to-server/0x02EE.md#516-拼块放置入口与提交) 和 [NOTI 0x02C1](game/server-to-client/NOTI-0x02C1.md#516-拼块板序与进度)，未接入。[NOTI 0x0393](game/server-to-client/NOTI-0x0393.md#516-独立拼图状态候选) 归属待定。 [候选规则与取证](../Document/tasks/a21-activity-516/README.md)

## 限时特卖（#540，本地候选）

**ClientStatic / ContentStatic。** A21 [CMD 0x049A](game/client-to-server/0x049A.md#540-限时特卖) 操作 `1` 查询、`2` 购买。活动日历 [NOTI 0x006C](game/server-to-client/NOTI-0x006C.md#限时特卖-540) 的 `hot deal event window/0/0` 链接打开交易页，购买按钮检查活动身份 `2290`。[NOTI 0x0474](game/server-to-client/NOTI-0x0474.md#540-限时特卖) 播放活动浮条。**CurrentImplementation / ClientVerified（原生购买）。** 交易只经原生面板、只收特惠之心。1123 已确认原生购买成功，隔离库确认扣除材料及礼盒入邮箱。公告和应答均已修正为商品 ID 和数量，修正后的客户端图标待回看。[规则和接线](../Document/tasks/a21-activity-540/README.md)

活动启停后用 [NOTI 0x027F](game/server-to-client/NOTI-0x027F.md) 更新暗黑城广场的特惠专员。TCP 验证撤下、显示及再次撤下。用户实机确认点击专员能打开普通商店。可选原生交易页已接入相同购买事务，隔离 TCP 回归日历链接、浮条通知、查询、扣心与邮件领取。

## 2026-12-04 凤凰武器活动（#542，本地候选）

**ClientStatic / ContentStatic**。窗口 `0x1DC/0x1DD`、[状态 `NOTI 0x040E`](game/server-to-client/NOTI-0x040E.md#2026-12-04-凤凰武器窗口)、[领奖 `CMD 0x0421`](game/client-to-server/0x0421.md#2026-12-04-凤凰武器活动) 到 [兑换 `CMD 0x0425`](game/client-to-server/0x0425.md#2026-12-04-凤凰武器活动) 与国服主题 EVT 有对应静态入口。**CurrentImplementation / ClientVerified**。2015 面板由 `NOTI 0x045F` 投影角色和进度，原生 NPC 发起武器兑换。1123 已确认面板显示及终极镇魂礼盒兑换。邮件、装备更新和 `0x00A0` 开盒复用既有能力。[规则及实机记录](../Document/tasks/a21-activity-542/README.md)

## 2026-12-04 成长装备专题活动（#536，本地候选）

**ClientStatic / CurrentImplementation / ClientVerified（永久优先路径）。** 开放时用 `0x006C` 登记活动 2105，通过专用动作及邮件领取自选礼盒和两张券。A21 实机确认期限短剑先永久化，再强化到 +11。隔离库读回核对同 UID、永久模板和两券消耗。[规则和实机记录](../Document/tasks/a21-activity-536/README.md)

| 族 | Type | 候选注册 | 协议记录 |
| --- | --- | --- | --- |
| `0x01` CMD | `0x03E1` | `GrowthEquipmentDecoder` / `GrowthEquipmentAcknowledgement` | [领取自选礼盒、邮件兑换两张券](game/client-to-server/0x03E1.md) |
| `0x00` NOTI | `0x03E3` | `GrowthEquipmentStateMessage` | [专用状态](game/server-to-client/NOTI-0x03E3.md) |

## 幸运气球（#514，待实机）

**ClientStatic / CurrentImplementation（本地首版）。** 活动 2356 用 [NOTI 0x006C 日历附加参数](game/server-to-client/NOTI-0x006C.md#幸运气球-2356-附加参数) 初始化，
以 [NOTI 0x049D](game/server-to-client/NOTI-0x049D.md#2356-幸运气球盘面) 同步盘面和余额，
用 [CMD 0x04D9](game/client-to-server/0x04D9.md#幸运气球盘操作514) 投镖和重置。
服务端不发送 [NOTI 0x04B0](game/server-to-client/NOTI-0x04B0.md#幸运气球颜色余额514)，该帧只保留客户端开窗路径的静态与实机证据。
[规则与验收](../Document/tasks/a21-activity-514/README.md)

## 巨型南瓜（#520，待 A21 实机）

**ClientStatic / CurrentImplementation（候选）**。[CMD `0x0498`](game/client-to-server/0x0498.md#巨型南瓜首版) 查询血量，[CMD `0x0499`](game/client-to-server/0x0499.md#巨型南瓜首版) 扣斧并击打。两种成功响应共享 A21 窗口 `0x351`，按各自的三段 32 位值更新窗口。候选开放条件、原生入口及实机步骤见 [任务记录](../Document/tasks/a21-activity-520/README.md)。

## 圆桌骑士（#512，首版 A21 路径已实测）

当前候选使用现有城镇移动及选图链。顺序查询 [CMD 0x035D](game/client-to-server/0x035D.md)
与进度 [NOTI 0x025B](game/server-to-client/NOTI-0x025B.md) 已接线，配额沿用
[NOTI 0x0227](game/server-to-client/NOTI-0x0227.md)。A21 实测覆盖配套 PVF 的 [NOTI 0x027F](game/server-to-client/NOTI-0x027F.md) 入口梅林、引导传送、公会竞技场单人通关与兰斯洛特召集。在线活动变更同步 [NOTI 0x0015](game/server-to-client/NOTI-0x0015.md) 可接任务列表，已通过 TCP 回归。[实机与自动验证](../Document/tasks/a21-activity-512/README.md)

## 赫拉斯 5×5 候选（#160）

[CMD 0408](game/client-to-server/0x0408.md#160-赫拉斯-5×5-候选接线) 接入候选机关。客户端静态支持空请求和四字节成功体。服务端绑定本局当前已加载房间，后续普通移图消费目标并发送 START_MAP。候选地图、增益、回归和实机步骤见 [任务记录](../Document/tasks/a21-activity-160/README.md)。
## 哥特萝莉派对候选（#524）

CurrentImplementation。DGN 3706 复用 [033F](game/server-to-client/NOTI-0x033F.md) 的活动选图投影和 [0227](game/server-to-client/NOTI-0x0227.md) 的单副本剩余次数。黑猫显隐复用 [027F](game/server-to-client/NOTI-0x027F.md)。现有城镇、选图、移图、击杀、结算、邮件及商店命令串联六房和兑换。原活动专用通知体、客户端演出与入口待 A21 实机确认，见[候选规则及演练](../Document/tasks/a21-activity-524/README.md)。

## 2026-12-04 万圣节特快列车（#529，待 A21 实机）

[CMD `0x04EB`](game/client-to-server/0x04EB.md#列车结算529) 记录 A21 列车结算的两个尾字段和原生入口。候选服接通定向 DGN 4131、限时成绩及单局邮件。隔离宿主覆盖扣票、回城、领取和原有商店兑换。[候选规则与演练](../Document/tasks/a21-activity-529/README.md)

| Command | Type | 当前代码入口 | 证据边界 | 文档 |
|---:|---:|---|---|---|
| `0x01` | `0x04EB` | `HalloweenTrainResultDecoder` | CurrentImplementation，列车成绩请求 | [0x04EB](game/client-to-server/0x04EB.md) |
| `0x01` CMD | `0x04EB` | `HalloweenTrainResultAck` | CurrentImplementation，列车结算响应 | [0x04EB](game/client-to-server/0x04EB.md) |

## #507 地产活动

**暂缓，保留证据。** A21 实机点击豪夫人「进入」捕获空正文 [CMD 0x02C5](game/client-to-server/0x02C5.md)。客户端静态路径由 [NOTI 0x0297](game/server-to-client/NOTI-0x0297.md) 发起普通选图与确认，地图由 DGN 95 提供。[NOTI 0x029D](game/server-to-client/NOTI-0x029D.md) 更新地产成员积分字段。原版包含独立的占地、积分、道具和结算规则。[玩法和证据边界](../Document/tasks/a21-activity-507/README.md)

## 三国活动副本（#506，本地首版）

**ClientStatic / ContentStatic / CurrentImplementation。** 三国组 `108` 使用 [CMD 0x035D](game/client-to-server/0x035D.md#三国活动副本506) 和 [NOTI 0x025B](game/server-to-client/NOTI-0x025B.md#三国活动副本506) 同步分线进度，四图剩余次数采用 [NOTI 0x0227](game/server-to-client/NOTI-0x0227.md#三国活动副本506)。赛丽亚房诸葛亮使用候选 PVF 静态点位，由 [NOTI 0x006C](game/server-to-client/NOTI-0x006C.md#三国诸葛亮显隐506) 投影专用活动键 `4115`。NPC 在线显隐与选图 UI 待实机。[首版说明与实机步骤](../Document/tasks/a21-activity-506/README.md)

| 族 | Type | 当前实现 | 协议页 |
| --- | --- | --- | --- |
| `0x01` | `0x035D` | `SequentialDungeonInfoDecoder` | [三国查询](game/client-to-server/0x035D.md) |
| `0x00` NOTI | `0x025B` | `SequentialDungeonInfoMessage` | [三国进度](game/server-to-client/NOTI-0x025B.md) |

## A21 三国英豪卡牌活动（#528，首版待实机）

**ClientStatic / ContentStatic / CurrentImplementation（候选）**。活动 2311 开对局，2312 开合成。出厂关闭，开放时沿 [NOTI 0x027F](game/server-to-client/NOTI-0x027F.md#三国英豪入口的动态-npc-参照) 投影 NPC 20137。[CMD 0x04BC](game/client-to-server/0x04BC.md#a21-三国英豪对局与领奖) 处理对局和领取，[CMD 0x04BD](game/client-to-server/0x04BD.md#a21-三国英豪专用合成) 处理两素材合成，[NOTI 0x0499](game/server-to-client/NOTI-0x0499.md#a21-三国英豪奖励状态) 传送账号计数。服务端隔离 TCP 已核对对局、库存扣发、邮件及重放边界。A21 菜单显示、奖励窗和效果待实机。[首版规则与验证](../Document/tasks/a21-activity-528/README.md)

## 勇士酷跑 DGN6001（#504，首版候选）

**ClientStatic / ContentStatic**。`runninggameevent.evt` 绑定 DGN6001。[CMD `0x04B4`](game/client-to-server/0x04B4.md#504-勇士酷跑结果上报) 三个分支均为 13 字节，结果路径随后发送通用 `0x002A`。**CurrentImplementation**。同一个 GM 活动投影[川师兄显隐](game/server-to-client/NOTI-0x027F.md#勇士酷跑川师兄504)、[原生事件 270](game/server-to-client/NOTI-0x006C.md#勇士酷跑原生入场504)及[账号余次](game/server-to-client/NOTI-0x049A.md#504-勇士酷跑余次候选)。隔离 TCP 覆盖定向选图、赛道、单次入包、满包转邮件、兑换及账号日限。[实机步骤](../Document/tasks/a21-activity-504/README.md)

## 猜数小游戏（#541，隔离候选）

**ClientStatic / CurrentImplementation（候选）。** 活动身份 `2359` 对应窗口 `0x381`。应用可选用 [NOTI 0x027F](game/server-to-client/NOTI-0x027F.md#猜数小游戏金刚-go541) 控制暗黑城活动广场的金刚 GO 显隐。账号用 [CMD 0x0204 动作 150](game/client-to-server/0x0204.md#a21-猜数道具活动门槛541) 入账数字，用 [CMD 0x04D5](game/client-to-server/0x04D5.md#a21-猜数请求与结果541) 提交或领取，[NOTI 0x049D](game/server-to-client/NOTI-0x049D.md#a21-猜数窗口的状态投影541) 投影余额和进度。**ClientVerified（入口）。** 用户从底部活动入口打开「决战人工智能」原生窗口。实际用道具、提交和领奖的双向帧待采。[候选与验收路径](../Document/tasks/a21-activity-541/evidence-and-acceptance.md)

| Command | Type | 当前代码入口 | 验证 | 文档 |
|---|---|---|---|---|
| `0x01` | `0x04D5` | `GuessNumberDecoder` / `GameGuessNumberCommandHandler` | 隔离 TCP | [提交与领奖](game/client-to-server/0x04D5.md) |
| `0x01` CMD | `0x04D5` | `GuessNumberReply` | 隔离 TCP | [回执](game/client-to-server/0x04D5.md) |
| `0x00` NOTI | `0x049D` | `GuessNumberStateMessage` | 隔离 TCP | [状态](game/server-to-client/NOTI-0x049D.md) |
## 赛丽亚特殊委托（#537，日服启用待证）

**ClientStatic / ContentStatic / CurrentImplementation**。A21 [NOTI 0x0139](game/server-to-client/NOTI-0x0139.md) 以剩余秒数和已通关次数打开委托说明。[CMD 0x016C](game/client-to-server/0x016C.md) 在城镇更新时报告到期或期限内达标并消费同号结果。[NOTI 0x0114](game/server-to-client/NOTI-0x0114.md) 单独提示答谢礼。普通频道选角入场进行每日账号抽签，中签后由普通副本有效结算推进进度。初始礼和完成礼分别由邮件投递。活动初始停用。**ClientVerified** 覆盖初版入口、三次有效结算和完成礼领取，双向完成检查帧和到期弹窗待采样。[规则与演练](../Document/tasks/a21-activity-537/evidence-and-acceptance.md)

## 适正地下城通关条件活动（#530）

**ClientStatic**。原生条件窗口 `0xD5` 使用类型 `6`、[CMD `0x0103`](game/client-to-server/0x0103.md) 逐档领奖和 [NOTI `0x00EA`](game/server-to-client/NOTI-0x00EA.md) 同步达成及已领档位。另有 [计数 `0x010C`](game/server-to-client/NOTI-0x010C.md)、[动态排除 `0x0274`](game/server-to-client/NOTI-0x0274.md)、[活动信息 `0x02CD`](game/server-to-client/NOTI-0x02CD.md)、[信号 `0x0310`](game/server-to-client/NOTI-0x0310.md)。[原生证据](../Document/tasks/a21-activity-530/evidence-and-acceptance.md)

**CurrentImplementation（本地候选）**。使用活动日历 [NOTI `0x006C`](game/server-to-client/NOTI-0x006C.md)、邮箱提醒 [NOTI `0x0063`](game/server-to-client/NOTI-0x0063.md) 以及现有 [开邮箱 CMD `0x0060`](game/client-to-server/0x0060.md) 和 [取件 CMD `0x005F`](game/client-to-server/0x005F.md) 提供发奖和实际领取。原生条件活动专用协议待实机补证。 [首版规则与实机步骤](../Document/tasks/a21-activity-530/README.md)

## #509 分段热时与活动 Buff（候选待实机）

**ClientStatic / CurrentImplementation / ClientVerified。** A21 原生阶段提示和角色着色读取 `0x0024 +8` 更新的角色状态，`0x006C` 身份 `15` 开启热时模式。配套 PVF 与期次规则匹配时可启用原生显示。隔离实机确认第五段提示和 Buff 可见，超限后 Buff 消失。当前配套 PVF 的着色字段为零。[协议记录](patterns/a21-hot-time.md) · [三方证据与验收](../Document/tasks/a21-activity-509/README.md)

## 2026-12-01 商城赠礼与活动单件购买（#456，赠礼成功路径 A21 实机通过）

**WireCaptured / ClientVerified（限定）**。已记录 A21 [CMD 0x0088 收件人查询](game/client-to-server/0x0088.md#2026-12-01-原生收件人查询实帧)。普通 `0x0040` 两笔付款和账号限购已对账。用户确认 [0x0040 赠礼](game/client-to-server/0x0040.md#456-赠礼购物车clientstatic) 成功，`635020` 扣款 2,640 点券，收件人从邮箱领取永久装扮。**CurrentImplementation** 固定回已收数 `0`，服务端不实施月度额度。**ClientStatic** 已复核 [CMD 0x00FC 活动商品分流](game/client-to-server/0x00FC.md#456-限量活动商品的购买分流)，现行活动货单和赠礼双向原始帧待取证。[实机记录](../Document/tasks/a21-issue-456/user-test.md)

## #374 消耗品普通使用与城镇 NPC 变装

**CurrentImplementation / ClientVerified（7434 初版、7457 与 490003400 通用版、6001 投掷、2600047 召唤）**。`CMD 0x002C` 拒绝没有可执行效果的普通消耗品，保留已审客户端效果及专用服务端结算。通用城镇 COS 从 PVF 取 NPC、怪物或宠物模型及持续时间，客户端处理冷却和触发解除。`NOTI 0x0002` subtype 0 同步公开外观，`CMD 0x00D4` 清理服务端状态。通用版经用户验收，记录了哥布林和多尼尔各扣一件及双端同步，原生解除上行待采集。[使用](game/client-to-server/0x002C.md#374-普通使用与城镇风振变装) · [公开外观](game/server-to-client/NOTI-0x0002.md#a21-城镇-npc-变装) · [解除](game/client-to-server/0x00D4.md#a21-城镇变装解除) · [实机记录](../Document/tasks/consumable-use-374/user-test.md)

## 2026-12-01 街决斗（#451，双端对局已实测）

**ClientStatic / ClientVerified / CurrentImplementation（隔离候选）。** A21 实机已触发 [CMD `0x000A` type 4](game/client-to-server/0x000A.md#街决斗邀请451)，基线无下行。候选开关启用时接入 [NOTI `0x01BC`](game/server-to-client/NOTI-0x01BC.md)、[NOTI `0x01BD`](game/server-to-client/NOTI-0x01BD.md) 和 [CMD `0x000B` type 4](game/client-to-server/0x000B.md#街决斗应答451)。用户确认 B 能应答，换区后关窗且回同区后可以重邀。双端独立房的开战、阵亡、回城与胜负提示已实测。第三端在城镇确认战旗两侧站位和旁观血条正常。参战场景无旁观者残影，两人回城后立即可见。换区补发和删旗的客户端画面待确认。[证据和实机步骤](patterns/street-assault.md)

双端对局候选由独立开关启用，覆盖加载、开战、阵亡和回城。下表为服务端注册，实机状态见[双端对局候选](patterns/street-assault.md#双端对局候选)。

| 族 | Type | 候选消息 | 协议记录 |
| --- | --- | --- | --- |
| `0x01` | `0x0091` | `StreetAssaultLoadDecoder` | [加载](game/client-to-server/0x0091.md) |
| `0x01` | `0x0093` | `StreetAssaultDeathDecoder` | [阵亡](game/client-to-server/0x0093.md) |
| `0x01` | `0x0095` | `StreetAssaultHealthDecoder` | [旁观血量候选](game/client-to-server/0x0095.md) |
| `0x01` | `0x00A7` | `StreetAssaultLeaveDecoder` | [离开](game/client-to-server/0x00A7.md) |
| `0x01` | `0x00F4` | `StreetAssaultReturnedDecoder` | [回载](game/client-to-server/0x00F4.md) |
| `0x00` NOTI | `0x0080` | `StreetAssaultOpened` | [入房](game/server-to-client/NOTI-0x0080.md) |
| `0x00` NOTI | `0x0081` | `StreetAssaultLoaded` | [就绪](game/server-to-client/NOTI-0x0081.md) |
| `0x00` NOTI | `0x0082` | `StreetAssaultStarted` | [开战](game/server-to-client/NOTI-0x0082.md) |
| `0x00` NOTI | `0x0083` | `StreetAssaultFallen` | [阵亡](game/server-to-client/NOTI-0x0083.md) |
| `0x00` NOTI | `0x0084` | `StreetAssaultEnded` | [结束](game/server-to-client/NOTI-0x0084.md) |
| `0x00` NOTI | `0x0086` | `StreetAssaultTownFlag` | [城镇战旗候选](game/server-to-client/NOTI-0x0086.md#城镇战旗候选) |
| `0x00` NOTI | `0x0088` | `StreetAssaultTownHealth` | [旁观血条候选](game/server-to-client/NOTI-0x0088.md#旁观血条候选) |
| `0x00` NOTI | `0x0089` | `StreetAssaultClosed` | [关房](game/server-to-client/NOTI-0x0089.md) |

## 2026-12-01 选角拖拽换位（#27，普通路径 A21 实机通过）

[CMD 0x0127](game/client-to-server/0x0127.md) 按 A21 名单位置交换两个角色的持久槽位。用户确认同页、跨页、换位后选角及重登顺序，拖到空位无可见反应。空位操作的原始帧和替代布局仍待取证。[验收记录](../Document/tasks/a21-character-slot-27/user-test.md)

| Command | Type | 当前代码入口 | 验证 | 文档 |
|---:|---:|---|---|---|
| `0x01` | `0x0127` | `ChangeCharacterSlotDecoder` / `GameChangeCharacterSlotCommandHandler` | 隔离 TCP，普通路径实机通过 | [0x0127](game/client-to-server/0x0127.md) |
| `0x01` CMD | `0x0127` | `ChangeCharacterSlotResponse` | 隔离 TCP 已核对回执 | [0x0127](game/client-to-server/0x0127.md) |

## 2026-11-28 角色更名卡与选角改名（#405，成功路径 A21 实机通过）

**CurrentImplementation / ClientVerified。** [CMD 0x01FE](game/client-to-server/0x01FE.md) 确认后同事务扣普通卡并登记待更名权益。刷新扣费位置后复用服务端 [CMD 0x0007](game/client-to-server/0x0007.md) 回选批次。[NOTI 0x0002](game/server-to-client/NOTI-0x0002.md#2026-11-28-选角更名标志) 为有效权益写 `01 01`。[CMD 0x0087](game/client-to-server/0x0087.md) 同事务写新名并结清权益。A21 用户确认普通卡自动回选、正确文案、改名后少一张卡，也确认[商城卡购买](game/client-to-server/0x0040.md)、改名与再次购卡间隔提示。商城购买后的自动回选和边界场景待实机。[实机记录](../Document/tasks/a21-issue-405/user-test.md)

## A21 Game 未接协议审计

[逐号分类与 GitHub 功能任务](../Document/tasks/a21-protocol-backlog/README.md) 按方向、族与类型保留本轮初筛的 1,437 个身份。来源包含 ClientStatic、原有线证、同版参照与主线源码对账。本文的注册覆盖与各实际玩家操作的进度分别判读。

**#97 大富翁／骰子（CurrentImplementation / ClientVerified 开窗及投骰）**。个人棋盘发布活动日历条目，通过 [NOTI 0x006C](game/server-to-client/NOTI-0x006C.md#骰子棋盘97) 的客户端身份 145 初始化骰子模块。骰子图标打开 A21 窗口 `0x59`，接通 [查询](game/client-to-server/0x0276.md#a21-查询请求与成功应答)、[投骰](game/client-to-server/0x0277.md#a21-投骰成功应答) 和 [额外机会退出](game/client-to-server/0x0282.md)。窗口加载现有多尼尔主题 PVF，服务端维护 28 格候选规则及邮件交付。[候选规则、三方证据与实机步骤](../Document/tasks/a21-activity-97/README.md)

初始待取证队列的 392 个身份已逐条完成静态复核。各项复核结论及剩余证据见[待取证条目静态复核](../Document/tasks/a21-protocol-backlog/README.md#待取证条目静态复核)。

本轮对账补齐攻坚的四个动态 CMD 应答，校正了普通组队副本重入、称号变更、装备租赁和收集箱的部分旧号语义。每项分类和适用边界可在[对应批次](../Document/tasks/a21-protocol-backlog/README.md#批次索引)中查到。 [待办功能](../Document/tasks/a21-protocol-backlog/function-backlog.md)

### 赛丽亚房间活动装饰（#519）

**ClientStatic。** 圣诞 [CMD `0x01D4`](game/client-to-server/0x01D4.md) 与 [NOTI `0x0196`](game/server-to-client/NOTI-0x0196.md) 同步八槽。周年 [CMD `0x0201`](game/client-to-server/0x0201.md) 请求只写一个道具索引，成功回执及 [NOTI `0x01C4`](game/server-to-client/NOTI-0x01C4.md) 另管单一动画进度。**CurrentImplementation。** #519 本地候选接通周年九阶，已通过 TCP 回归，待 A21 客户端验收。 [三方证据](../Document/tasks/a21-activity-519/README.md) · [候选与实机步骤](../Document/tasks/a21-activity-519/candidate.md)

### 跳级／直升活动建角（#525，暂不实现）

**ClientStatic / ContentStatic。** [NOTI `0x01CC`](game/server-to-client/NOTI-0x01CC.md#a21-活动建角资料) 的计数行供建角界面读取，
[NOTI `0x02DF`](game/server-to-client/NOTI-0x02DF.md#a21-条件读取) 有条件追加字段。
已补录 [CMD `0x0005` 的活动界面构包点](game/client-to-server/0x0005.md#a21-活动建角相关构包点)
及 [CMD `0x0324` 重选确认](game/client-to-server/0x0324.md#a21-重选确认与应答)。
现有普通建角支持配置起始等级，隔离实机对照为 70 级。专用活动的账号准入、角色重选关联、
建成状态与资产仍待同版实帧对账。 [探索记录](../Document/tasks/a21-activity-525/README.md)

### 角色／职业成长支援（#531）

**ClientStatic / Content / CurrentImplementation。** [CMD 0x0474](game/client-to-server/0x0474.md#原生许愿接线) 读取胶囊碎片的背包位置，按开发 PVF 门槛升级或邮寄袖珍罐，胶囊爸爸的兑换继续走通用 NPC 商店。A21 已确认广场 NPC 在线显隐，原生菜单和结果画面待测。[NOTI 0x045F](game/server-to-client/NOTI-0x045F.md#全民成长窗口数据531) 与 [CMD 0x0477](game/client-to-server/0x0477.md#全民成长窗口操作531) 仍缺本版预约窗口的双向线证，等级达成奖励通过 [NOTI 0x006C](game/server-to-client/NOTI-0x006C.md) 公布并走原邮箱。 [版本对照与实机步骤](../Document/tasks/a21-activity-531/README.md)
### 幻影强化铁砧（#453，原生强化已实机，领取弹窗待复测）

**ClientStatic / ContentStatic。** 城镇按钮由活动号 `234` 开放，[CMD `0x02B1`](game/client-to-server/0x02B1.md#幻影强化活动请求453) 领取活动武器和签到盒，[NOTI `0x0271`](game/server-to-client/NOTI-0x0271.md) 更新领取状态和强化档数上界。[CMD `0x02B0`](game/client-to-server/0x02B0.md) 上报窗口和动画，动画结束另用 [CMD `0x0050` method 0](game/client-to-server/0x0050.md#幻影强化铁砧453) 提交幻影武器和锤子槽。[NOTI `0x0272`](game/server-to-client/NOTI-0x0272.md) 消费角色号和场景状态。

**CurrentImplementation / ClientVerified。** 派生 PVF 登记铁砧 `367`，托管活动 `2453` 经 [NOTI `0x027F`](game/server-to-client/NOTI-0x027F.md#幻影强化铁砧453) 控制显隐，实机已确认原地显隐、原生领取和连续强化。领取弹窗由 A21 客户端补丁按 `0x0271` 的领取标志控制。服务端在线日切复用同一通知，隔离 TCP 已验证签到资格随游戏日重置，弹窗待实机复测。[候选规则与操作](../Document/tasks/a21-activity-453/candidate.md)

### 公开强化及观众捐赠（#452，任务工作树候选）

**ContentStatic / ClientStatic。** 候选入口为暗黑城活动区 `2/2` 的凯丽（NPC 17）。客户端菜单动作可进入 [CMD `0x0241` 建房](game/client-to-server/0x0241.md)。房主 [CMD `0x024E`](game/client-to-server/0x024E.md) 启动动画后，计时回调走 `0x0050` 提交。**CurrentImplementation（任务分支）** 接入房间发现、观战、[观众捐赠](game/client-to-server/0x0245.md)、开始、取消、结果和关房。捐赠原子转给房主，开关默认关闭。普通账号原生菜单、窗口表现与同代资产规则待实机。[候选规则与实机步骤](../Document/tasks/a21-activity-452/user-test.md)
### 麻将活动（#535，候选已接线，待 A21 实机）

**ClientStatic / CurrentImplementation。** A21 窗口 `0x01E2` 使用国服麻将专用 XUI。候选在托管活动开放期间承接三条请求及应答，并投影机会和牌局。暗黑城麻将桌沿用 [NOTI `0x027F`](game/server-to-client/NOTI-0x027F.md) 的动态显隐。隔离宿主覆盖四回合结算、邮件去重及领取。[候选玩法、证据和演练](../Document/tasks/a21-activity-535/README.md)

| 族 | Type | 路径 |
|---|---|---|
| `0x01` | `0x0456` | [开局与晋级请求](game/client-to-server/0x0456.md) |
| `0x01` | `0x0457` | [摸牌请求](game/client-to-server/0x0457.md) |
| `0x01` | `0x0458` | [弃牌请求](game/client-to-server/0x0458.md) |
| `0x01` CMD | `0x0456` | [开局与晋级应答](game/client-to-server/0x0456.md) |
| `0x01` CMD | `0x0457` | [摸牌应答](game/client-to-server/0x0457.md) |
| `0x01` CMD | `0x0458` | [弃牌应答](game/client-to-server/0x0458.md) |
| `0x00` NOTI | `0x0445` | [计次](game/server-to-client/NOTI-0x0445.md) |
| `0x00` NOTI | `0x0446` | [牌局](game/server-to-client/NOTI-0x0446.md) |

### 三人竞速、追逐与海战取证（#98，暂不实现）

**ClientStatic / ContentStatic。** [CMD `0x0215`](game/client-to-server/0x0215.md) 在客户端状态门后发空正文。[NOTI `0x01D7`](game/server-to-client/NOTI-0x01D7.md) 显示失败提示，[`0x01D8`](game/server-to-client/NOTI-0x01D8.md)、[`0x01D9`](game/server-to-client/NOTI-0x01D9.md)、[`0x01DA`](game/server-to-client/NOTI-0x01DA.md) 的消费路径已复核。当前 PVF 保留国服三人竞速配置，旧赛道未进入正常副本登记。A21 日服入口、加入上行、开赛投影、过线同步及发奖仍缺原生样本。[版本对照与取证路径](../Document/tasks/a21-activity-98/README.md)
### 老虎机活动（#522，待日服 A21 入口与结算取证）

**ClientStatic / ContentStatic / CurrentImplementation（任务分支）**。活动 `184` 通过通用 `0x006C` 宣告。空正文启动和执行由同一服务处理。奖项写邮箱，日额度按账号恢复。原生入口及字段显示待实机。列表请求 [CMD `0x02CD`](game/client-to-server/0x02CD.md#a21-奖品列表调用) 和追加机会 [NOTI `0x03F7`](game/server-to-client/NOTI-0x03F7.md#a21-追加机会提示) 保留静态证据。 [候选规则与验收](../Document/tasks/a21-activity-522/README.md)

| 族 | Type | 任务分支接线 | 证据 |
| --- | --- | --- | --- |
| `0x01` | `0x02A9` | `SlotMachineDecoder` | [开局](game/client-to-server/0x02A9.md) |
| `0x01` CMD | `0x02A9` | `SlotMachineResponse` | [开局应答](game/client-to-server/0x02A9.md) |
| `0x01` | `0x02AA` | `SlotMachineDecoder` | [执行](game/client-to-server/0x02AA.md) |
| `0x01` CMD | `0x02AA` | `SlotMachineResponse` | [执行应答](game/client-to-server/0x02AA.md) |
| `0x00` NOTI | `0x03F6` | `SlotMachineStateMessage` | [次数](game/server-to-client/NOTI-0x03F6.md) |

### 宝石争夺战（#515）

**ClientStatic / ContentStatic**。卡西 `20208` 的可见活动键为 `2380`，A21 原生菜单打开 `0x038B`。[CMD 0x04F2](game/client-to-server/0x04F2.md#a21-原生开始) 携带难度，[CMD 0x04F3](game/client-to-server/0x04F3.md#a21-本地积分与结束上报) 上报过程或结束及阶段分、总分，[NOTI 0x049D](game/server-to-client/NOTI-0x049D.md#宝石争夺战活动键-2380) 投影次数，[NOTI 0x04BF](game/server-to-client/NOTI-0x04BF.md#a21-宝石与硬币结果提示) 提示宝石和硬币数。**CurrentImplementation（任务分支）** 已接活动启停、首登日券邮件、推荐地下城掉碎片、[背包合成](game/client-to-server/0x0204.md#魔豆藤叶合成动作-0x83)、扣券、积分结算与奖品邮件。**ClientVerified（隔离服，可玩性）** 用户确认可以游玩。碎片掉落及合成待实机。 [三方证据、候选规则和实机步骤](../Document/tasks/a21-activity-515/verification.md)

### 泰拉碎片通关竞速排行（#546）

**ClientStatic / ContentStatic / CurrentImplementation**。DGN3524 用 PVF 声明的九阶段破坏目标做单人竞速。托管活动控制入口，合格结算持久化当期个人最佳成绩。**ClientVerified（隔离服）**。已通过原生 NPC 入口、通关流程和每日次数实机验收。原生排行窗口字段仍待逐项对照。
[规则与验收](../Document/tasks/a21-activity-546/implementation.md#a21-实机验收)

| 帧族 | Type | 候选接线 | 协议 |
| --- | --- | --- | --- |
| `0x01` CMD | `0x0268` | 活动排行窗模式 0 的空查询 | [请求](game/client-to-server/0x0268.md) |
| `0x00` NOTI | `0x0225` | 排行两段候选记录 | [榜单](game/server-to-client/NOTI-0x0225.md) |
| `0x00` NOTI | `0x0222` | 活动启停时的入口提示状态 | [入口](game/server-to-client/NOTI-0x0222.md) |
### 整点豪礼大派送（#513，外部联动归档）

**ClientStatic。** [NOTI `0x0329`](game/server-to-client/NOTI-0x0329.md#a21-中国区准点活动-hud) 进入中国区准点活动 HUD，
受当前活动树中 ID 79 控制。A21 PVF 对应「整点豪礼大派送」。已确认的国服流程按账号记录在线资格，官网专题选区选角领奖。
本服已撤掉定时邮件候选，保留客户端和历史运营证据。 [取证归档](../Document/tasks/a21-activity-513/README.md)

### 冒险家养成小游戏（#502）

**CurrentImplementation（本地候选）**。托管活动 60502 只走 A21 原生入口：赛丽亚房间「我的幸福小家 → 进入」进入镇 29，进度按账号和期次保存。 [规则和测试步骤](../Document/tasks/a21-activity-502/README.md)

**ClientStatic / ContentStatic。** A21 原生使用活动 ID 284，dev 和 upstream PVF 均有活动镇 29、NPC 3093/3094 及休假副本 6005。请求为 [创建 0x0352](game/client-to-server/0x0352.md) 的单 DSTR、[养成 0x0353](game/client-to-server/0x0353.md) 的两个 `u8`、[重置 0x0354](game/client-to-server/0x0354.md) 与 [访客 0x0356](game/client-to-server/0x0356.md) 的零正文，以及 [休假 0x0355](game/client-to-server/0x0355.md) 的两阶段 13 B 上报。[全量 0x0315](game/server-to-client/NOTI-0x0315.md) 消费姓名和结局记录，[升级 0x0316](game/server-to-client/NOTI-0x0316.md) 消费 28 B。**CurrentImplementation。** #502 本地候选已接镇 29 和独立 6005 回合，隔离 TCP 经同一角色验证状态、库存和结算。A21 真实入口、冰冰兑换界面及成年演出仍待客户端复测。 [三方对照](../Document/tasks/a21-activity-502/README.md#三方证据)

**CurrentImplementation（重开）**。成年重开后的未命名状态在进小家前发送 `0x0315`，以便之后的 [`0x0018` 判定](game/server-to-client/NOTI-0x0018.md#a21-养成首次对话与命名502) 使用 0 岁和真实完成轮数；首次未命名及既有女儿线序不变。隔离 TCP 通过，但实机第二轮仍未弹窗；已定位 0 岁开场对话档的额外条件。

**ClientVerified / ClientStatic（2026-12-09）**。1123 从活动镇进入 6005 并完成一次零分结算。局内 HUD 取客户端累计分；阶段 2 的第二个整数是该累计分，不是耗时。鱼碰到后消失但未涨分仍待取分值回调样本。[捕鱼计分排查](../Document/tasks/a21-activity-502/README.md#度假捕鱼的局内计分)

### 钓鱼（#95）

**ClientStatic / CurrentImplementation。** [CMD 0x01B2](game/client-to-server/0x01B2.md) 的池塘分支区分手动和自动，复用同号历史道具回执。[CMD 0x04B0](game/client-to-server/0x04B0.md) 与 [NOTI 0x048A](game/server-to-client/NOTI-0x048A.md) 接入在线制饵窗口。[NOTI 0x03FD](game/server-to-client/NOTI-0x03FD.md) 有护符状态静态证据。旧 [NOTI 0x0019](game/server-to-client/NOTI-0x0019.md) 在 A21 为裸返回。原生池塘与制饵是唯一玩法。

**ClientVerified（用户实测）。** A21 池塘可完成钓鱼，隔离库确认扣饵、易拉罐入库及前两档制饵记录。逐竿鱼种和协议原帧待补。[原生验收](../Document/tasks/a21-activity-95/native-ui.md)

### A21 宾果（#96）

**ClientStatic / Confirmed**。已复核 [NOTI 0x01C5 快照](game/server-to-client/NOTI-0x01C5.md#a21-棋盘快照) 的 103 字节接受分支、[NOTI 0x01C6 标记刷新](game/server-to-client/NOTI-0x01C6.md#a21-标记刷新) 及 [NOTI 0x030F 开盒结果](game/server-to-client/NOTI-0x030F.md#a21-开盒结果消费者)。另确认 [领奖 0x0202](game/client-to-server/0x0202.md#a21-领奖回调)、[猜数 0x0203](game/client-to-server/0x0203.md#a21-猜数回调)、[重置 0x02AB](game/client-to-server/0x02AB.md#a21-重置回调)、[标记 0x034F](game/client-to-server/0x034F.md#a21-标记请求回调) 和 [印章 0x0410](game/client-to-server/0x0410.md#a21-印章回调) 的客户端回调。

**CurrentImplementation / ClientVerified（开窗）**。原生棋盘是唯一玩法，活动开放时通过 [0x006C](game/server-to-client/NOTI-0x006C.md#宾果96) 投影客户端身份 106，已实机见 HUD 和 0xD8 的 9×9 棋盘。原生五档箱走全局怪物掉落；TCP 回归覆盖击杀拾取、实体箱使用、猜数、领取和重置。已静态确认重置页通关目标、当前进度和可用次数字段，原生操作实机结果待确认。[原生接入和复验路径](../Document/tasks/a21-activity-96/native.md)

**ClientStatic / ClientVerified（未开窗的领奖路径）。** [0x01C6 会先写盘面，再初始化未打开的窗口](game/server-to-client/NOTI-0x01C6.md#棋盘未打开时的领奖分支)。如果初始化时已达八线，客户端会把本地标志置为已处理，完成动画结束后仍无领取按钮。改为先以八线前标记创建窗口后，1123 的已完成棋盘能从原生按钮领取，存档读回八档道具邮件和领取结果。

**ClientVerified（解密灵犬显示）。** 1123 在双端加载相同派生 PVF 时通过跨城镇显示复验。共用及独立房间地图放置原生点位，通过活动身份 106 控制显隐。[配套 PVF 和验收记录](../Document/tasks/a21-activity-96/native.md#解密灵犬跨城镇显示)

### 小羊牧场（#508）

**ClientStatic / WireCaptured。** [CMD 0x02BE](game/client-to-server/0x02BE.md#a21-农场动作) 有 `0–4` 五种动作，既有抓包覆盖回城 `00`。[NOTI 0x028B](game/server-to-client/NOTI-0x028B.md#a21-农场面板状态) 的读路径为 `9 + 3n` 字节。**CurrentImplementation。** 配套 PVF 登记 `23:0`、原生入口和成长动物；计时条投影实际秒数，计时奖励的时长从客户端使用的 PVF 读取。**ClientVerified（隔离服）** 已从寂静城进入，羊可见且能培养，未复现原闲置闪退。[规则和实机步骤](../Document/tasks/a21-activity-508/README.md)

### 双底材装备合成器（#372，已采 1252 确认请求）

[CMD `0x0145`](game/client-to-server/0x0145.md) 已实机采到 1252、两件封装传承和默认选项的 7 字节确认。绝望塔固定发放 1252。任务分支实机确认传承成功，传承和神器两笔的扣料及成品入库均已对账。用户接受现行候选池随机抽取。A21 同版原始回应、原版费用和等级概率仍待证。 [内容证据与验收](../Document/tasks/a21-followup-372/evidence.md#实机结算记录)

| 帧族 | 协议号 | 任务分支注册 | 协议页 |
|---|---|---|---|
| `0x01` | `0x0145` | `EquipmentSynthesizerDecoder` | [请求](game/client-to-server/0x0145.md) |
| `0x01` CMD | `0x0145` | `EquipmentSynthesizerResponse` | [应答](game/client-to-server/0x0145.md#a21-同号应答) |

### 2026-11-30 地下城专属机制（#459）

**ClientVerified。** DGN88 普通与任务 `2159` 的 [AT-5T 初生投影](game/server-to-client/NOTI-0x001D.md#根特北门-at-5t-初生459) 通过单人实机。[0x013C](game/client-to-server/0x013C.md) 已取得挂载与离车原生正文，销毁、组队同步和重访待补。[0x0265 黄金洞穴](game/client-to-server/0x0265.md)、[0x026B 四塔](game/client-to-server/0x026B.md)、[0x026D 列车](game/client-to-server/0x026D.md)、[0x0315 快捷结案](game/client-to-server/0x0315.md)、[0x02DE 难度引导](game/server-to-client/NOTI-0x02DE.md) 和 [0x036E 冠军结算](game/server-to-client/NOTI-0x036E.md) 的原生线序仍待实机。[取证矩阵与验收](../Document/tasks/a21-dungeon-mechanisms-459/verification.md)

**列车 #527 / ClientVerified（DGN2006 单人分房）。** 实机中成功和失败均先请求近端房，再发 [CMD 0x026D](game/client-to-server/0x026D.md)。修正后沉船进 `17074`，成功直达 `17079` 并走完 Boss 结算。组队、任务入口与循环版待实机补验。[列车规则和验收步骤](../Document/tasks/a21-activity-527/README.md)

### 组队史诗装备归属（#458）

[NOTI `0x011C`](game/server-to-client/NOTI-0x011C.md) 以装备模板开窗，[CMD `0x012C`](game/client-to-server/0x012C.md) 发送单字节需求或放弃，[NOTI `0x011D`](game/server-to-client/NOTI-0x011D.md) 展示结果。本服在拾取队伍共享史诗装备时使用这套窗口，多人需求按骰点决定，胜者满包则显示分配失败。原生 A21 触发及结算规则仍缺实帧。[本服规则与原生证据](../Document/tasks/a21-followup-458/TaskContract.md)

### 原生玩家举报（#457，静态验证归档）

**ClientStatic** 确认 [CMD 0x0089](game/client-to-server/0x0089.md#a21-静态复核c2s-cmd-0x0089) 的两条构包路径、理由选项和同号回执分支。本服务暂不规划举报系统。[验证记录](../Document/tasks/a21-issue-457/verification.md)

### 艾恩葛朗特共享层数与专属翻牌（#159）

[NOTI 0x03E9](game/server-to-client/NOTI-0x03E9.md) 已由共享塔投影生成，A21 原服轮次语义待取证。
[NOTI 0x03EA](game/server-to-client/NOTI-0x03EA.md) 已静态确认两组奖励及付费字段。本服已接入专属牌面、楼层金币报价与一次性扣费发奖。A21 单人第 2 层实测上排 1 个数据、下排 3 个数据并扣 12,000 金币，返回选图推进到第 3 层。
单人实机确认首层推进到第 2 层并发放袖珍罐。普通结算基线下排点击发 [CMD 0x0047 `02 00`](game/client-to-server/0x0047.md#艾恩葛朗特下排点击)。
专属牌面发送顺序、付费确认和奖池抽取规则仍待补证。
[任务证据与待验收项](../Document/tasks/a21-followup-159/evidence.md)

### 公会擂台战（#86，探索归档）

**ClientStatic / ContentStatic。** 双档案的角色菜单 `180` 接到 [CMD `0x000A` 子型 `13`](game/client-to-server/0x000A.md#86-公会擂台战菜单)。[NOTI `0x0080`](game/server-to-client/NOTI-0x0080.md) 同模式加载擂台八席房，[CMD `0x0307`](game/client-to-server/0x0307.md) 分红蓝目标报击破，[NOTI `0x0084`](game/server-to-client/NOTI-0x0084.md) 消费单局结果及展示量。[CMD `0x02EA`](game/client-to-server/0x02EA.md#86-公会决斗历史行) 支持公会决斗 GM 历史行。[CMD `0x006D`](game/client-to-server/0x006D.md#86-旧榜单与公会擂台战) 对应另一个由活动 `33` 控制的旧榜单。

**本服务暂不实现。** 现行普通城镇的菜单显示、编组与双方收发顺序、胜负展示值和里程落账未取得同版实帧。 [探索记录](../Document/tasks/a21-issue-86/evidence.md)

### A21 HUD 主菜单显隐（#32，同账号重登已实机验证）

[CMD 0x034E](game/client-to-server/0x034E.md#本服候选实现) 已有 164 字节原生保存样本。本服按账号保存，提交后回同号应答，有记录时在 Game 登录批次末尾追加恢复帧。用户确认完全退出后以同账号另一角色重登，主菜单显示符合预期。 [实机结果](../Document/tasks/a21-followup-32/TaskContract.md#实机结果)

### 2026-12-01 古代之门（#73）

**ClientStatic / CurrentImplementation。** [NOTI 0x02FC](game/server-to-client/NOTI-0x02FC.md)、[选图 0x001B](game/server-to-client/NOTI-0x001B.md#a21-深渊关注度初始投影) 和 [结算 0x0023](game/server-to-client/NOTI-0x0023.md#a21-通关结算古代之门关注度) 同步队伍关注度。本服按队伍累积、抽选并清零，支持普通与魂的 14 个带门变体。普通首杀拾取、镇魂复杀及同角色当日装备资格已核对，材料壶暂缓。[任务契约](../Document/tasks/a21-issue-73/TaskContract.md) · [正式接入与验证](../Document/tasks/a21-issue-73/acceptance.md#正式接入与自动验证) · [装备实机验收](../Document/tasks/a21-issue-73/acceptance.md#守护者专属装备资格)

2026-12-01 用户在隔离服通关普通王的遗迹，A21 [结算样本](game/server-to-client/samples/NOTI-0x0023-20261201-01.hex) 的古代关注度为 0。[对照范围与后续采样](../Document/tasks/a21-issue-73/acceptance.md#普通王的遗迹零关注度对照)

同日用户通过原生「镇魂曲模式」按钮切入魂·王的遗迹 `200` 并通关，[魂图结算样本](game/server-to-client/samples/NOTI-0x0023-20261201-02.hex) 同样写 0。验收覆盖该按钮和该图正常结算。[镇魂模式记录](../Document/tasks/a21-issue-73/acceptance.md#镇魂曲模式入场与通关)

隔离探针经 A21 实机确认，远古选图的狮子图标受建队状态影响，显式单人队伍收到非零关注度后可看到档位，重新选图收到 0 后恢复「无」。[关注度对照结果](../Document/tasks/a21-issue-73/acceptance.md#古代之门注视度隔离探针)

**ClientVerified / WireCaptured。** 普通与魂·王的遗迹的带门局均已实测，通关时 `0023` 关注度为 0，再次挑战回到无门版。魂巴斯顿的 PVF 独立装备掉落和拾取已经确认。[带门局与装备拾取](../Document/tasks/a21-issue-73/acceptance.md#正式接入与自动验证)
### 史诗碎片加百利（#36，单人主动深渊已实测）

日服 Act17 公告确认深渊队伍通关后概率出现、确认目标后本次地下城锁定、每次遇见只成交一次。ClientStatic 确认 [NOTI 0x02E8](game/server-to-client/NOTI-0x02E8.md) 重置交易状态并控制生成，[NOTI 0x02E9](game/server-to-client/NOTI-0x02E9.md) 投影候选，[CMD 0x032E](game/client-to-server/0x032E.md)、[0x032F](game/client-to-server/0x032F.md)、[0x0330](game/client-to-server/0x0330.md) 分别选目标、付费换料与成交。JP86 已接入触发、报价、换料和成交。默认出场率 3% 可配置。A21 已在隔离采样服验证黄金石流程，并在正式实现的隔离服验证单人主动深渊出场、付费换料和修罗之戮成交。正式实机使用 100% 出场配置。回房、组队、原版概率和候选规则仍待取证。 [任务契约与实机步骤](../Document/tasks/epic-piece-exchange-36/TaskContract.md)

2026-12-02 隔离采样服用固定出场、目标及候选，A21 实机确认单人商人交互、碎片成交和付费换料。原服规则仍待取证。 [请求、回包与扣账记录](../Document/tasks/epic-piece-exchange-36/Playtest.md)

### 2026-11-30 组队候补（#403，撤出当前范围）

实机的「队伍信息(I)」是窗口 `0x10`，没有候补按钮。ClientStatic 定位的 [CMD `0x0283`](game/client-to-server/0x0283.md)
和 [NOTI `0x023C`](game/server-to-client/NOTI-0x023C.md) 分属候补编辑窗与名单窗，已知入口来自尚未确认玩家可达的窗口 `0x11`。
候补协议只保留静态证据，正式退役状态仍未知。[实机与裁定](../Document/tasks/a21-issue-403/user-test.md)

### A21 公平决斗与数值投影（#82，调查结论）

日服在 2013 年将旧公正决斗场并入一般决斗场，86 A21 时代的一般决斗沿用决斗补正，装备等级和品级仍影响数值。**ClientStatic / Confirmed**。A21 保留旧频道类型 15、16。[NOTI `0x0157`](game/server-to-client/NOTI-0x0157.md) 接收后立即返回，[CMD `0x0177`](game/client-to-server/0x0177.md) 用于查询战绩。**ClientVerified / 限本次环境**。用户在只公布 CH11、CH50、CH60、CH68 的隔离服未找到独立入口。普通决斗的具体数值与道具消费路径仍待核验。 [官方沿革与实机调查](../Document/tasks/a21-fair-pvp-82/TaskContract.md)

### 2026-12-01 近期同玩队友（#60，双人通关与名单已实测）

用户实机确认「伙伴 → 最新添加的好友」可见，隔离服记录了四条
[CMD `0x02A3`](game/client-to-server/0x02A3.md) 空查询。A21 静态确认成功后重建名单、以 Unix 秒读取同玩时间，
以及 [NOTI `0x025F`](game/server-to-client/NOTI-0x025F.md) 按组和角色名更新已有行的频道。
本服实现按角色记录普通副本共同通关、查询近期队友和投影频道状态。用户确认双人通关后名单符合预期，隔离库保存双向历史。原服历史规则与 S2C 帧序待取证。
[任务契约与验收步骤](../Document/tasks/a21-followup-60/TaskContract.md)

### 决斗赛季奖励和定级完成（#83，待原生线证）

**ClientStatic**。上季资格走 [NOTI `0x0260`](game/server-to-client/NOTI-0x0260.md)，NPC 按钮发 [CMD `0x02A4`](game/client-to-server/0x02A4.md)，同号应答置已领状态或提示失败。[NOTI `0x0261`](game/server-to-client/NOTI-0x0261.md) 打开定级完成或结果奖励窗口。[NOTI `0x041D`](game/server-to-client/NOTI-0x041D.md) 消费定长 4 字节并显示固定领取提示。**CurrentImplementation / ClientVerified（基础转正）**。主线按赛季配置读写 RP/GP，普通第 20 场转正已有实机记录。日服季末 NPC 投放、资格快照和领取范围，以及定级窗口线序和奖励到账仍待取证。 [任务与采样步骤](../Document/tasks/a21-followup-83/TaskContract.md)

## 2026-11-29 NPC 晶体赠礼（#420，实机验收通过）

[CMD 0x032A](game/client-to-server/0x032A.md) 已接入晶体赠礼。同一事务扣晶体、保存角色好感及次数，提交后依次回成功和 [NOTI 0x000E](game/server-to-client/NOTI-0x000E.md) 库存更新。A21 实机已确认赛丽亚赠礼加点、跨档名字变色及第一阶段台词与表情。PvE 选角以 [NOTI 0x02E7](game/server-to-client/NOTI-0x02E7.md) 恢复好感与次数，用户已验收重登后的名字颜色、专属台词和赠礼上限提示。 [验收记录](../Document/tasks/a21-issue-420/user-test.md)

**ClientVerified / WireCaptured**。高好感角色可给赛丽亚染色，已捕获 `0x032A` 操作 `1` 的四部位提交。用户确认本服染色即时生效及重登保留，隔离库对账确认四部位落库及资产保留。选角 `NOTI 0x02E7` 恢复角色私有颜色已通过打线。`0xB9` 门控来源及参考服完整线序待取证。 [染色样本](game/client-to-server/samples/032A-20261201-01.hex) · [实机验收](../Document/tasks/a21-followup-420/verification.md#实机验收)

## 2026-11-29 账号内支援兵（#411，候选服已验证单人主流程）

- [CMD 0x01E5](game/client-to-server/0x01E5.md) 主线查询同账号角色的当前普通技能页。参照服原生 A21 实测命中 `1123` 的幻影剑舞。
- [CMD 0x01E8](game/client-to-server/0x01E8.md) 候选服 A21 已验证选定、更换技能和取消。拒绝的原生 UI 待补测。
- [NOTI 0x019F](game/server-to-client/NOTI-0x019F.md) 参照服选定、重新选角和普通图入场取得三份相同非空帧。候选服 A21 已验证重连后召唤、更换技能后再次召唤，以及取消后重连进普通图无法召唤。 [验收记录](../Document/tasks/a21-issue-411/verification.md)

## 2026-11-29 A21 逐技能自定义指令与恢复默认（#407，普通频道实机通过）

[修改指令](game/client-to-server/0x014B.md)按条数解码完整技能 ID 和变长指令，[恢复默认](game/client-to-server/0x014C.md)为空请求。A21 静态确认两者成功仅消费结果标记。CH11 实机确认指令保存、重登恢复及恢复默认显示。测试库确认重置只清除当前页覆盖值，第 2 页仍保存鬼斩的自定义指令。重登走 [SKILLINFO](game/server-to-client/NOTI-0x0013.md#a21-逐技能发动指令)。原生对战发动与决斗频道实机待补。[验收记录](../Document/tasks/a21-issue-407/user-test.md)

## 组队重入协议族（#404 已废弃）

ClientStatic 记录 [CMD `0x02E0`](game/client-to-server/0x02E0.md)、[CMD `0x02E1`](game/client-to-server/0x02E1.md)、[NOTI `0x02A8`](game/server-to-client/NOTI-0x02A8.md)、[NOTI `0x02A9`](game/server-to-client/NOTI-0x02A9.md)、[NOTI `0x02AA`](game/server-to-client/NOTI-0x02AA.md) 和 [NOTI `0x02AB`](game/server-to-client/NOTI-0x02AB.md) 的构包和消费分支。普通组队中是否启用为 Unknown。功能提案与用户对实际游玩的记忆不符，已移出实现范围。 [#404](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/404)

## 2026-11-29 装备与宠物跨界石（#413，正常流程通过 A21 用户验收）

[CMD 0x022E](game/client-to-server/0x022E.md) 接入 9 字节确认、同号应答与事务后刷新。装备入账号金库，宠物经邮件交给本账号的另一角色。[NOTI 0x0061](game/server-to-client/NOTI-0x0061.md) 已补齐宠物附件摘要的状态选择字节。测试覆盖原实例身份和详情、拒绝、故障回滚、请求重放和角色切换后读取。带额外材料或缺少装备类型配置的变体暂拒绝。[验收记录](../Document/tasks/a21-issue-413/user-test.md)

## A21 转职变更书与金币改选（#406，A21 实机验收通过）

ClientStatic 确认 [CMD 0x01F7](game/client-to-server/0x01F7.md) 的主背包槽与目标、[CMD 0x0310](game/client-to-server/0x0310.md) 的目标与回执次数，以及 [NOTI 0x0466](game/server-to-client/NOTI-0x0466.md) 对报价和历史门槛的用途。
CurrentImplementation 接入开发 PVF 的第 1、2 册和金币入口，共用职业变更事务并刷新本人及同城观察者。用书成功只扣源书一本。
2026-11-29 用户实机确认两册换职和扣书、旁观端特效、金币改选首笔免费、第二笔扣 100113、余额不足拒绝，以及重登后的余额和报价。 [验收记录](../Document/tasks/a21-issue-406/verification.md)

## 2026-11-29 A21 怪物卡片合成器（#417，普通成功路径实机通过）

ClientStatic 确认 [CMD 0x019E](game/client-to-server/0x019E.md) 主背包槽位与原生结果读序。
CurrentImplementation 接入普通合成器的同稀有度两卡合成，事务处理扣除、结果发放和槽位同步。
ClientVerified 确认白卡和蓝卡的成功结果显示及切回角色后资产保留。完整帧顺序和拒绝界面待补证。 [实机记录](../Document/tasks/a21-issue-417/user-test.md)

## 2026-11-30 黑暗武士连段编排与扩展栏重置（#408，正常路径实机通过）

[CMD 0x01FD](game/client-to-server/0x01FD.md) 保存当前页连段变更。[CMD 0x01FF](game/client-to-server/0x01FF.md) 重置当前页扩展栏，移位后先投影技能状态，再回继续应用的成功应答。[NOTI 0x01C0](game/server-to-client/NOTI-0x01C0.md) 包装现有页块用于重登恢复。布局来自 ClientStatic。用户确认后续切页和重登同步正常，首次切页曾出现第一页技能变空，后续未复现。留存的事务记录显示切页与第二页编辑期间第一页连段保持原样。首次异常和双向帧序待补证据。[实机记录](../Document/tasks/a21-issue-408/user-test.md#2026-11-30-实机反馈)

## 2026-11-30 装扮分解（#414，普通分解已通过 A21 实机）

[CMD 0x00CA](game/client-to-server/0x00CA.md) 已接普通分解的 6 字节请求及同号结果。永久无镶嵌的普通、上级、稀有装扮分别产出 2、3、3 枚徽章，使用本服奖池。消费和发放同事务，徽章栏满则回滚。用户已确认普通分解、拒绝和重登，记为 ClientVerified。[CMD 0x01C2](game/client-to-server/0x01C2.md) 有独立请求与结果窗，现行 PVF 仅发现历史活动配置。[实机与资产对账](../Document/tasks/a21-issue-414/verification.md)

## 达芙妮装扮转换（#56，未接入）

[CMD 0x0320](game/client-to-server/0x0320.md) 的两种请求均有 A21 实机帧。隔离 PVF 补上 `[avatar conversion] 33` 后可打开两页，兼容补丁允许 `[trade]` 材料。按用户确认的 JP86 规则，隔离服已完成两页扣料与发放。客户端显示 PVF 内的 `name_*` 占位名，产物本地化和重登展示仍待验收。衣柜保留日文文案和参照枚举，当前可达入口单独取证。[任务与实机步骤](../Document/tasks/a21-issue-56/TaskContract.md)

## 2026-11-30 A21 配偶定位与传送（#421，成功与不可用提示已实机观察）

| cmd | type | 功能 | 证据 | 记录 |
|---|---|---|---|---|
| `0x01` | `0x03FB` | 配偶定位预检 | ClientStatic / CurrentImplementation / ClientVerified（用券流程） | [请求](game/client-to-server/0x03FB.md) |
| `0x01` CMD | `0x03FB` | 配偶位置或不可用 | ClientStatic / CurrentImplementation / ClientVerified（不可用提示） | [回包](game/server-to-client/CMD-0x03FB.md) |
| `0x01` | `0x03FC` | 确认后传送 | ClientStatic / CurrentImplementation / ClientVerified（传送成功） | [请求](game/client-to-server/0x03FC.md) |
| `0x00` NOTI | `0x03D2` | 退婚和离婚结果，触发本地状态及属性清理 | 强制及协议离婚结算实机通过，在线强制申请者弹窗暂留 | [通知](game/server-to-client/NOTI-0x03D2.md) |
| `0x00` NOTI | `0x03DD` | 刷新已有的他人角色对象及婚姻属性 | ClientStatic，主线未接 | [通知](game/server-to-client/NOTI-0x03DD.md) |

实机反馈支持成功传送与失败提示，具体场景和双向帧样本仍待补证。[双端实机结果](../Document/tasks/a21-issue-421/user-test.md#2026-11-30-实机结果)。

[03F0 离婚动作与报价](game/client-to-server/0x03F0.md#421-已婚解除的原生请求clientstatic)和 [03F1 协议答复](game/client-to-server/0x03F1.md#421-协议离婚答复clientstatic)已有静态证据。离婚待验证扣费对象、线上与重登状态、关联资产处置，夫妻简况待验证接收范围和刷新线序。[后续验收契约](../Document/tasks/a21-followup-421/TaskContract.md)

2026-12-01 隔离主线观察到 A21 强制离婚报价 50 万及两种离婚请求。主线均返回拒绝。两种婚姻状态可删角，删角后 [0402 收割](game/client-to-server/0x0402.md) 因配偶投递失败而断线。候选把该失败投影为原生拒绝，配偶删角规则仍由 [#234](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/234) 跟踪。[实机记录](../Document/tasks/a21-followup-421/TaskContract.md#2026-12-01-a21-隔离服观察)

[#234 删角联动](../Document/tasks/a21-followup-421/TaskContract.md#2026-12-01-删角联动实机结果) 在 [0006 删角](game/client-to-server/0x0006.md) 同事务关闭关系。A21 实机确认，仍在婚房的配偶被送回进入婚房前的赛利亚房间，婚房入口门和婚姻信息消失。离线的订婚对象进角后，界面已无心形图标。线上即时刷新及进角均捕获到 [03D0 无配偶快照](game/server-to-client/NOTI-0x03D0.md#234-配偶删角后的状态投影)。

## 2026-11-30 金币携带与普通拍卖金额升档（#418，A21 实机验收通过）

ClientStatic 复核 [CMD 0x03BA](game/client-to-server/0x03BA.md) 的请求目标档及专用应答，
并确认 [NOTI 0x039B](game/server-to-client/NOTI-0x039B.md) 的实际档位消费。
CurrentImplementation 按角色原子扣费和升档，普通拍卖的 [上架报价](game/client-to-server/0x00B7.md)
使用该档。选角以 0x039B 同步持久档，[0x0331](game/server-to-client/NOTI-0x0331.md) 保留零列表。
ClientVerified 覆盖四档升档、拒绝提示、普通拍卖上架、邮件入金边界及重登和切角色。原生双向帧正文与原服失败字段仍待独立取证。[实机验收](../Document/tasks/a21-issue-418/a21-user-test.md)

## 2026-11-30 普通徽章合成与装备徽章回收（#415，A21 已验本轮路径）

[普通徽章合成](game/client-to-server/0x0100.md)与[装备徽章回收箱](game/client-to-server/0x03B8.md)
已接入 CurrentImplementation。A21 静态定位合成确认、同档选材和[结果组](game/client-to-server/0x0100.md#a21-reply)，
以及回收箱的 26 字节请求和[两字段结果](game/client-to-server/0x03B8.md#a21-reply)。
用户确认同档合成、混档拒绝、华丽箱结果及满包拒绝符合预期。隔离 SQLite 核对两档回收、扣材、产物、保留空孔及金币。
上述实机路径记为 ClientVerified。用户接受跳过独立实机重登，持久化由隔离测试覆盖。逐字段双向抓包仍待补。
[任务契约](../Document/tasks/a21-issue-415/TaskContract.md) · [验收记录](../Document/tasks/a21-issue-415/verification.md)

## 2026-12-01 A21 故事簿章节（#35，首章实机通过）

[CMD `0x0204` 动作 `0x87`](game/client-to-server/0x0204.md#a21-故事簿用书动作-0x87)有 A21 实收样本，章节 ID 位于请求偏移 11。
首轮实机在用书后收到 [CMD `0x001F`](game/client-to-server/0x001F.md#2026-12-01-35-故事簿接取runtimelog--currentimplementation) 接取请求，候选改在此确认时同时接取和扣书。
[NOTI `0x02BF`](game/server-to-client/NOTI-0x02BF.md)为 `4 + n×48` 的整表替换。现行 PVF 的 45 个章节均声明账号任务，
实体书已进入主线独立掉落池。A21 实机确认剧情章 3104 与 NPC 章 3100、3101 均可接取并完成，同账号切角后客户端拦截重复用书。TCP 探针核对重登状态与等级限制。[任务契约](../Document/tasks/a21-issue-35/TaskContract.md)

| Command | Type | 当前入口 | 证据 |
|---:|---:|---|---|
| `0x01` | `0x0100` | [合成请求](game/client-to-server/0x0100.md) | ClientStatic，CurrentImplementation |
| `0x01` CMD | `0x0100` | [合成响应](game/client-to-server/0x0100.md#a21-reply) | ClientStatic，CurrentImplementation |
| `0x01` | `0x03B8` | [回收请求](game/client-to-server/0x03B8.md) | ClientStatic，历史请求转录，CurrentImplementation |
| `0x01` CMD | `0x03B8` | [回收响应](game/client-to-server/0x03B8.md#a21-reply) | ClientStatic，CurrentImplementation |

## 2026-11-28 装备锁与延迟解锁（#412，待 A21 实机验证）

**ClientStatic** 补全 [010B](game/client-to-server/0x010B.md)、[010C](game/client-to-server/0x010C.md)、[010D](game/client-to-server/0x010D.md) 的共享三字节构包路径和同号 CMD 消费者，核实 [00FB](game/server-to-client/NOTI-0x00FB.md) 状态条件与 [00FC](game/server-to-client/NOTI-0x00FC.md) 单槽完成通知。

**CurrentImplementation**　角色装备锁绑定实例，申请与撤销更新持久截止，过期由玩法执行器结算。锁列表按当前槽位生成，交易、出售、分解和邮寄读取原有实例标记。72 小时采用第三方 v3.3 参照的服务端策略。见 [证据及方案](../Document/tasks/a21-issue-412/Evidence.md) 和 [验收记录](../Document/tasks/a21-issue-412/Verification.md)。

**WireCaptured / ClientVerified（部分）**　2026-11-30 确认上锁、申请解锁成功及重进角色的非空 `00FB`。修复版取消交易后按 `0010 → 000D → 00FB` 恢复锁状态。真实 TCP 回归通过，用户在 A21 确认两个锁图标正常。见 [隔离环境实测](../Document/tasks/a21-issue-412/Verification.md#2026-11-30-隔离环境实测)。

## A21 精灵骑士盾牌栏配置（#409，主盾图标已实机复测）

ClientStatic 确认 [CMD 0x0292](game/client-to-server/0x0292.md) 的 20 字节请求与 22 字节成功回执，
以及 [NOTI 0x0245](game/server-to-client/NOTI-0x0245.md) 的五槽读取。CurrentImplementation 接入
全量保存及 [CMD 0x0013](game/client-to-server/0x0013.md#a21-盾牌栏移动409) 的盾牌栏移位，
用当前职业和已解锁的 PVF 盾牌目录核对目标。选角从相同 SQLite 表读回，返回选角时发空投影。
换角后主盾图标通过本人的 [USERINFO 子类型 1](game/server-to-client/NOTI-0x0002.md#精灵骑士主盾图标409)
投影到空闲装备槽 24，用户复测确认恢复。拖拽虚影的原生行为待确认。
[自动验证和实机步骤](../Document/tasks/a21-issue-409/user-test.md)。

## 2026-11-28 选角每日副本提示（普通角色，本轮A21验收通过）

ClientStatic：完成 [CMD02C1](game/client-to-server/0x02C1.md) 的27字节成功响应、角色列表索引、四类提示的显示条件及PVF边界。
CurrentImplementation：按认证账号列表位置读取镜像、绝望、异界与暗精灵权威进度，保留原日切；无认证或无效索引拒绝。
[NOTI0002尾部](game/server-to-client/NOTI-0x0002.md#a21-roster-36字节尾部读序)补齐36字节实际读序，未扩展地狱模式。
自动化通过不等于ClientVerified，见[实施与验收](../Document/tasks/roster-daily-info/README.md)。

## 2026-11-28 玩家交易（#41，A21 正常路径通过）

CurrentImplementation 接入 [邀约](game/client-to-server/0x000A.md) 和 [应答](game/client-to-server/0x000B.md) 的 type 1、[交易栏移位](game/client-to-server/0x0013.md) 和 [状态推进](game/client-to-server/0x0018.md)。双边最终确认触发一次交换事务，窗口关闭后返回权威背包。用户确认 A21 双端完成正常交易（ClientVerified）。拒绝及其他边界场景按后续 bug 反馈跟踪。[双端验收](../Document/tasks/player-trade-41/a21-user-test.md)

## 2026-11-28 A21 加百利秘密商店（#39，单人金币路径已实机验收）

普通副本清场按 PVF 抽一次商人，命中加百利后向同场队员投影各自的货单和库存。
[NOTI `0x0117`](game/server-to-client/NOTI-0x0117.md) 指定商人，
[NOTI `0x0118`](game/server-to-client/NOTI-0x0118.md) 随清场发送货单，
[CMD `0x0129`](game/client-to-server/0x0129.md) 只消费为窗口报告，
[CMD `0x0128`](game/client-to-server/0x0128.md) 按 8 字节布局处理金币和道具购买。
ClientVerified（有限范围）：用户确认赫顿玛尔旧街区单人结算后的金币商店路径符合预期。双人、道具支付和逐字段报文证据未在本轮确认。见 [实机记录](../Document/tasks/gabriel-secret-shop/user-test.md#本轮实机结果)。

## 2026-11-30 A21 NPC 商店回购与任选材料（#39，探索记录）

ClientStatic：补证 [NOTI `0x0124`](game/server-to-client/NOTI-0x0124.md) 的物品记录复制和窗口创建清理，以及 [CMD `0x0136`](game/client-to-server/0x0136.md) 回执对选中行、背包槽和本地余额的依赖。缺现行回购入口、原生帧序和价格／保留规则，暂无服务端接线或实机验收。70 的列表请求和回执格式与 A21 有差异。

ContentStatic：另核 [CMD `0x02ED`](game/client-to-server/0x02ED.md) 的活动商店 `139/140`。dev 和 release 均有货单，未证 NPC `374/3069` 可达。两项验收入口及待采样步骤见 [#39 任务契约](../Document/tasks/npc-shop-buyback-39/TaskContract.md)。

## 2026-11-28 A21 幸运角色（手动燃烧与选角标记已实机复测）

GM 活动按有效期和职业名单驱动 [NOTI `0x0406`](game/server-to-client/NOTI-0x0406.md)。随后用 `0x0013` 触发原生技能重算，再用 [NOTI `0x01EB`](game/server-to-client/NOTI-0x01EB.md) 同步疲劳状态。[CMD `0x0233`](game/client-to-server/0x0233.md) 接受城镇和选图界面的显式开关。[NOTI `0x0023`](game/server-to-client/NOTI-0x0023.md#a21-幸运角色本次通关加成) 使用本人和组队两笔通关经验槽。[NOTI `0x0025`](game/server-to-client/NOTI-0x0025.md#幸运角色与频道奖励明细2026-11-28) 的即时频道奖励没有幸运角色预设栏。ClientVerified（有限范围）：用户确认手动燃烧行为及 ClientHack 选角绿标。见 [本轮实机结果](../Document/tasks/lucky-character-event/user-test.md#本轮实机结果)。

## 2026-11-26 公会创建（#62，A21 已建会并设置推荐频道）

公会分支已接 [验名](game/client-to-server/0x009C.md)、[宣传](game/client-to-server/0x02E2.md)、[单人许可请求](game/client-to-server/0x02E4.md)、取消与 [创建提交](game/client-to-server/0x0044.md)，并发送 [许可通知](game/server-to-client/NOTI-0x02AE.md) 和 [创建通知](game/server-to-client/NOTI-0x0047.md)。A21 实测创建了中文公会，库中记录唯一会长并扣除一次创建费。隔离线路已验证补发的 [当前角色职级](game/server-to-client/NOTI-0x007F.md)。身份相关的换角与重登观测见 [A21 验收](../Document/tasks/guild-system/attempts/spec-002-create-guild-in-a21/a21-user-test.md)。

公会频道设置使用 [公会详情刷新](game/client-to-server/0x0153.md)、[查看者会长标志](game/server-to-client/NOTI-0x0046.md) 和 [保存当前频道](game/client-to-server/0x033B.md)。详情回包修正后用户实测通过，隔离库确认保存 CH10。

公会 [普通名单](game/client-to-server/0x0043.md) 和 [首次全量名单](game/client-to-server/0x008C.md) 已接入。隔离线路核对同公会跨频道、断线显示、请求限制及全量回包尾部。用户在 A21 确认两名在线成员在同一区域时亮起。

[月度贡献](../Document/tasks/guild-system/a21-guild-monthly-contribution.md)更新 [个人与公会当前及累计分数](game/server-to-client/NOTI-0x0046.md)和[贡献明细](game/client-to-server/0x0328.md)。隔离线路验证月初邮件、签到、捐赠、推荐地下城、重登和重启去重。用户实机确认月度贡献和邮件奖励。

A21 保留[旧基地升级协议](game/client-to-server/0x00E7.md)。公会改版取消旧等级，当前 PVF 未启用基地升级入口。本服已撤回升档试验，仍用 [0x00BF](game/server-to-client/NOTI-0x00BF.md) 的初始值 1 进入现用基地。[旧升级取证](../Document/tasks/guild-system/a21-guild-base-upgrade.md)

[公会地下城延长券](../Document/tasks/guild-system/a21-guild-dungeon-extension.md)接入安德商店购买和会长使用。实机抓到 [0x0204 动作 0x90](game/client-to-server/0x0204.md#公会地下城延长券动作-0x90)。扣券、扣 GM 与登记延期同事务，[0x02E5](game/server-to-client/NOTI-0x02E5.md)投影延期后的重置时间和原净化率。用户实机确认购买、使用和重登后剩余 34 天。跨月清零已通过隔离验证。

[莱茵守护珠轮换](../Document/tasks/guild-system/a21-guild-medal-shop-rotation.md)恢复 PVF 原生秘密商店配置，并用 [0x02E5](game/server-to-client/NOTI-0x02E5.md) 的偏移 0/1 投影出现条件和货单。用户实机确认双端货单 155 一致，[0x0015](game/client-to-server/0x0015.md) 兑换成功。延期保留和实际重置换货通过隔离线路验证。用户实机确认满净化时莱茵头顶和右键菜单名称正常，永恒殿堂净化率降至满值以下后重登，莱茵消失。

[公会勋章光环](../Document/tasks/guild-system/a21-guild-medal-aura.md)通过 [0x033D](game/client-to-server/0x033D.md) 保存，样式随 [公会详情](game/server-to-client/NOTI-0x0046.md#公会勋章光环)读回。角色效果沿用 [USERINFO 子类型 6](game/server-to-client/NOTI-0x0002.md#子类型-6-公会勋章光环)。隔离线路已验证会长保存、越权拒绝、穿戴、重登和离会清除。用户在 A21 确认光环显示和改样式后的即时更新通过验收。

「显示未在线用户」空白首行由全离线账号缺少代表角色触发。两种名单都已返回每账号一个默认代表，用户确认修复版界面正常。[实机模型与回包](game/client-to-server/0x0043.md)

[#455](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/455) 的[代表角色设置及退会交接](game/client-to-server/0x0329.md)已通过 A21 实机，切换、回选读回及交接均符合预期。[会长设置成员称呼](game/client-to-server/0x007D.md)已定位动作、构包及应答，尚缺成功刷新后称呼所在字段的线证。

[公会成员上下线通知](game/server-to-client/NOTI-0x0040.md) 已接入选角入场和会话离场。A21 用户确认提示和名单原地更新符合预期。

[公会今日签到](game/client-to-server/0x02E9.md) 已接入选角自动记录、明细查询及 [公会信息](game/server-to-client/NOTI-0x0046.md) 的进度投影。隔离线路验证 1/2、2/2、下线留名、换频道去重及重启恢复。用户确认原生签到界面符合预期。

公会管理通过 [公会信息](game/server-to-client/NOTI-0x0046.md) 返回职级名称和权限，写入口为 [宣传](game/client-to-server/0x02E3.md)、[职级权限](game/client-to-server/0x02EB.md) 和 [职级名称](game/client-to-server/0x02EC.md)。会长写入、普通成员拒绝、两端刷新及重登已通过线路，原生管理页待实机复测。

[成员个人备注](game/client-to-server/0x00E0.md)已接入并通过 A21 实机验收。隔离线路验证普通成员写入、跨频道刷新、重登和清空。中文长度另由 [#390](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/390) 跟踪。

[会长转让](game/client-to-server/0x009B.md)已接入并通过 A21 实机验收。隔离双端线路通过职级、名单、权限、通知和重登核对，验收库确认 GuildPilot 成为唯一会长。

[公会改名](game/client-to-server/0x00B3.md)已接入。隔离线路通过验名、扣一张改名卡、资料与搜索刷新、失败拒绝及重登验证。A21 改名卡入口和完整界面待实机核对。

[公会同盟](../Document/tasks/guild-system/a21-guild-alliance.md)已接入 [申请](game/client-to-server/0x02F1.md)、[发出列表](game/client-to-server/0x02F2.md)、[撤回](game/client-to-server/0x02F3.md)、[收到列表](game/client-to-server/0x02F4.md)、[同意](game/client-to-server/0x02F5.md)、[拒绝](game/client-to-server/0x02F6.md)和[解除](game/client-to-server/0x02F7.md)。跨频道线路验证双会同步、单同盟上限、重登与解散清理。博肯的两个入口由配套 A21 补丁并列提供，待实机验收。

[同盟送礼](../Document/tasks/guild-system/a21-guild-gifts.md)已接入[赠送](game/client-to-server/0x02FA.md)、[待领取列表](game/client-to-server/0x02FB.md)、[记录](game/client-to-server/0x02FC.md)和[领取](game/client-to-server/0x02FD.md)。A21 已捕获两条空查询。隔离线路验证同日单向额度、跨频道待领保留、GM 扣款、限时权益激活及重复领取拒绝。

A21 实机互赠并确认日期显示，库内两家各扣 200 GM。领取走主公会窗口的「同盟公会」子窗，用户确认领取符合预期。修正版将博肯的「收到的礼物详情」限定为收件公会，用户复测确认两家各自只显示收到的礼物。

[公会红包](../Document/tasks/guild-system/a21-guild-red-packets.md)接入[列表](game/client-to-server/0x04EC.md)、[贡献排行](game/client-to-server/0x04ED.md)、[领取历史](game/client-to-server/0x04EE.md)、[发放](game/client-to-server/0x04EF.md)和[领取](game/client-to-server/0x04F0.md)。A21 页签依赖活动 2378，经 [NOTI 0x006C](game/server-to-client/NOTI-0x006C.md) 开启。页签、商城购买、发放、领取和欢乐代币券入账已实机验收。自然满 24 小时后的结算与退款留待上线后观察。[日常贡献](../Document/tasks/guild-system/a21-guild-daily-contribution.md)的签到、聊天和重登去重已实机验收，公会地下城和会友组队通关奖励已通过隔离线路。

A21 [成员任命](game/client-to-server/0x007E.md)及[目标职级更新](game/server-to-client/NOTI-0x008C.md)已接入。查找页支持[账号角色公会](game/client-to-server/0x02E7.md)、[按名称查看](game/client-to-server/0x02E8.md)和[推荐列表](game/client-to-server/0x02F9.md)。用户已确认基础查找界面。公开详情补齐周活跃人数和已激活内容，已通过双公会线路验证，待 A21 实机复测。

A21 已捕获[申请提交](game/client-to-server/0x015C.md)、[查询个人待审状态](game/client-to-server/0x016D.md)和[查询公会申请列表](game/client-to-server/0x0160.md)。本次新增接线并通过隔离双端线路，覆盖重复提交、审批权限、[撤回](game/client-to-server/0x015D.md)、[拒绝](game/client-to-server/0x015F.md)、[同意](game/client-to-server/0x015E.md)、[待审通知](game/server-to-client/NOTI-0x0134.md)和入会后的身份与名单刷新。用户在 A21 确认可申请、查看列表及同意。[实机记录](../Document/tasks/guild-system/a21-guild-applications.md)。

[金币捐赠](game/client-to-server/0x015A.md) 已接入。当前 PVF 每 1,000 金币兑换 1 点 GM。隔离线路核对捐赠回执、随身金币与公会详情刷新、不同查看者的累计贡献和重登恢复。A21 实机记录了 50,000 金币换 50 GM。

A21 真实点击已捕获[更换图标](game/client-to-server/0x0312.md)与[编辑公告](game/client-to-server/0x009A.md)。会长写入后刷新[公会信息](game/server-to-client/NOTI-0x0046.md)，公告同时推送[通知](game/server-to-client/NOTI-0x008D.md)。隔离双端线路已验证会长权限、公告推送、图标刷新、扣费及余额不足。用户反馈 A21 验收通过，隔离库确认已保存付费图标并扣 2,000 GM。[验收记录](../Document/tasks/guild-system/a21-guild-appearance.md)。

A21 已捕获[购买公会内容](game/client-to-server/0x02F8.md)，请求行号 13 和 1 对应组队传送次数和永久公会属性。双端线路验证两笔购买、已购列表与永久属性。[组队传送](game/client-to-server/0x01B3.md)末字节区分光环（1）和公会（2）。双端线路验证光环请求保留公会次数，公会传送成功后扣 1 次。[购买界面和公会传送已通过原生客户端验收](../Document/tasks/guild-system/a21-guild-contents.md)。

[#297 光环组队传送](../Document/tasks/a21-party-teleport-297/TaskContract.md)接入 [CMD `0x01B4` 确认](game/client-to-server/0x01B4.md)和 [NOTI `0x017A` 状态](game/server-to-client/NOTI-0x017A.md)。[双端实机](../Document/tasks/a21-party-teleport-297/user-test.md#2026-12-01-光环成功验收)确认来源 1 在队员同意后迁移且公会次数保持原值。[前版实机](../Document/tasks/a21-party-teleport-297/user-test.md#2026-12-01-本服双端实机)确认来源 2 直接迁移并扣次。

公会志愿兵 [#389](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/389) 已进入候选验收。已核对 PVF 类别 2 权益，并按 A21 客户端静态证据记录
[登记](game/client-to-server/0x02FE.md)、[移除](game/client-to-server/0x02FF.md)、[租用](game/client-to-server/0x0300.md)、[取消](game/client-to-server/0x0301.md)、[详情](game/client-to-server/0x0302.md)、[出战](game/client-to-server/0x0303.md)
及独立的 [租用投影](game/server-to-client/NOTI-0x02C3.md)、[名单](game/server-to-client/NOTI-0x02C4.md)、[可被租用次数投影](game/server-to-client/NOTI-0x02C5.md)。登记、自行移除、租用及三类通知有 v3.3 隔离参照服线证。六条请求与三类投影均接入候选实现。候选服已捕获详情请求的公会 ID，并按客户端读取顺序补齐详情回执中的角色名与战斗属性块。A21 实机已确认首次正常显示详情、志愿兵出现并施放技能、出战扣一次及重登后恢复为 24/25。技能命中效果、取消与跨频道恢复仍待实机验收。[实施契约](../Document/tasks/a21-issue-389/TaskContract.md)

[公会积分内容](game/client-to-server/0x02EA.md) 实机确认发送空请求。修正后沿用原有捐赠明细，按条数返回所属公会最近 50 条。用户确认 A21 列表已显示。

[公会基地入口状态](game/server-to-client/NOTI-0x00BF.md) 已接入初始阶段。隔离线路覆盖赛丽亚入口、同公会可见、跨公会隔离、未入会拒绝、返回与重登。A21 已实际进入大厅并发出[公会仓库空请求](game/client-to-server/0x0105.md)。[基地入口记录](../Document/tasks/guild-system/a21-guild-hall.md)。

新版通过 [公会购买](game/client-to-server/0x02F8.md) 接入限时属性、击杀经验与仓库扩容。限时到期移除 Buff 167，保留永久 Buff 169。56 格超限购买拒绝且不扣 GM。[仓库存入](game/client-to-server/0x00F7.md)、[取出](game/client-to-server/0x00F8.md)及失败回执通过双端线路验证，[仓库查询](game/client-to-server/0x0105.md)和[快照](game/server-to-client/NOTI-0x00ED.md)支持已存的物品。2026-11-26 用户确认 GuildPilot 仓库存取符合预期，拒绝后背包恢复尚未单独确认。[验收记录](../Document/tasks/guild-system/a21-guild-contents.md#仓库存取验收)

2026-11-26 用户用 `1123` 确认 1 天公会经验激活后，击杀经验明细显示「公会经验 +23」。同次通关的服务端结算记录无额外公会经验。[经验验收记录](../Document/tasks/guild-system/a21-guild-contents.md#限时权益和扩仓验收)

公会地下城入场与通关已接入。隔离双端线路完成伤城结算，核对 [公会进度通知](game/server-to-client/NOTI-0x02E5.md)推送、重登恢复、GM 和邮件奖励，以及重复结算去重。[反复通关礼盒](game/server-to-client/NOTI-0x02E6.md)已通过单人与双人线路验证，礼盒领取和开启已实机验收。[实机验收记录](../Document/tasks/guild-system/a21-guild-dungeon.md)

[公会地下城组队 Buff](../Document/tasks/guild-system/a21-guild-dungeon-party-buff.md)按 PVF 的 2、3、4 人档生效，首房间加载后发送 [0x01EA](game/server-to-client/NOTI-0x01EA.md) 激活列表，离场清除。用户已确认三个档位全部通过 A21 实机验收。

A21 实机确认伤城通关增加 0.5% 净化率。恢复上游 PVF 的五组入场前置后，用户实机确认低进度只开放伤城，从 49.5% 通关升到 50.0% 时首层解锁符合预期。终点双前置已通过线路验证。[净化率解锁](../Document/tasks/guild-system/a21-guild-dungeon.md#净化率解锁)

公会聊天（[0x0011](game/client-to-server/0x0011.md) mode 6）使用带发言角色名的 [NOTI 0x0041](game/server-to-client/NOTI-0x0041.md) 发送给同会在线成员。2026-11-27 用户实机确认公会发言可见，切换频道后符合预期。主动邀请 [0x0097](game/client-to-server/0x0097.md)／[0x0098](game/client-to-server/0x0098.md)、[退会与踢出](game/client-to-server/0x0099.md)、[解散](game/client-to-server/0x012F.md)、[仓库移位](game/client-to-server/0x00F9.md)和[历史](game/client-to-server/0x0106.md)均通过隔离线路，原生界面待逐项确认。[验收顺序](../Document/tasks/guild-system/a21-guild-social-and-warehouse.md)

A21 客户端打开公会仓库后，「使用记录」受共用的 5 秒冷却限制。隔离线路在打开仓库后立即查询并成功收到空记录。[历史协议](game/client-to-server/0x0106.md)

A21 原生离会通知固定显示「您已退出公会」。本项目向被踢目标发送离会原因，由客户端兼容补丁选择原版开除文案。隔离线路与补丁自动测试通过，原生界面待复测。[离会通知](game/server-to-client/NOTI-0x0097.md)

公会邀请详情按 A21 的三段 DSTR、周活跃人数、成员总数和内容列表投影。手动与 15 秒自动拒绝共用一条请求，受邀者只在完成入会时收到成功回执。2026-11-27 用户确认本轮已操作的邀请等流程符合预期。[邀请详情](game/server-to-client/NOTI-0x0093.md) · [邀请应答](game/client-to-server/0x0098.md)

公会告示栏的[打开与刷新](game/client-to-server/0x0154.md)、[发帖](game/client-to-server/0x0155.md)和[删除](game/client-to-server/0x0156.md)已接入并通过隔离线路。[解散入口](game/client-to-server/0x012F.md)的会长权限投影已修正，单人空仓解散和拒绝分支通过隔离线路。用户在 A21 验收中反馈告示栏和解散均正常。

公会地下城的[贡献证书兑换与勋章](../Document/tasks/guild-system/a21-guild-certificate-and-medal.md)复用 [NPC 购买](game/client-to-server/0x0015.md) 和 [穿戴移动](game/client-to-server/0x0013.md)。2026-11-27 用户确认 A21 证书兑换和勋章装备符合预期。[守护珠镶嵌](game/client-to-server/0x033A.md)和[勋章强化](game/client-to-server/0x0050.md#勋章强化2026-11-27currentimplementation)已通过隔离线路，待 A21 界面验收。

2026-11-27 用户确认 A21 勋章强化符合预期。安德的[守护珠合成](game/client-to-server/0x0340.md)和[勋章合成](game/client-to-server/0x0358.md)已接入，隔离线路覆盖同堆扣珠、消耗独立勋章、发放、回滚、重发和重登。用户实机通过两种合成的结果窗与即时背包刷新。[合成实机记录](../Document/tasks/guild-system/a21-guild-certificate-and-medal.md#合成产物复用材料格)

| Command | Type | 方向 | 状态 | 文档 |
| ---: | ---: | --- | --- | --- |
| `0x01` | `0x02EA` | C2S | 实机确认 GM 按钮发送空请求 | [请求](game/client-to-server/0x02EA.md) |
| `0x01` CMD | `0x02EA` | S2C | 线路确认计数与 44 字节记录 | [响应](game/client-to-server/0x02EA.md) |
| `0x01` | `0x0328` | C2S | 空请求，读取当前角色所属公会 | [请求](game/client-to-server/0x0328.md) |
| `0x01` CMD | `0x0328` | S2C | 线路确认 50 个固定槽及空槽填零 | [响应](game/client-to-server/0x0328.md) |

## 2026-11-23 CH50 决斗技能编辑

A21 在环境 24 发出第 0 页的 [加点 CMD001D](game/client-to-server/0x001D.md#2026-11-23-ch50-决斗加点) 和 [换槽 CMD001C](game/client-to-server/0x001C.md#2026-11-23-ch50-决斗换槽)。取证构建均回 `00 03`。现实现让该环境的决斗大厅和等待房走决斗组的技能与点数规则，加点仍受开战和结算阶段限制。换槽按 [当前受理规则](game/client-to-server/0x001C.md#2026-12-03-换槽受理规则) 直接更新相应技能组，CH60 拖放已实机复验。

2026-11-25，A21 在 CH60（环境 8）提交第 2 套决斗技能学习，记录到旧服拒绝。修正版按自动匹配决斗类型放行当前决斗技能页的加点，A21 实机已确认成功。[CH60 加点 CMD001D](game/client-to-server/0x001D.md#2026-11-25-ch60-决斗加点)

## 2026-11-23 副职业实现（待 A21 实机）

副职业就职走原任务完成、USERINFO subtype0 和 [NOTI 0x00CD](game/server-to-client/NOTI-0x00CD.md)，放弃走 CMD 0x00EF。分解和附魔共用城镇摊位，炼金、控偶和附魔共用配方及装备提取入口。复用的 [0x002C](game/client-to-server/0x002C.md) 支持副职业图纸，[0x0110](game/client-to-server/0x0110.md) 支持给装备应用合法的副职业宝珠。以下登记本仓当前实现，证据与待实机包形见各协议页。

| 命令 | Type | 实现 | 证据边界 | 记录 |
| --- | --- | --- | --- | --- |
| `0x01` | `0x00EB` | `DisjointMachineDecoder` | CurrentImplementation，待 A21 实机 | [0x00EB](game/client-to-server/0x00EB.md) |
| `0x01` | `0x00EC` | `DisjointMachineDecoder` | CurrentImplementation，待 A21 实机 | [0x00EC](game/client-to-server/0x00EC.md) |
| `0x01` | `0x00EE` | `ExpertJobProductionDecoder` | CurrentImplementation，炼金与控偶制作 ClientVerified | [0x00EE](game/client-to-server/0x00EE.md) |
| `0x01` | `0x00EF` | `ExpertJobGiveUpDecoder` | CurrentImplementation，待 A21 实机 | [0x00EF](game/client-to-server/0x00EF.md) |
| `0x01` | `0x00F0` | `DisjointMachineDecoder` | CurrentImplementation，待 A21 实机 | [0x00F0](game/client-to-server/0x00F0.md) |
| `0x01` | `0x01A0` | `ExpertJobProductionDecoder` | CurrentImplementation，待 A21 实机 | [0x01A0](game/client-to-server/0x01A0.md) |
| `0x01` | `0x0257` | `ExpertStoreDecoder` | CurrentImplementation，待 A21 实机 | [0x0257](game/client-to-server/0x0257.md) |
| `0x01` | `0x0258` | `ExpertStoreDecoder` | CurrentImplementation，待 A21 实机 | [0x0258](game/client-to-server/0x0258.md) |
| `0x01` | `0x0259` | `ExpertStoreDecoder` | CurrentImplementation，待 A21 实机 | [0x0259](game/client-to-server/0x0259.md) |
| `0x01` | `0x025A` | `EnchanterStoreDecoder` | ClientVerified 付费附魔和扣料 | [0x025A](game/client-to-server/0x025A.md) |
| `0x01` | `0x0264` | `EnchanterStoreDecoder` | CurrentImplementation，待 A21 实机 | [0x0264](game/client-to-server/0x0264.md) |
| `0x01` CMD | `0x00EB` | `DisjointMachineReply` | CurrentImplementation，待 A21 实机 | [0x00EB](game/client-to-server/0x00EB.md) |
| `0x01` CMD | `0x00EC` | `DisjointMachineReply` | CurrentImplementation，待 A21 实机 | [0x00EC](game/client-to-server/0x00EC.md) |
| `0x01` CMD | `0x00EE` | `ExpertJobProductionReply` | CurrentImplementation，炼金与控偶产物 ClientVerified，原帧待补 | [0x00EE](game/client-to-server/0x00EE.md) |
| `0x01` CMD | `0x00EF` | `ExpertJobGiveUpAcknowledgement` | CurrentImplementation，待 A21 实机 | [0x00EF](game/client-to-server/0x00EF.md) |
| `0x01` CMD | `0x00F0` | `DisjointMachineReply` | CurrentImplementation，待 A21 实机 | [0x00F0](game/client-to-server/0x00F0.md) |
| `0x01` CMD | `0x01A0` | `ExpertJobProductionReply` | CurrentImplementation，ClientStatic 未净化装备用错误码 | [0x01A0](game/client-to-server/0x01A0.md) |
| `0x01` CMD | `0x0257` | `ExpertStoreReply` | CurrentImplementation，待 A21 实机 | [0x0257](game/client-to-server/0x0257.md) |
| `0x01` CMD | `0x0258` | `ExpertStoreReply` | CurrentImplementation，待 A21 实机 | [0x0258](game/client-to-server/0x0258.md) |
| `0x01` CMD | `0x0259` | `ExpertStoreReply` | CurrentImplementation，待 A21 实机 | [0x0259](game/client-to-server/0x0259.md) |
| `0x01` CMD | `0x025A` | `EnchanterStoreReply` | ClientVerified 付费附魔，ClientStatic 缺料错误码 | [0x025A](game/client-to-server/0x025A.md) |
| `0x01` CMD | `0x0264` | `EnchanterStoreReply` | CurrentImplementation，待 A21 实机 | [0x0264](game/client-to-server/0x0264.md) |
| `0x00` NOTI | `0x00CB` | `DisjointMachineOwnerChanged` | CurrentImplementation，待 A21 实机 | [0x00CB](game/server-to-client/NOTI-0x00CB.md) |
| `0x00` NOTI | `0x0216` | `EnchanterStoreOwnerChanged` | CurrentImplementation，待 A21 实机 | [0x0216](game/server-to-client/NOTI-0x0216.md) |
| `0x00` NOTI | `0x021B` | `ExpertStoreOpenedMessage` | CurrentImplementation，待 A21 实机 | [0x021B](game/server-to-client/NOTI-0x021B.md) |
| `0x00` NOTI | `0x021C` | `ExpertStoreClosedMessage` | CurrentImplementation，复用关摊通知，尾部待 A21 实机 | [0x021C](game/server-to-client/NOTI-0x021C.md) |

[四职业工作区契约](../Document/tasks/expert-jobs/TaskContract.md)。

2026-11-28 用户确认附魔师 3 升 4、摊位自用与修理、缺料拒绝、提取和 2 档宝珠上装符合预期。亚贝罗[副职业设计图购买](game/client-to-server/0x0015.md#亚贝罗副职业设计图商店2026-11-28)已取得下级魔力提取器图纸购买实机记录。[怪物卡升级 CMD 0x025C](game/client-to-server/0x025C.md#2026-11-28-a21-请求样本)已取得 A21 请求样本，存档确认卡片可升到 2 档。

## 2026-11-19 安图恩攻坚（A21 招募主流程已实测）

A21 实机完成了进频道、建团、申请、批准和编入第 6 队，其余招募分支见[验收记录](../Document/tasks/anton-raid/recruitment/acceptance.md)。阶段业务、实机场景和保留项见[攻坚服务设计](../Document/tasks/anton-raid/design.md#82-a21-实机取证)。

`feature/anton-raid` 已接开团、门票、实际小队、两阶段出战、断线重入和两阶段结算。上线与 A21 的进一步观察按[集中验收记录](../Document/tasks/anton-raid/delivery/acceptance.md)登记。表中同列还收录研究页，见各页的证据标签与保留项。

[活动列表 `0x006C`](game/server-to-client/NOTI-0x006C.md) 的无详情身份 `181` 启用 A21 的团队频道入口。

[攻坚对象动作](../Document/tasks/a21-raid-behavior-79/README.md)已核对 A21 六字节请求及场景内接收。现行 PVF 留有未启用的测试脚本，`0x0296`／`0x0247` 仅作协议记录。[记录 #485](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/485)

| 范围 | CMD 交换页 | NOTI |
| --- | --- | --- |
| 招募、编组与退团 | [建团](game/client-to-server/0x0299.md)、[退团](game/client-to-server/0x029A.md)、[等待](game/client-to-server/0x029C.md)、[改编](game/client-to-server/0x029E.md)、[改标题](game/client-to-server/0x029F.md)、[入团预检](game/client-to-server/0x0364.md)、[邀请](game/client-to-server/0x000A.md)、[应答](game/client-to-server/0x000B.md) | [邀请 UI](game/server-to-client/NOTI-0x0007.md)、[目录](game/server-to-client/NOTI-0x024F.md)、[团对象与编组](game/server-to-client/NOTI-0x0250.md) |
| 准备、门票与重入 | [开团](game/client-to-server/0x029B.md)、[门票](game/client-to-server/0x0293.md)、[重入](game/client-to-server/0x029D.md) | [准备](game/server-to-client/NOTI-0x0253.md)、[票据就绪](game/server-to-client/NOTI-0x0257.md)、[断线通知](game/server-to-client/NOTI-0x0328.md)、[城镇加载](game/server-to-client/NOTI-0x04BD.md) |
| 攻坚阶段和地图 | [行为](game/client-to-server/0x0296.md)、[符号](game/client-to-server/0x0297.md)、[buff](game/client-to-server/0x02B7.md)、[怪物状态](game/client-to-server/0x02B8.md) | [行为](game/server-to-client/NOTI-0x0247.md)、[符号](game/server-to-client/NOTI-0x0248.md)、[参与](game/server-to-client/NOTI-0x0249.md)、[地图表](game/server-to-client/NOTI-0x024A.md)、[单图状态](game/server-to-client/NOTI-0x024B.md)、[阶段](game/server-to-client/NOTI-0x024C.md)、[成员](game/server-to-client/NOTI-0x024E.md)、[阶段计时](game/server-to-client/NOTI-0x0255.md)、[剩余时长](game/server-to-client/NOTI-0x0256.md)、[buff](game/server-to-client/NOTI-0x027A.md)、[怪物状态](game/server-to-client/NOTI-0x027B.md) |
| 过场与结算 | [过场](game/client-to-server/0x0294.md)、[选牌](game/client-to-server/0x0295.md) | [过场](game/server-to-client/NOTI-0x0258.md)、[奖励](game/server-to-client/NOTI-0x0259.md)、[结果与本地任务事件](game/server-to-client/NOTI-0x025A.md) |

| S→C 族 | Type | 攻坚切片的投影 | 布局记录 |
| --- | --- | --- | --- |
| `0x01` CMD | `0x0294` | `AntonRaidReply` 过场确认应答 | [0x0294](game/client-to-server/0x0294.md) |
| `0x01` CMD | `0x0295` | `AntonRaidReply` 选牌应答 | [0x0295](game/client-to-server/0x0295.md) |
| `0x01` CMD | `0x0299` | `AntonRaidReply` 建团应答 | [0x0299](game/client-to-server/0x0299.md) |
| `0x01` CMD | `0x029A` | `AntonRaidReply` 退出应答 | [0x029A](game/client-to-server/0x029A.md) |
| `0x01` CMD | `0x029B` | `AntonRaidReply` 开团应答 | [0x029B](game/client-to-server/0x029B.md) |
| `0x01` CMD | `0x029D` | `AntonRaidReply` 重入应答 | [0x029D](game/client-to-server/0x029D.md) |
| `0x01` CMD | `0x0364` | `AntonRaidReply` 入团预检应答 | [0x0364](game/client-to-server/0x0364.md) |
| `0x00` NOTI | `0x0007` | `AntonRaidApprovalNotice` 审批提示 | [0x0007](game/server-to-client/NOTI-0x0007.md) |
| `0x00` NOTI | `0x024F` | `AntonRaidDirectoryNotice` 当前频道目录 | [0x024F](game/server-to-client/NOTI-0x024F.md) |
| `0x00` NOTI | `0x0250` | `AntonRaidChangedNotice` 团对象变化 | [0x0250](game/server-to-client/NOTI-0x0250.md) |
| `0x00` NOTI | `0x04BD` | `AntonRaidTownLoaded` 团本城镇就绪 | [0x04BD](game/server-to-client/NOTI-0x04BD.md) |

## 2026-11-18 梦幻与梦想装扮合成器（#367、#372，A21 成功及通用拒绝路径 ClientVerified）

梦幻 `10007247` 与梦想 `10007246` 均由实机确认发送 [CMD0447](game/client-to-server/0x0447.md)，包体 145 字节，合成器槽位在偏移 14。按实际模板的 PVF 品级配方结算，两种合成器均已实测扣料、关窗和显示产物。梦想也验证了收到 `00 16` 后提示、关窗与材料保留。

## 2026-11-14 全区系统广播 NOTI 0x0056 子类型取证（ClientStatic + ClientVerified）

A21 handler 的 27 个子类型、布局与简中文案见 [NOTI-0x0056](game/server-to-client/NOTI-0x0056.md)。
双客户端实机：九个子类型按客户端文案显示；带 u16 uid 的子类型只在接收方本频道会话中见过当事人时显示，不能做全区广播；
名字在包内的 6（满级）、0x12（开盒）、0x14（二次觉醒）不受此限。01F7 mode 2 文本同为系统行，`%` 原样显示。

## 2026-11-14 流浪武士副武器槽（#342，CurrentImplementation，待实机）

[CMD0013](game/client-to-server/0x0013.md) 布局不变。Equipment24 除 `[support weapon]` 外，接受角色转职 `[support weapon sub type]` 列出子类型的 `[weapon]`（修订版 PVF 仅流浪武士＝光剑子类型 5）；背包↔副武器槽、装备栏内 12↔24 的移动与互换按同一规则判定。线上拒绝日志、PVF 与上游参照见协议页。

## 2026-11-14 决斗场一期 对局侧（TASK-07，CurrentImplementation，待实机）

七条对局上报在 `Game/PvpBattle/`，由 `GamePvpBattleCommandHandler` 处理：每条一个写工作单元，名单内无人再等排名时在同一单元结算，
返回后由 `PvpBattleProjector` 投影（`0x002E` → `0x0031` 给房内成员；结算后逐人 `0x002F` → `0x0030`；房间与大厅帧复用
`PvpRoomProjector`）。截止调度、结算、停服取消与断线离场（`IPvpRoomDepartureSink` → `PvpDepartureProjectionQueue`，调度轮先认领）
走同一投影。对局期间离场者的座位移除按接收者延后（`PvpResultScreenDeferrals`，见 [NOTI-0x002B](game/server-to-client/NOTI-0x002B.md)）。
选角时每个频道在 HOTKEY_OPTION 之后补发本人 `0x0030`。上报均无 CMD 应答；畸形或不在阶段内的上报只记日志。
布局只有上游转录与静态走图，无 WireCaptured、无 ClientVerified。
2026-11-15 修订（Spec SA-1）：普通房间客户端不发 `0x012A`/`0x012B`（实测），开局即 Fighting，两条只记日志、不进领域；
（SA-2）`0x0029`/`0x002B` 空与关闭座位 uid 写 `0xFFFF`。

| 族 | Type | 实现 | 边界 | 文档 |
|---|---|---|---|---|
| `0x01` | `0x006E` `0x0039` | 空体，非空拒收 | 命令与投影测试；待实机 | [0x0039](game/client-to-server/0x0039.md) |
| `0x01` | `0x012A` `0x012B` | 仍解码，只记日志（SA-1） | 命令测试；实测普通房间不发 | [0x012A](game/client-to-server/0x012A.md)、[0x012B](game/client-to-server/0x012B.md) |
| `0x01` | `0x0037` | 只收 5 字节，死者须为发送者 | 解码与命令测试；三方布局冲突待抓包 | [0x0037](game/client-to-server/0x0037.md) |
| `0x01` | `0x0038` | 8 个座位 `u32`。CH60 1vs1 到点比较两席累计值，较小者胜 | ClientStatic / ClientVerified；CH60 到点判胜及判平 | [0x0038](game/client-to-server/0x0038.md#ch60-普通匹配-1vs1-到点) |
| `0x01` | `0x003A` | 长度不校验，作确认 | 命令测试；待实机 | [0x003A](game/client-to-server/0x003A.md) |
| `0x00` NOTI | `0x002E` `0x0031` | `PvpDeathMessage`、`PvpRankRequestMessage` | 字节与帧序测试；待实机 | [NOTI-0x002E](game/server-to-client/NOTI-0x002E.md) |
| `0x00` NOTI | `0x002F` `0x0030` | `EndPvpMessage`（26+19n）、`PvpRecordMessage`（51） | 字节基线测试；待实机 | [NOTI-0x002F](game/server-to-client/NOTI-0x002F.md) |

## 2026-11-14 决斗场一期 房间侧（TASK-06，CurrentImplementation，待实机）

2026-11-23 A21 实机确认，CH50 的「立即开始」发出 [快速加入 CMD0062](game/client-to-server/0x0062.md#2026-11-23-ch50立即开始)，1 字节包体为 `00`。公开等待房成功入座，空大厅和密码房均显示「没有合适的房间」。

同轮的「练习决斗」发出 [建房 CMD0032](game/client-to-server/0x0032.md#2026-11-23-ch50练习决斗)，尾字段为 `1`。服务端已接通模式 6 单人练习房，隔离 TCP 测试验证了建房、房间隔离和离房。用户确认 A21 可进场并完成练习。

2026-11-23 擂台战（CurrentImplementation / ClientVerified）。[CMD 0x0036](game/client-to-server/0x0036.md) 接受模式 3，[CMD 0x0070](game/client-to-server/0x0070.md) 接受候场成员的空体请求。[NOTI 0x0070](game/server-to-client/NOTI-0x0070.md) 发送两队出战座位，[NOTI 0x0071](game/server-to-client/NOTI-0x0071.md) 广播请求座位。CH50 2 对 2 实机验证开局、KO 和 [180 秒到点](game/client-to-server/0x0038.md) 补位、整场结算及回房，断线补位和 3 对 3 的申请顺序由自动化覆盖。

2026-11-23 王者战可行性取证（ClientStatic / PVF）。已定位 [模式 8 发送分支](game/client-to-server/0x0036.md)、[编队通知 `0x031B`](game/server-to-client/NOTI-0x031B.md)、[选择阶段 `0x031E`](game/server-to-client/NOTI-0x031E.md)、[选择请求 `0x0361`](game/client-to-server/0x0361.md) 和 [出战处理 `0x031D`](game/server-to-client/NOTI-0x031D.md)。现用 PVF 配置 `totalMatch` 为综合匹配、两名玩家、每边三名角色。普通自由房是否可达及比赛初始化帧序待取证，见 [可行性方案](../Document/tasks/pvp-duel/王者战可行性方案.md)。

2026-11-24 王者战续查。普通房模式切换已接入服务端，CH68 环境 13 允许选模式 8，环境 24 拒绝，候选装载验证前房间保持等待。[角色装载 `0x031A`](game/server-to-client/NOTI-0x031A.md) 与 [对局信息 `0x031C`](game/server-to-client/NOTI-0x031C.md) 已补充 A21 读包路径，[选人 `0x031E`](game/server-to-client/NOTI-0x031E.md) 为无体通知，会开始 5 秒选人计时。[选项 `0x0321`](game/server-to-client/NOTI-0x0321.md)、[技能指令 `0x0322`](game/server-to-client/NOTI-0x0322.md) 与 [连招 `0x0323`](game/server-to-client/NOTI-0x0323.md) 处理本机候选，技能指令与连招读包依赖已有候选对象。比赛帧序和联动仍待实机。

王者战账号编队（CurrentImplementation）。已接 [队名检查 `0x035F`](game/client-to-server/0x035F.md)、[队伍保存 `0x035E`](game/client-to-server/0x035E.md) 和 [编队回显 `0x031B`](game/server-to-client/NOTI-0x031B.md)。A21 实机待测。

2026-11-24 王者战房间入口（ClientStatic / WireCaptured）。已定位 [`Btn_TotalMatch` 的启用条件](game/client-to-server/0x0036.md#2026-11-24-房间王者战按钮的启用条件)：本机是房主，且登录环境不为 24。环境 20 有独立窗口分支。更新后的 CH68 实测收到 [`0x0036: 08`](game/client-to-server/samples/0x0036-2026-11-24-01.hex)，成功切换并向两个客户端推送 [模式 8 座位更新](game/server-to-client/NOTI-0x002B.md)。后续实机已确认准备、开局和三角色轮换。

2026-11-24 王者战编队入口（ClientVerified）。CH68 模式 8 房间的「更换队员」可打开队伍构成面板，界面有队名、代表角色和两个队员栏。此次操作未产生编队提交样本，见 [CMD 0x035E](game/client-to-server/0x035E.md#王者战编队)。

2026-11-24 王者战编队提交（WireCaptured / ClientStatic）。[队名检查 `0x035F`](game/client-to-server/0x035F.md)、[三人保存 `0x035E`](game/client-to-server/0x035E.md) 和[队伍回显 `0x031B`](game/server-to-client/NOTI-0x031B.md) 已有 CH68 样本。首次设置另一名代表时客户端发起返回选角，实机出现两轮决斗场初始化，详见 [代表角色重入](game/client-to-server/0x035E.md#2026-11-24-保存成功与代表角色重入)。

2026-11-24 王者战代表重入复查（WireCaptured）。CH68 两次换代表中，两份相同的角色名单先于两条相同的选角请求，新角色资料随后重复初始化。当前实现识别返回选角已送达名单的代表切换，避免再次答复同一份名单。人物显示需复测，见[两份名单都在选角前到达](game/client-to-server/0x035E.md#2026-11-24-两份名单都在选角前到达)。

2026-11-24 王者战换角通过与准备按钮取证（WireCaptured / ClientVerified / ClientStatic）。修复后换代表只有一次选角和一次入场，用户确认大厅人物显示恢复。模式 8 房间的准备按钮在客户端要求本机三名候选对象已由 [`0x031A`](game/server-to-client/NOTI-0x031A.md) 装载，未装载时不会发 [`0x0035: 01`](game/client-to-server/0x0035.md)。

王者战等待房候选装载（CurrentImplementation）。切模式、进入王者战房及保留代表重新编队时，以 [`0x031A`](game/server-to-client/NOTI-0x031A.md#等待房实现) 装载接收者自己的三名候选。测试中用户确认换队后可准备、开局并完成三角色对战。

王者战候选装载纠错（WireCaptured / ClientStatic / CurrentImplementation）。补齐宠物装备剩余有效期和装备列表末尾的克隆称号 ID，防止 [`0x031A`](game/server-to-client/NOTI-0x031A.md#等待房实现) 编码失败及客户端字段错位。

2026-11-24 王者战准备实机通过（WireCaptured / ClientVerified）。补齐候选外观扩展后，CH68 房主完成三名候选装载，来宾使用代表角色进房后发 [`0x0035: 01`](game/client-to-server/0x0035.md)，双方收到 [`0x002C: 01 01`](game/server-to-client/NOTI-0x002C.md)。本轮未捕获房主开局请求或地图启动通知。

王者战首轮实机通过（WireCaptured / ClientVerified）。CH68 的 A21 修正版已验证[房内改队后准备](game/client-to-server/0x035E.md#2026-11-24-房内保留代表并更换队员)、[开图与线程启动](game/server-to-client/NOTI-0x031C.md)、[`0x031E`](game/server-to-client/NOTI-0x031E.md) 开始选人、双方提交 [`0x0361`](game/client-to-server/0x0361.md) 及 [`0x031D`](game/server-to-client/NOTI-0x031D.md) 指定两位不同替补出战，并取得[首轮死亡上报](game/client-to-server/0x0037.md#2026-11-24-ch68-王者战首轮)。

王者战完整对局（ClientVerified / WireCaptured）。CH68 已完成 [三轮淘汰、结算与回房](game/server-to-client/NOTI-0x002F.md#ch68-王者战结果与回房)，胜者留场，败方补位。一轮到点使用 [PVF 赛事擂台时限](game/client-to-server/0x0038.md#ch68-王者战到点)。同次测试复现了[房内切换后自动取消准备缺确认](game/client-to-server/0x0035.md#房内切换王者战后的准备确认)，已补充回包路径，待 A21 复验。

普通房观战（ClientStatic / WireCaptured / CurrentImplementation）。服务端受理 [座位状态 3、4](game/client-to-server/0x0034.md#房内观战)，使用 [0x002B](game/server-to-client/NOTI-0x002B.md#房内观战) 同步占用座位。CH68 已实测状态 4 的个人战观战及结果流程，[观战者的结果确认](game/client-to-server/0x0039.md#ch68-房内观战的结果确认) 晚于参战者，房间统一回等待。

A21 决斗入口对照（ClientVerified）。[传统决斗场](game/client-to-server/0x00C3.md#a21-三种决斗场入口) 能选 CH50（环境 24）。原测试服没有公告环境 8 的频道，中间的普通决斗场提示无可用频道。增加 CH60（环境 8）后已进入自动匹配大厅。

普通决斗 1vs1（CurrentImplementation、ClientVerified）。[申请 0x0209](game/client-to-server/0x0209.md)、[取消 0x020A](game/client-to-server/0x020A.md)、[人数查询 0x023D](game/client-to-server/0x023D.md) 与 [人数通知 0x01FE](game/server-to-client/NOTI-0x01FE.md) 支持同频道队列。[对阵名单 0x01F9](game/server-to-client/NOTI-0x01F9.md)、[双方确认 0x023B](game/client-to-server/0x023B.md)、[预加载 0x01FB](game/server-to-client/NOTI-0x01FB.md)、[加载通知 0x0119](game/server-to-client/NOTI-0x0119.md)、[连通通知 0x011A](game/server-to-client/NOTI-0x011A.md) 和 [匹配完成 0x01FA](game/server-to-client/NOTI-0x01FA.md) 接入临时匹配房入场。真实 TCP 覆盖排队、取消、配对、开战及离场。[职业过滤](game/client-to-server/0x0209.md#职业过滤) 已实机确认可阻止剑魂配对，取消过滤后恢复。A21 在 CH60 完成两次配对、开战和结算，中间重新排队。[入场观战误报](game/server-to-client/NOTI-0x0029.md#2026-11-25-匹配进场的观战提示) 已定位，[20 场定级和 RP](game/server-to-client/NOTI-0x0030.md#2026-11-25-普通决斗定级场) 已接到选角、对阵和结算，A21 已确认重登读回 4/20、双端结算显示 5/20，以及第 20 场后切为正式 RP。

普通决斗 3v3 擂台赛（CurrentImplementation / ClientVerified）。[类别 1](game/client-to-server/0x0209.md#普通擂台赛) 与 1vs1 分开排队，六端完成对阵确认、加载和座位连通后复用模式 3 开战。整局共用 [定级和 RP](game/server-to-client/NOTI-0x0030.md#2026-11-25-普通决斗定级场)。用户已实测确认六端擂台赛流程通过。

决斗匹配的[防具精通提示与排队申请](game/client-to-server/0x0209.md#防具精通提示与排队申请)（ClientStatic、ClientVerified、CurrentImplementation）。A21 在原始点击处理内显示防具提示并继续申请流程。修正版实机确认已有进行中斗兽场挑战时，仍可完成普通匹配，挑战进度保持不变。

正式巅峰王者战（ClientStatic、WireCaptured、ClientVerified、CurrentImplementation）。大厅模式选择会检查 [`NOTI 0x0001` 的频道编号](game/server-to-client/NOTI-0x0001.md#频道编号与巅峰王者战入口) 在 81 至 86 之间。CH81 实机已验证[匹配类别 7](game/client-to-server/0x0209.md#2026-11-25-ch81-巅峰王者战) 可完成对局，用户确认左右出生点、结算经验栏和 [VS 入场战斗力](game/server-to-client/NOTI-0x01F9.md#a21-入场页战斗力) 显示符合预期。排队、取消、模式 8 三轮对局、账号定级结算和替补重登读回通过双端 TCP 测试。

2026-11-25 CH81 实机配对、三轮补位、定级结算和再次排队已取样（WireCaptured）。两端进入战斗后角色重叠于左上角，[已排除两条出战记录指向同一 UID](game/server-to-client/NOTI-0x031D.md#2026-11-23-王者战出战处理)。[结果页三角色数据](game/server-to-client/NOTI-0x0030.md#2026-11-25-ch81-王者战三角色经验栏)缺少王者战专用尾部，实际入账与页面显示不一致。

CH81 修正版已复验（ClientVerified / WireCaptured）。用户确认左右站位正确，两端均收到 129 字节的王者战战绩，定级进度为 3/20。[今日任务](game/server-to-client/NOTI-0x0244.md#2026-11-25-ch81-今日任务)的客户端点击未产生任务请求，随后接入任务列表和结算后大厅刷新。

CH81 今日任务列表（ClientVerified / WireCaptured）。[主动发送 `0x0143` 的一个任务 ID 136](game/server-to-client/NOTI-0x0143.md#2026-11-25-ch81-今日任务首次下发)后，A21 显示「对战」卡片及奖励 80。点击详情未见任务请求。ClientStatic 确认字段为当前进度、目标次数。服务端已接入巅峰结算及大厅刷新。普通和巅峰的非零进度已获实机确认。任务达成后的奖励显示仍待取证。

频道信息 `0x00C3` 在 `Game/PvpChannelInfo/`；建房、进房、座位、准备、模式、地图在 `Game/PvpRoom/`，六条 CMD 由同一个
`GamePvpRoomCommandHandler` 处理，房间状态由领域 `PvpRoomDomainService` 持有，每条命令一个写工作单元，返回后由 `PvpRoomProjector`
投影：请求者本人的帧直接登记，房内成员与同监听端口大厅就绪者经精确会话通知，进房离城、退房回城复用城镇投影。
拒绝一律 `00 reason` 挂在原命令号，码表见 [0x0032](game/client-to-server/0x0032.md)。决斗邀请是 `0x000A`/`0x000B` 的 type 2，
在原组队 CMD 内按 type 分派；组队 type 0 新增与房间互斥的拒绝。NOTI `0x0029` 每座位改为 3 字节（此前多写 1 字节）。
布局只有上游转录与静态走图，无 WireCaptured、无 ClientVerified；对局帧见下一节。

| 族 | Type | 实现 | 边界 | 文档 |
|---|---|---|---|---|
| `0x01` | `0x00C3` | `PvpChannelInfoDecoder` / `GamePvpChannelInfoCommandHandler` | 编码测试；客户端应答处理静态已核（High），待实机 | [0x00C3](game/client-to-server/0x00C3.md) |
| `0x01` | `0x0032` | `MakePvpRoomDecoder` / `GamePvpRoomCommandHandler` | 解码、帧序测试；成功无 CMD 待抓包 | [0x0032](game/client-to-server/0x0032.md) |
| `0x01` | `0x0033` | `EnterPvpRoomDecoder`；成功 `EnterPvpRoomAccepted` | 解码、帧序测试；待实机 | [0x0033](game/client-to-server/0x0033.md) |
| `0x01` | `0x0034` `0x0035` `0x0036` `0x003B` | 同一切片 | 解码、帧序测试；`0x0036` 只收 1 字节；待实机 | [0x0034](game/client-to-server/0x0034.md) |
| `0x00` NOTI | `0x0029` `0x002A` `0x002B` `0x002C` `0x002D` | `PvpRoomInfoMessage` 等五个编码器 | 编码测试与大厅增量累积=快照测试；待实机 | [NOTI-0x0029](game/server-to-client/NOTI-0x0029.md) |
| `0x01` / `0x00` NOTI | `0x000A` `0x000B` / `0x0007` type 2 | 组队 CMD 内分派；`PvpRoomInviteRequestMessage`（7 字节） | 命令测试；A21 只验证过 type 0 | [0x000A](game/client-to-server/0x000A.md) |

2026-11-25 普通与巅峰斗兽场（ClientStatic / PVF / CurrentImplementation）。共享入场请求 [0x020F](game/client-to-server/0x020F.md)，继续挑战复用 [0x0209](game/client-to-server/0x0209.md) 的末字节标志。大厅双模式状态见 [NOTI 0x0262](game/server-to-client/NOTI-0x0262.md)，奖励见 [NOTI 0x0263](game/server-to-client/NOTI-0x0263.md) 和 [CMD 0x0210](game/client-to-server/0x0210.md)。已实测入场、对局和大厅挑战进度；终局完整领奖及到账仍待实机。

CH81 入场页战斗力（ClientStatic / CurrentImplementation / ClientVerified）。A21 从 [NOTI 0x01F9](game/server-to-client/NOTI-0x01F9.md#a21-入场页战斗力) 的成员首个 `u32` 取得入场分数。普通匹配填正式 RP，巅峰王者战填正式 GP；用户已确认 CH81 VS 页双方显示正常。

## 2026-11-14 个人商店（#43，CurrentImplementation，开店与上架已实机抓包，其余待实机）

入口是驴子地摊：USERINFO 子类 0 里公会 u32 之后那个字节是个人商店许可（原记为 EventCharacter），置 1 后客户端出现开店入口。
八条 CMD 由 `Game/PrivateStore/` 切片的 `GamePrivateStoreCommandHandler` 处理，业务在 `PrivateStoreDomainService`（摊位与访客在内存，
上架物品在 `private_store_custody`，schema v8）。许可来自账户高级服务 8，或用人偶 2600471/2/3（1/2/3 格，上架时消耗，售款经邮件）；
无人偶最多 14 格，手续费 1%。卖家掉线后摊位作废，每分钟的任务把托管物品邮寄退回。
区域广播：开店 NOTI 0x4E、标题 0x51、关店 0x4F、剩余数量 0x53；新进区域者收 0x54 区内摊位列表。

| 族 | Type | 实现 | 边界 | 文档 |
|---|---|---|---|---|
| `0x01` | `0x0055` | `PrivateStoreCreateDecoder` | WireCaptured，解码测试 | [0x0055](game/client-to-server/0x0055.md) |
| `0x01` | `0x0057` | `PrivateStoreDisplayDecoder` | WireCaptured，解码与托管测试 | [0x0057](game/client-to-server/0x0057.md) |
| `0x01` | `0x0052` `0x0053` `0x0054` `0x0056` `0x0058` `0x0195` | 同一切片 | 70 与上游布局，待实机 | [0x0052](game/client-to-server/0x0052.md) |

## 2026-11-13 拍卖行与金币寄售（#324、#322，CurrentImplementation，待实机）

物品拍卖（市场字节 0）的九条 CMD 由 `Game/Auction/` 切片的 `GameAuctionCommandHandler` 统一处理，业务在拍卖行领域服务
`AuctionHouseDomainService`，族内约定（市场字节、`[1][pt]`／`[0][码][pt]` 应答、两种搜索都以 0x00BA 应答、168/151/159 字节记录与
117 字节物品显示）见 [拍卖族](patterns/flow-auction.md)。规则取 70（70Reference）：上限 10、24 小时、押金 10000（成交和流拍退、撤单不退）、
手续费 5%、加价不低于 5%、最高出价者只能买断、有出价也能撤单；自买按账号判断。所有交付经系统邮件，到期由每分钟的定时任务结算。
金币寄售（市场字节 1，#322）走同一切片与同一挂单表：档位物品 ID 定金额（17 档），一口价以点券计，费率按一口价对该档近 7 天
成交均价分档（<40% 拒、≤150% 5%、≤160% 30%、≤170% 40%、≤180% 50%、其余 95%，无成交时按每百万金 100 点券的参考价），每角色 3 笔、24 小时；
上架扣卖家金币，成交时买家扣点券、金币经邮件交付，卖家实得代币券装在代币券邮件里，领取时入账，撤单或到期金币经邮件退回。
布局只有上游转录，无 WireCaptured、无 ClientVerified。

| 族 | Type | 实现 | 边界 | 文档 |
|---|---|---|---|---|
| `0x01` | `0x00B6` | `AuctionAveragePriceDecoder` / `GameAuctionCommandHandler` | 编码测试；待实机 | [0x00B6](game/client-to-server/0x00B6.md) |
| `0x01` | `0x00B7` | `AuctionRegisterDecoder` / `GameAuctionCommandHandler` | 编码与托管测试；待实机 | [0x00B7](game/client-to-server/0x00B7.md) |
| `0x01` | `0x00B8` | `AuctionCancelDecoder` / `GameAuctionCommandHandler` | 待实机 | [0x00B8](game/client-to-server/0x00B8.md) |
| `0x01` | `0x00B9` | `AuctionBidDecoder` / `GameAuctionCommandHandler` | 编码测试；待实机 | [0x00B9](game/client-to-server/0x00B9.md) |
| `0x01` | `0x00BA` | `AuctionSearchByItemDecoder`；应答 `AuctionSearchResponse` | 编码测试；待实机 | [0x00BA](game/client-to-server/0x00BA.md) |
| `0x01` | `0x00BB` | `AuctionSearchByCriteriaDecoder`；应答 type 0x00BA | 待实机 | [0x00BB](game/client-to-server/0x00BB.md) |
| `0x01` | `0x00BC` | `AuctionMyListingsDecoder`；应答 `AuctionMyListingsResponse` | 编码测试；待实机 | [0x00BC](game/client-to-server/0x00BC.md) |
| `0x01` | `0x00BD` | `AuctionMyBidsDecoder`；应答 `AuctionMyBidsResponse` | 编码测试；待实机 | [0x00BD](game/client-to-server/0x00BD.md) |
| `0x01` | `0x014E` | `AuctionBuyPiecesDecoder`；应答 `AuctionBuyPiecesResponse` | 编码测试；待实机 | [0x014E](game/client-to-server/0x014E.md) |

## 2026-11-14 光环幻化栏开启（#327，CurrentImplementation，待实机）

[CMD0357](game/client-to-server/0x0357.md) `OPEN_AURA_SKIN_SLOT`：请求是扩展券 490700411 所在主背包格（i32），成功回 `01`，失败回 `00 码`（17 材料不足、18 已开启、1 其它）。服务端在一个事务里扣 1 张券并写 `characters.aura_skin_slot`，提交后发背包变化并重发 USERINFO subtype 1；开栏标志在 subtype 1 第 17 字节。客户端读取与回包分支为 ClientStatic，见协议页。

## 2026-11-13 冒险团按账号派生、通关加成与升级推送（CurrentImplementation，待实机）

冒险团等级与点数由冒险团领域服务按账号未删除角色的等级现算，不落库，规则取自 PVF `charactermanage.etc` 与 70（70Reference）。

- **发包取值**：
  - [USERINFO](game/server-to-client/NOTI-0x0002.md) 子类型 1 尾部写本账号的等级和点数；
  - 子类型 3 `+3` 写被查看角色所属账号的等级；
  - 子类型 2 头部两条路径统一写 0；
  - [0x01BA](game/client-to-server/0x01BA.md) 的应答和入场帧写 `01 等级 点数 00`。
- **通关加成**：非账号最高等级角色通关时，冒险团加成写入 [NOTI0023](game/server-to-client/NOTI-0x0023.md) i7（body+45）。领主之塔计入但不显示，受 110 万封顶；死亡之塔、迷妄之塔不加。
- **升级推送**：角色等级变化使冒险团升级、且账号在世界中时，推送 b−a 帧空 body 的 [NOTI01A0](game/server-to-client/NOTI-0x01A0.md)，每次等级变化最多推一次。
- **数据库**：schema v6 删除 `characters.manage_level`（合并时排在好友关系表 v5 之后）。
- **实机待验**：空 body。升级券、完成任务两条路径不会多加一级：静态分析表明子类型 1 不写客户端冒险团管理器（High）。选人界面会询问 0x01BA，应答按已登录账号取值（用户实测）。登录时的升级动画是客户端行为，详见 NOTI01A0 页。实机结果见 `Document/tasks/adventure-group/`。

## 2026-12-01 佣兵远征（#89，隔离候选本人派遣及提前召回已实机取证）

[0x01BA](game/client-to-server/0x01BA.md) 已核 A21 非空名单读取及客户端到期状态转换，已有抓包覆盖空名单。
[0x01BB](game/client-to-server/0x01BB.md) 已核派遣构包、成功应答读取及随机地区索引解析。A21 实机可打开佣兵页，
已捕获单行与全体出战提交当前角色、参照服返回拒绝的线序。用户确认本人应可出战，参照服拒绝作为实现差异记录。
[0x01B9](game/client-to-server/0x01B9.md) 已核提前召回和到期领取的请求用途及成功应答读取。
隔离参照服已取得本人派遣、重进、召回、到期领取和在线邮件提醒的实帧。
#89 的 JP86 候选接入持久派遣及系统邮件。自动 TCP 与 A21 实机均已验证，涵盖全体出战、重登计时、领取提示及在线邮件。
见 [#89 实机记录](../Document/tasks/a21-issue-89/user-test.md)。

## 2026-11-12 好友（#60，CurrentImplementation，待实机）

CurrentImplementation：`Game/UnitedFriend/` 切片。CMD 0x0122 按名加好友（uid 不读），成功回 `[1]`（含已是好友，不产生第二条），
已满 `[0][0x04]`、server≠1 `[0][0x07]`、不存在或已删除 `[0][0x15]`，加自己／畸形请求／不在世界中 `[0][0x01]`（客户端静默）；
CMD 0x0123 按名删好友，成功回 `[1]`，其余一律 `[0][0x15]`（AM-1）。成功后同一作业依序给发起者：加——全量 NOTI 0x0111、CMD 0x0078；
删——NOTI 0x0111 subcmd 2（目标名）、全量、CMD 0x0078；目标不收任何消息。列表在写入提交后的只读单元里构建。
共享帧与构建在 Game 层 `FriendFrames.cs`：`FriendListMessage`（subcmd 0）、`FriendRemovedMessage`（subcmd 2）、
`FriendPresenceMessage`（NOTI 0x0112）、`FriendListBuilder`、`FriendListRefresh`（全量后紧跟黑名单）。
全量条目 ch：好友在线填其所在频道号（同频道也填，AM-2），离线 0；server 恒为 1，bl 写 0，tail 写 0；名字为空或超 255 字节、
与前面条目重名、等级或转职超出一字节的条目跳过并记 Warning。选角进入批次中原空基线 0x0111 的位置改发真实全量，紧跟一帧 CMD 0x0078
（入场批次多一帧，见 [进入世界](patterns/world-entry.md)）。布局与客户端行为为 ClientStatic；无 WireCaptured 应答、无 ClientVerified。
观察者推送（Game 层 `FriendPresenceNotifications.cs`，受众一律是把该角色加为好友、且此刻在世界中的角色，按角色解析当前连接）：
选角入场发布之后发 NOTI 0x0112 上线（ch=所在频道号）；断线、回选人、选角顶替旧会话三条清理投递都在 1:1 离开通知之后发 0x0112 下线（ch=0）；
0x0112 的 bl 取接收者是否拉黑了对方。升级（`CharacterLevelChanged`）与转职／觉醒（新事件 `CharacterGrowTypeChanged`）经 LiveOnly 订阅、
按角色合并，给观察者发全量 0x0111 与 CMD 0x0078；删角色在同一写入单元清掉关系，提交后给在线观察者发 0x0111 subcmd 2、全量、CMD 0x0078。
频道跟随（2026-11-13）：CMD 0x0323 同在 `Game/UnitedFriend/` 切片。客户端打开按名字弹出的菜单就发 `[u8 server][dstr name]`，
服务端只读：目标在世界中回 `[1][1][dstr name≤49B][1][u8 ch]`（客户端只用最后的组号与频道号，在自己的频道目录里找频道再直接连过去），
不在、不存在或已删除回 `[0][100]`，畸形、server≠1、发起者不在世界中、频道号超 255 回 `[0][0]`。不要求好友关系，黑名单不拦，目标不收消息。
每条请求都回（客户端无超时）。ClientStatic；无 WireCaptured、无 ClientVerified。

| 族 | Type | 实现 | 边界 | 文档 |
|---|---|---|---|---|
| `0x01` | `0x0122` | `AddFriendDecoder` / `GameAddFriendCommandHandler` | 自动测试；待实机 | [0x0122](game/client-to-server/0x0122.md) |
| `0x01` CMD | `0x0122` | `AddFriendResponse` | 最大 body 2；自动编码验证 | [0x0122](game/client-to-server/0x0122.md) |
| `0x01` | `0x0123` | `DeleteFriendDecoder` / `GameDeleteFriendCommandHandler` | 自动测试；待实机 | [0x0123](game/client-to-server/0x0123.md) |
| `0x01` CMD | `0x0123` | `DeleteFriendResponse` | 最大 body 2；自动编码验证 | [0x0123](game/client-to-server/0x0123.md) |
| `0x01` | `0x0323` | `UserChannelDecoder` / `GameRequestUserChannelCommandHandler` | 自动测试；待实机 | [0x0323](game/client-to-server/0x0323.md) |
| `0x01` CMD | `0x0323` | `UserChannelResponse` | 最大 body 57；自动编码验证 | [0x0323](game/client-to-server/0x0323.md) |
| `0x00` NOTI | `0x0111` | `FriendListMessage`（subcmd 0）、`FriendRemovedMessage`（subcmd 2）、入场 `FriendListStateMessage` | 64 条时 subcmd 0 最大 body `8 + 64 × 273` = 17480；subcmd 2 单条最大 268；自动编码验证 | [NOTI-0x0111](game/server-to-client/NOTI-0x0111.md) |
| `0x00` NOTI | `0x0112` | `FriendPresenceMessage`（`FriendCameOnline`／`FriendWentOffline` 推送） | 最大 body 263；自动编码验证；上下线推送自动测试；待实机 | [NOTI-0x0112](game/server-to-client/NOTI-0x0112.md) |
| `0x01` CMD | `0x0078` | 入场 `BlacklistListStateMessage`（与 `BlacklistListResponse` 同一编码） | 64 条时最大 body 2370；入场序列测试 | [0x0078](game/client-to-server/0x0078.md) |

## 2026-11-12 黑名单（#60，CurrentImplementation，待实机）

CurrentImplementation：`Game/Blacklist/` 切片。CMD 0x0076 按名拉黑，成功回 `[1][目标当前名 dstr 1–255B]`，重复 74、
不存在或已删除 76、已满（64）78，拉黑自己／畸形请求／不在世界中回 0；CMD 0x0077 按名解除，成功回 `[1][名字 dstr 1–30B]`，
其余一律 `[0][75]`；CMD 0x0078 回 `[1][count:u8]` 加每条 `[name dstr 1–30B][年-1900][月 0 起][日]`，日期按服务器本地时区
换算加入时间，名字超 30 字节的条目跳过并记 Warning，不在世界中回空表。0x0078 不再是 UnansweredReports。列表应答
`BlacklistListResponse` 与构建 `BlacklistListBuilder` 在 Game 层 `BlacklistFrames.cs`，供好友全量之后补发复用。
布局与客户端行为为 ClientStatic（见各页「A21 客户端读取」）；无 WireCaptured、无 ClientVerified。

| 族 | Type | 实现 | 边界 | 文档 |
|---|---|---|---|---|
| `0x01` | `0x0076` | `RegisterBlacklistDecoder` / `GameRegisterBlacklistCommandHandler` | 自动测试；待实机 | [0x0076](game/client-to-server/0x0076.md) |
| `0x01` CMD | `0x0076` | `RegisterBlacklistResponse` | 最大 body 260；自动编码验证 | [0x0076](game/client-to-server/0x0076.md) |
| `0x01` | `0x0077` | `DeleteBlacklistDecoder` / `GameDeleteBlacklistCommandHandler` | 自动测试；待实机 | [0x0077](game/client-to-server/0x0077.md) |
| `0x01` CMD | `0x0077` | `DeleteBlacklistResponse` | 最大 body 35；自动编码验证 | [0x0077](game/client-to-server/0x0077.md) |
| `0x01` | `0x0078` | `BlacklistListDecoder`（不读 body） / `GameBlacklistListCommandHandler` | 自动测试；待实机 | [0x0078](game/client-to-server/0x0078.md) |
| `0x01` CMD | `0x0078` | `BlacklistListResponse` | 64 条时最大 body 2370；自动编码验证 | [0x0078](game/client-to-server/0x0078.md) |

## 2026-11-12 聊天单入口路由第一批（#61，CurrentImplementation，待实机）

CurrentImplementation：CMD 0x0011 一个入口按 mode 分流——区域 3/45/46、队伍 2/9 回推 NOTI 0x000C（含发言者，
因客户端发言后不本地显示，ClientStatic / Confirmed），私聊 1/7 用 NOTI 0x0041 只投给对方，频道喇叭 13 与服务器喇叭
11/12/57 扣物品后用 NOTI 0x0076，公会 6 用 NOTI 0x0041 发送带发言者名的消息，1:1 会话 43 用 NOTI 0x016F 只投会话对方（见下段）；其余 mode（含本地窗口的
33／37）回 `[0, 0x11]`，成功不回应答。布局均为 ClientStatic，0x0076 含义 High；已更正 0x0011 的 u32（喇叭槽位／
会话 id）。无 WireCaptured、无 ClientVerified；reason 0x11 的显示、私聊发送方那一行、喇叭数量显示待实机。

1:1 对话窗口（CurrentImplementation，待实机）：CMD 0x01A3 按名开会话，没有 CMD 应答，结果是推给双方的 NOTI 0x016A，名单
[对方, 自己]；客户端每条 0x016A 都新建窗口，所以已开会话不重发，目标不存在／离线／自己等情况一律不回帧。窗口内发言为
0x0011 mode 43（尾部 dstr 是发送者自己的名字，客户端本地回显），只投对方 NOTI 0x016F，任何失败静默、不回 0x0011。
关窗 CMD 0x01A5 或成员选中会话结束都会结束会话并给留守方发 NOTI 0x016E；CMD 0x01A6 接收后忽略。布局与客户端行为为
ClientStatic（Confirmed／High 分列各页）；70Reference 证实 70 未实现 1:1 对话。会话只在内存
（`ChatConversationDomainService`）。双方窗口、标题、焦点与回显待实机。

| 族 | Type | 实现 | 边界 | 文档 |
|---|---|---|---|---|
| `0x01` | `0x0011` | `SendChatDecoder` / `GameSendChatCommand` | 自动测试；待实机 | [0x0011](game/client-to-server/0x0011.md) |
| `0x01` CMD | `0x0011` | `SendChatRefusal`（仅拒绝时） | 自动编码验证 | [0x0011](game/client-to-server/0x0011.md) |
| `0x00` NOTI | `0x000C` | `ChatLineMessage` | 最大 body 263；自动编码验证 | [NOTI-0x000C](game/server-to-client/NOTI-0x000C.md) |
| `0x00` NOTI | `0x0041` | `WhisperMessage` | 最大 body 296；自动编码验证 | [NOTI-0x0041](game/server-to-client/NOTI-0x0041.md) |
| `0x00` NOTI | `0x0076` | `MegaphoneMessage` | 最大 body 554；自动编码验证 | [NOTI-0x0076](game/server-to-client/NOTI-0x0076.md) |
| `0x01` | `0x01A3` | `OpenConversationDecoder` / `GameOpenConversationCommandHandler` | 无 CMD 应答；失败不回帧；自动测试与真实 TCP；待实机 | [0x01A3](game/client-to-server/0x01A3.md) |
| `0x01` | `0x01A5` | `LeaveConversationDecoder` / `GameLeaveConversationCommandHandler` | 无应答；自动测试与真实 TCP；待实机 | [0x01A5](game/client-to-server/0x01A5.md) |
| `0x01` | `0x01A6` | `ConversationUserStateDecoder`（不读 body） | 接收后忽略；自动测试 | [0x01A6](game/client-to-server/0x01A6.md) |
| `0x00` NOTI | `0x016A` | `ConversationOpenedMessage` | 最大 body 268；自动编码验证；真实 TCP | [NOTI-0x016A](game/server-to-client/NOTI-0x016A.md) |
| `0x00` NOTI | `0x016E` | `ConversationLeftMessage` | 最大 body 135；自动编码验证；真实 TCP | [NOTI-0x016E](game/server-to-client/NOTI-0x016E.md) |
| `0x00` NOTI | `0x016F` | `ConversationMessage` | 最大 body 1162；自动编码验证；真实 TCP | [NOTI-0x016F](game/server-to-client/NOTI-0x016F.md) |

## 物品链接聊天（#419，CurrentImplementation，ClientVerified）

请求跟随 `0x0011` 前缀，由 A21 动态选择 `0x01A9` 并附计数与 140B 预览记录。服务端对当前普通背包装备作唯一匹配，生成链接名及有界公开预览。接收端使用原生本地预览。2026-11-29 用户确认同区、队伍、公会、私聊、喇叭、屏蔽和装备移出背包的行为符合预期。本轮没有归档 A21 原始帧。 [实机记录](../Document/tasks/a21-issue-419/user-test.md#2026-11-29-实机验收)

| 族 | Type | 实现 | 边界 | 文档 |
|---|---|---|---|---|
| `0x01` | `0x01A9` | `ItemLinkChatDecoder` / `GameItemLinkChatCommand` | 同区、队伍、私聊、公会、既有喇叭 | [0x01A9](game/client-to-server/0x01A9.md) |
| `0x01` CMD | `0x01A9` | `ItemLinkChatRefusal` | 仅拒绝，自动编码验证 | [0x01A9](game/client-to-server/0x01A9.md) |
| `0x00` NOTI | `0x0173` | `ItemLinkChatLine` | 同区、队伍，最大 body 684B | [0x0173](game/server-to-client/NOTI-0x0173.md) |
| `0x00` NOTI | `0x0174` | `NamedItemLinkChatLine` | 私聊、公会，最大 body 717B | [0x0174](game/server-to-client/NOTI-0x0174.md) |
| `0x00` NOTI | `0x0175` | `ItemLinkMegaphone` | 喇叭，最大 body 975B | [0x0175](game/server-to-client/NOTI-0x0175.md) |

## 2026-11-11 辅助装备／魔法石开槽任务（#308，ClientVerified）

任务 649/650 的 `[slot expansion]` 奖励此前只解析不消费，`ex_equip_slot_stat` 无写入；且
[USERINFO subtype 1](game/server-to-client/NOTI-0x0002.md) 把该字节写在 88B 属性块内，A21 读的是块后字节
（ClientStatic，VA `013E6370`）。现完成同事务开槽、提交后补发 subtype 1，并修正字节位置；
[FINISH_QUEST](game/client-to-server/0x0022.md) 保持 chain=0。老角色由 DbMigrate 3→4 补位。

## 龙跃武器成长与升星（#281）

CurrentImplementation：NOTI [01E1](game/server-to-client/NOTI-0x01E1.md) 成长值刷新、[01E2](game/server-to-client/NOTI-0x01E2.md) 换星／重置；
卷轴升星复用 #282 的 CMD 0x010F（龙跃券 2/3 的策略）。成长值存 ItemCore[74]、维持疲劳存 [76]（0x000E 读取路径 ClientStatic / Confirmed）。
有限 ClientVerified：用户 2026-11-07 实测击杀加成长值、1→3 星自动升星、3→4 星高级／初级卷轴及拒绝场景、重登一致；
每日衰减、4→7 星、组队未实测，无 WireCaptured。规则与证据见 [方案](../Document/tasks/dragon-weapon/research-and-design.md)、[实测](../Document/tasks/dragon-weapon/user-test.md)。

| 族 | Type | 实现 | 边界 | 文档 |
|---|---|---|---|---|
| `0x00` NOTI | `0x01E1` | `GrowthItemRenewNotice` | 有限实机；自动编码验证 | [NOTI-0x01E1](game/server-to-client/NOTI-0x01E1.md) |
| `0x00` NOTI | `0x01E2` | `GrowthItemChangeNotice` | 升星有限实机；reset 仅自动测试 | [NOTI-0x01E2](game/server-to-client/NOTI-0x01E2.md) |

## 2026-10-27 疯狂马戏团与天幕剧场取证

Content / ClientStatic：核定4103入口候选、4114关联声明，以及033F的4103调度状态控制气球20057可见；仅登记活动2226不足。
隔离代理明确标记注入033F开放状态后，用户确认气球显示、点击与正式图入场；C2S0024、0010已归档。
受控注入0282的`(4114,0)`后，用户确认凌凌实体、继续按钮及4114进入／通关；真实C2S继续流为
0048(2,0)→0048(1,0)→客户端0010(4114)，不采用上游(1,3)。0282第一字段在此路径提供后续目标，第二字段只验证零值兼容。
有限ClientVerified只覆盖上述受控条件；诊断注入不是原版S2C实帧。CurrentImplementation仍限关联内容读取，
正常概率抽样、一次性授权及正式次数／奖励规则未接入。强制开关已关闭，PVF原始50/50权重保留；对象直接点击未单测。见 [马戏团流程](patterns/flow-circus.md) 和
[任务状态](../Document/tasks/circus/README.md)。

## 巨龙系列实现与有限实机范围

CurrentImplementation：[0010](game/client-to-server/0x0010.md#巨龙候选路由) 增加巨龙领域路由，
既有选图、地图与任务进度消息承载投影。ClientStatic / Confirmed：
[001D](game/server-to-client/NOTI-0x001D.md#巨龙原生计时调用) 调用巨龙计时manager，ACT读取其状态；未引入新opcode。
普通3200两次真实完成报告的C2S002E及关联请求已[归档](patterns/data/traces/a21-giant-dragon-completion-20261027.md)，
不等于完整双向WireCaptured。用户已确认3200入场、怪物／走门及旧近似曲线数量；
恢复最终双阶段曲线后用户免除本轮复测，旧数量确认不覆盖最终曲线。8557实际扣料发票、其他变体、多人及跨日等仍未逐项验收。
worldmap98及任务20720–20735为用户授权的本服资源恢复。当前规则与限定验收见
[功能说明](../Document/tasks/giant-dragon/README.md)、[验证边界](../Document/tasks/giant-dragon/Verification.md)。

**ClientStatic / ContentStatic / CurrentImplementation / ClientVerified（部分）**。普通巨龙 [通关增益卡 NOTI 0268](game/server-to-client/NOTI-0x0268.md) 已接入本服规则。A21 单刷确认 3200 结晶 +100% 卡面和下局 Boss 结晶 9 → 18。双人实测确认组队 Buff 表现，Host 核实两席结算和共享结晶只生成一份。其余卡、三人和消费边界待实机。魔法石宝珠倍率需要 PVF 提供对应基础掉落。恢复入口与 20735 计时暂缓。见 [#167 后续](../Document/tasks/a21-issue-167/TaskContract.md)。

## 抓住安图妮候选（#500）

**ClientStatic / ContentStatic / CurrentImplementation**。普通推荐图复用 [开始 `0x0266`](game/server-to-client/NOTI-0x0266.md) 与 [进度、结果 `0x0267`](game/server-to-client/NOTI-0x0267.md)。服务端按本局抓捕及通关记录发邮件。客户端刷怪和 HUD 待实机。 [配置及验收步骤](../Document/tasks/a21-activity-500/user-test.md)

## 守护者祭坛实现与实机范围

CurrentImplementation / ClientStatic / 70Reference：入口4／10、0392–039A请求与响应、035B/C/D/0360/1/2通知已注册，独立玩法接入执行器、事务、持久化与结果回城。035E没有虚构推送，035F为原生测试路径，不作为常规流程依赖。没有完整WireCaptured；入口／大厅、首关简单／中等出怪与已测召唤已有有限ClientVerified，升级／设置初步正常和复活币显示正常有总体反馈，玩家接受原生死亡倒计时。分支、深层／生存、完整奖励与恢复等未逐项实测条件保留在[验收记录](../Document/tasks/guardian-altar/acceptance.md)。[流程](patterns/flow-guardian-altar.md)、[实现及验证](../Document/tasks/guardian-altar/README.md)。

| 族 | Type | 实现 | 边界 | 文档 |
|---|---|---|---|---|
| `0x01` | `0x0392` | GuardianAltar decoder / CMD | 入口／大厅有限实机；完整分支见协议页 | [0x0392](game/client-to-server/0x0392.md) |
| `0x01` CMD | `0x0392` | GuardianAltar response | 自动编码验证 | [0x0392](game/client-to-server/0x0392.md) |
| `0x01` | `0x0393` | GuardianAltar decoder / CMD | 升级／设置总体反馈；本分支未逐项验 | [0x0393](game/client-to-server/0x0393.md) |
| `0x01` CMD | `0x0393` | GuardianAltar response | 自动编码验证 | [0x0393](game/client-to-server/0x0393.md) |
| `0x01` | `0x0394` | GuardianAltar decoder / CMD | 升级／设置总体反馈；本分支未逐项验 | [0x0394](game/client-to-server/0x0394.md) |
| `0x01` CMD | `0x0394` | GuardianAltar response | 自动编码验证 | [0x0394](game/client-to-server/0x0394.md) |
| `0x01` | `0x0395` | GuardianAltar decoder / CMD | CurrentImplementation；待实机 | [0x0395](game/client-to-server/0x0395.md) |
| `0x01` CMD | `0x0395` | GuardianAltar response | 自动编码验证 | [0x0395](game/client-to-server/0x0395.md) |
| `0x01` | `0x0396` | GuardianAltar decoder / CMD | 已测召唤有限实机；变体未逐项验 | [0x0396](game/client-to-server/0x0396.md) |
| `0x01` CMD | `0x0396` | GuardianAltar response | 自动编码验证 | [0x0396](game/client-to-server/0x0396.md) |
| `0x01` | `0x0397` | GuardianAltar decoder / CMD | 升级／设置总体反馈；本分支未逐项验 | [0x0397](game/client-to-server/0x0397.md) |
| `0x01` CMD | `0x0397` | GuardianAltar response | 自动编码验证 | [0x0397](game/client-to-server/0x0397.md) |
| `0x01` | `0x0398` | GuardianAltar decoder / CMD | CurrentImplementation；待实机 | [0x0398](game/client-to-server/0x0398.md) |
| `0x01` CMD | `0x0398` | GuardianAltar response | 自动编码验证 | [0x0398](game/client-to-server/0x0398.md) |
| `0x01` | `0x0399` | GuardianAltar decoder / CMD | CurrentImplementation；待实机 | [0x0399](game/client-to-server/0x0399.md) |
| `0x01` CMD | `0x0399` | GuardianAltar response | 自动编码验证 | [0x0399](game/client-to-server/0x0399.md) |
| `0x01` | `0x039A` | GuardianAltar decoder / CMD | CurrentImplementation；待实机 | [0x039A](game/client-to-server/0x039A.md) |
| `0x01` CMD | `0x039A` | GuardianAltar response | 自动编码验证 | [0x039A](game/client-to-server/0x039A.md) |
| `0x00` NOTI | `0x035B` | GuardianAltar notification | 自动编码验证 | [0x035B](game/server-to-client/NOTI-0x035B.md) |
| `0x00` NOTI | `0x035C` | GuardianAltar notification | 自动编码验证 | [0x035C](game/server-to-client/NOTI-0x035C.md) |
| `0x00` NOTI | `0x035D` | GuardianAltar notification | 自动编码验证 | [0x035D](game/server-to-client/NOTI-0x035D.md) |
| `0x00` NOTI | `0x0360` | GuardianAltar notification | 自动编码验证 | [0x0360](game/server-to-client/NOTI-0x0360.md) |
| `0x00` NOTI | `0x0361` | GuardianAltar notification | 自动编码验证 | [0x0361](game/server-to-client/NOTI-0x0361.md) |
| `0x00` NOTI | `0x0362` | GuardianAltar notification | 自动编码验证 | [0x0362](game/server-to-client/NOTI-0x0362.md) |
## 遗忘之地退出与入口静态取证

| Command 族 | Type | 当前编码实现 | 证明边界 | 协议记录 |
|---|---|---|---|---|
| `0x00` NOTI | `0x025C` | `DungeonClearTimeLimitMessage` | 首次加载策略1200/原始1200；原10分钟及60秒自动结束有限已验，完整20分钟待验 | [0x025C](game/server-to-client/NOTI-0x025C.md) |
| `0x00` NOTI | `0x0264` | `DungeonFeverGaugeMessage` | 1字节绝对进度；增长／满条已有总体确认，精确时长与最新森林判定未复测 | [0x0264](game/server-to-client/NOTI-0x0264.md) |

ClientStatic / Confirmed：[CMD002A](game/client-to-server/0x002A.md#遗忘之地专用模块的退出构包)是遗忘之地专用模块的空体退出请求，受本地总结状态及一次发送标记控制。CurrentImplementation：DGN4000经世界图101原生选图进入专用探索与持久次数流程；首次加载025C发送当前策略1200/原始1200，第二字段用途仍为Unknown。有限ClientVerified：已安排的主玩法、热血总体表现、胶囊／变身／修理券、钥匙银箱、区域探索、本服产出及60秒到期总结／回城已有用户确认；总结展示不额外重复发奖。最新森林热血敌对判定修正未部署／复测，完整20分钟到期、正常次数／100疲劳加次／跨日、中断恢复与全部任务链未逐项验收。不增加完整WireCaptured或外推全部变体通过；详见[验收结果](../Document/tasks/forgotten-land/Human-Test.md)、[剩余清单](../Document/tasks/forgotten-land/Remaining-Acceptance.md)及[实现边界](../Document/tasks/forgotten-land/README.md)。

## 暗精灵遗迹专用流程（核心路径已获限定 A21 确认）

CurrentImplementation / ClientStatic：遗迹使用专用成绩、奖励和状态流程。宽度、静态锚点、上游参照及未裁定字段见[流程记录](patterns/flow-darkelf-ruins.md)。有限 ClientVerified 包括首次打开与重开星级、累计 2/3 显示，以及满足 3/3 后另行无复活二星通关升三星。守护者、组队、跨日／月、其他区域／曜日及异常恢复待原生采样，见 [#521 验收说明](../Document/tasks/a21-activity-521/README.md)。升星及装备概率采用[本服规则](../Document/tasks/darkelf-ruins/README.md)。

| 族 | Type | 名称/实现 | 当前证据 | 记录 |
|---|---|---|---|---|
| `0x01` | `0x032C` | LICENSE_DUNGEON_PLAY_RESULT C2S | ClientStatic / CurrentImplementation | [请求与响应](game/client-to-server/0x032C.md) |
| `0x01` CMD | `0x032C` | LICENSE_DUNGEON_PLAY_RESULT ACK | ClientStatic / CurrentImplementation | [请求与响应](game/client-to-server/0x032C.md) |
| `0x01` | `0x032D` | LICENSE_DUNGEON_REQUEST_REWARD C2S | ClientStatic / CurrentImplementation | [请求与响应](game/client-to-server/0x032D.md) |
| `0x01` CMD | `0x032D` | LICENSE_DUNGEON_REQUEST_REWARD ACK | ClientStatic / CurrentImplementation | [请求与响应](game/client-to-server/0x032D.md) |
| `0x01` CMD | `0x002E` | 遗迹旧成绩入口 ACK | CurrentImplementation | [遗迹分流](patterns/flow-darkelf-ruins.md) |
| `0x00` NOTI | `0x02F7` | CHARAC_DUNGEON_LICENSE_INFO | ClientStatic / CurrentImplementation | [共享星级](game/server-to-client/NOTI-0x02F7.md) |
| `0x00` NOTI | `0x02F8` | LICENSE_DUNGEON_DAY_INDEX_INFO | ClientStatic / CurrentImplementation | [日索引](game/server-to-client/NOTI-0x02F8.md) |
| `0x00` NOTI | `0x02F9` | LICENSE_DUNGEON_CLEAR_INFO | ClientStatic / CurrentImplementation | [结算](game/server-to-client/NOTI-0x02F9.md) |
| `0x00` NOTI | `0x02FA` | LICENSE_DUNGEON_SHOT_COUNT_INFO | ClientStatic / CurrentImplementation | [布尔状态](game/server-to-client/NOTI-0x02FA.md) |
| `0x00` NOTI | `0x02FB` | LICENSE_DUNGEON_INCOUNT_INFO | ClientStatic / CurrentImplementation | [剩余次数](game/server-to-client/NOTI-0x02FB.md) |
| `0x00` NOTI | `0x0073` | 遗迹 Boss 清场前导 | ClientStatic / CurrentImplementation | [前导](game/server-to-client/NOTI-0x0073.md) |

## 普通任务初始计数的表示边界

CurrentImplementation：[CMD001F](game/client-to-server/0x001F.md)成功响应仍携带u32初始trigger；声明的剩余量经统一构造器验证通道唯一及数量1～511，非法数量不再按九位掩码截断。称号／裂缝管理的目标不按普通任务语法解释；称号子类型13的消耗品限制和独立check count不属于该trigger。线级布局未变，不增加实帧或实机确认；[初始化规则及验证边界](../Document/QuestKillObjectiveParser-20261010.md)是本仓内容规则来源。

## 装扮期限投影的存储边界

CurrentImplementation：[NOTI000D](game/server-to-client/NOTI-0x000D.md)区分永久0、正数剩余秒与负数到期；存储的int.MaxValue按普通截止时刻编码，不再作为永久别名。期限计算和快照／增量／穿戴使用同一投影规则，详见[期限说明](../Document/Avatar-Permanent-20260909.md)。此项同步已有实现修复，不增加ClientVerified或新wire identity。

## 装扮属性调整与染色（#416）

**ClientStatic / CurrentImplementation**。[CMD 01CC](game/client-to-server/0x01CC.md) 按 PVF 验证选项，使用时只扣调整箱。用户实机确认高级箱保存了上衣选项，旧版提示框缺失所选属性。修正版库存扣除已核对，用户实机确认提示框显示新选项（**ClientVerified**）。[CMD 01F3](game/client-to-server/0x01F3.md) 本人染色与洗色 **ClientVerified**，旁观、重登和原始帧待补。两条路径更新原装扮实例，成功后投影库存绝对状态，已提交的同一物理请求重放只投影当前库存。[实机验收](../Document/tasks/a21-issue-416/user-test.md)

## 2026-10-20 循环任务客户端原生提交（核心流程已验收）

ClientStatic / High：已定位 [NOTI0105](game/server-to-client/NOTI-0x0105.md) 驱动循环看板目标检查及 C2S CMD0022 的入口。CurrentImplementation：循环清场发送 ready 通知；已达标时先同步完整已接任务进度，异步进度随后达标时按 023F → 0105 再检查。结算仍由客户端提交请求驱动，不恢复服务端代办完成/取消。2026-10-20 部署 `70d8ba9f` 后，用户确认结果符合预期，本轮原生自动提交及成功看板记为 ClientVerified / Confirmed；body 09 的来源仍为参照实现，不升级为官方 WireCaptured，也不代表全部边界分支已验收。[实现与验收](../Document/CycleQuestNativeSubmit-20261020.md)。


## 2026-10-20 幸运星与武器租赁

CurrentImplementation / ClientStatic Confirmed：CMD03CF租赁、CMD03D0金币购星接入原子结算与请求去重，使用22B正文14/18字段；完整NOTI03C1统一恢复账号余额与真实租赁模板/绝对到期时间。幸运星消耗品与适正通关入账共用账号领域服务。当前PVF上限400、10万金币/星、基础租价、24h租期，同模板原UID续租。2026-10-20用户明确确认本轮幸运星功能验收通过；后续租赁/续租等级限制已移除，穿戴仍按等级与霸王契约检查。见[功能规则与验收](../Document/LuckyStarRental.md)、[静态证据](patterns/data/probes/lucky-star-rental-20261020.md)、[03CF](game/client-to-server/0x03CF.md)、[03D0](game/client-to-server/0x03D0.md)。

## 2026-10-19 领主之塔（happy path已验收）

服务端接收解码日志 / Confirmed：[002D](game/client-to-server/0x002D.md#2026-10-19-原生走门误拒绝修复)原生首层走门为(255,255)，已清空3/3怪物；旧parity唯一目标校验误拒绝。CurrentImplementation现接受该专用标记，保留清层、队长、精确会话及单阶段推进。用户在修复版部署后确认领主塔happy path测试通过，原生换层随核心流程接受；不据此升级完整WireCaptured或全部分支/字段ClientVerified。[收尾与保留边界](../Document/LordTower-Closeout-20261019.md)。

CurrentImplementation / ClientStatic / 70Reference：受管2329通过[033F](game/server-to-client/NOTI-0x033F.md)投影content3505开放与关闭，未加69/75。专用[0333](game/server-to-client/NOTI-0x0333.md)8B（offset6练习0）、[0334](game/server-to-client/NOTI-0x0334.md)12+14M+18I、[0335](game/server-to-client/NOTI-0x0335.md)固定八成员组、[0336](game/server-to-client/NOTI-0x0336.md)1B已注册独立BossTowerInfo/Map/Reward/Continue切片；021F仍为卡片图鉴。0010/0025/0027/0028/0029/002B/[002D](game/client-to-server/0x002D.md)/[0048](game/client-to-server/0x0048.md)/000F/002A/0084及队伍/清理分流完成。002D成功仅0334，0025全员完成后001E；0048 btn0/1/2=重试/别图/回城，event2仅ACK，重试000F后0010才扣票。自动codec、handler及真实TouchSocket合成帧通过；它们不代表原生WireCaptured/ClientVerified。[实现与验证边界](../Document/LordTower-Implementation-20261019.md)。

## 每日首领塔活动（#533）

ClientStatic / Confirmed：[NOTI 0x0434](game/server-to-client/NOTI-0x0434.md) 的活动 `2295` 分支将次数和领取位写入界面 `0x353`。[CMD 0x04AE](game/client-to-server/0x04AE.md) 两处原生构包皆为 18B，偏移 14 的 `u32 0/1` 各对应一档领取按钮。CurrentImplementation：面板以推荐普通地下城 5、10 次为门槛，玩家手动领取邀请函到背包。首次完整通关寄碎片。ClientVerified（2026-12-05）：用户确认面板领取和通用物品获得提示。 [规则与验收](../Document/tasks/a21-activity-533/README.md)

## 2026-10-19 新·金角银角次数通知

ClientStatic / Confirmed：[NOTI042B](game/server-to-client/NOTI-0x042B.md)精确4B，`u16 goldUsed + u16 silverUsed`；当前PVF的4123绑定silver第二槽，上限3，客户端显示最大值减已用。CurrentImplementation：独立活动2332投影033F的content4123，入场原子持久扣次，选角/提交后/统一日切投影042B。不复用69/75，不新增真实帧或ClientVerified声明。[实现及验收清单](../Document/GoldSilverHorn-20261019.md)。

## 2026-10-19 常驻收集箱实现

CurrentImplementation：[03E5](game/client-to-server/0x03E5.md)–[03E8](game/client-to-server/0x03E8.md)已接线，03EB恢复所有系列及持久选择；0381保持独立固定兼容帧。PVF驱动系列，隐藏容器241保存完整原物，延期拒绝且不扣券，已提交重复请求恢复当前状态。实现、兼容边界及实机清单见[交付说明](../Document/CollectionBox-Implementation-20261019.md)。布局依据仍为ClientStatic；没有新增WireCaptured或ClientVerified。

## 2026-10-19 收集箱 A21 静态补证

ClientStatic / High：[03E5](game/client-to-server/0x03E5.md)选择单箱；[03E6](game/client-to-server/0x03E6.md)放入精确8B；[03E7](game/client-to-server/0x03E7.md)取出精确5B且无目标背包槽；[03E8](game/client-to-server/0x03E8.md)延期8B，成功完整体6B。[03EB](game/server-to-client/NOTI-0x03EB.md)为8+4n完整箱快照，偏移1非零会选择本帧箱并重应用，偏移6非零为永久有效。兼容0381仍独立保留。本节补证不构成抓包或ClientVerified；当前服务端实现见上一节，用户选择常驻的本服设计见[方案](../Document/CollectionBox-Design-20261019.md)。

## 2026-10-18 成长胶囊与爱之摩伽陀

CurrentImplementation：0404/0405/0406接入统一婚姻系统，03DF/03E0同步持有数、待领数及能量；加入推荐通关去重、离线赠送、重登恢复及重复请求绝对状态重放。CMD包含accepted:u8公共前缀，成功正文分别10/6/6B。3541使用夫妻两人原子准入及当前PVF双人门票/掉落，入口为格兰之森山麓。布局仍为ClientStatic，尚未新增ClientVerified。见[实现与验收](../Document/MarriageCapsules-LoveMagatha-20261018.md)。

## 2026-10-18 婚戒升级事件与静默恢复分离

CurrentImplementation：03F4 仅回复升级本人，03D1 仅通知在线配偶；选角、跨房、外观重建与重放用03D0恢复，不重发升级事件。ClientStatic / Confirmed：03D0婚戒等级是body[14]→mgr+0x70→人物+0x386，body[5]为另一个未知字段；已修正旧错误编码。用户反馈种树、浇水、升级戒指和婚房铺设正常，本轮提示与光标补丁待实机验收。见 [修复说明](../Document/HousingInteractionFix-20261018.md)。

## 2026-10-18 婚房、情侣仓库、爱情树与成长胶囊的静态边界

ClientStatic / Confirmed（结构），字段语义多为 High。C2S [03FD](game/client-to-server/0x03FD.md) 15B、[03FE](game/client-to-server/0x03FE.md) 28B、[03FF](game/client-to-server/0x03FF.md) 24B、[0400](game/client-to-server/0x0400.md)/[0401](game/client-to-server/0x0401.md) 20B、[03F4](game/client-to-server/0x03F4.md) 19B，业务字段从正文 +14 开始；[0402](game/client-to-server/0x0402.md)..[0406](game/client-to-server/0x0406.md) 正文为 0，推翻了机器区"0403 不能断言为空"的说法。
NOTI [03D8](game/server-to-client/NOTI-0x03D8.md) 的 13B 尾部是爱情树快照，与 [03DC](game/server-to-client/NOTI-0x03DC.md) 读法相同；6B 条目是家具槽加家具物品 ID。[03D9](game/server-to-client/NOTI-0x03D9.md) 是 40 格仓库快照，8+10n；[03DA](game/server-to-client/NOTI-0x03DA.md) 23B、[03DB](game/server-to-client/NOTI-0x03DB.md) 4+11n、[03DD](game/server-to-client/NOTI-0x03DD.md) 14B、[03DE](game/server-to-client/NOTI-0x03DE.md) 2+8n、[03DF](game/server-to-client/NOTI-0x03DF.md) 7B、[03E0](game/server-to-client/NOTI-0x03E0.md) 4B、[03D1](game/server-to-client/NOTI-0x03D1.md) 1B。
2026-10-18 追加 ClientStatic：原生婚房门沿用 CMD0024；出口 -101 在客户端还原入房前 town/area。家具直接写夫妻家具保管箱，未开放普通装备/材料共享仓库。CurrentImplementation：婚房私有实例、个人心意点、家具商店/保管箱/摆放、婚戒与重复树收获已实现；空房选角保留 204 零兼容体，非空状态使用 17+6n。CMD03FD/03F4 完整体为 6B，03FE/0400..0403 为 5B，03FF 为 1B，均包含通用 accepted 信封。树尾 i8 暂作已用次数，仍属 Hypothesis。成长胶囊本轮未实现。新增服务端测试通过，实机验收待用户。详见 [实施与验收](../Document/MarriageHousing-Implementation-20261018.md)、[定向补查](../Document/outputs/marriage-housing-implementation-20261018/wire/README.md)。

## 2026-10-17 NPC购买获得量补正

ClientStatic / Confirmed：[0015](game/client-to-server/0x0015.md)尾表按绝对库存覆盖，并非本次购买量；
首记录Data有库存增加及UI限购累计两种副作用。CurrentImplementation：移除错误尾表；堆叠商品先000E库存和获得播报，
再以Data=0确认，限购商品最后通过[02CC](game/client-to-server/0x02CC.md)恢复事务内累计计数。
协议与购买/商城/婚姻回归通过，补正后的原生购买提示待实机验收。

## 2026-10-17 婚礼本人站位补正

ClientStatic / Confirmed：0016对本机ID跳过坐标处理；[NOTI008A TELEPORT](game/server-to-client/NOTI-0x008A.md)
直接定位目标角色且不跳过本人。CurrentImplementation：婚礼开场以008A同步双方站位到本人及同区域观察者，
之后发送03D7；普通移动保留0016。自动化通过，双端效果待用户重测。

## 2026-10-17 婚礼六项补正

CurrentImplementation / ClientStatic Confirmed：礼炮00FB主命令结算身份补正；03D4/03CF/03D7姓名按新娘、新郎；开场先008A强制同步当前PVF坐标（替换实机发现不移动本人的0016）；03D0@6真实完成Unix秒/@10心意点持久恢复；03F3正文@43等级/@44职业纠正；新增[03F5请求](game/client-to-server/0x03F5.md)、[CMD03F5](game/server-to-client/CMD-0x03F5.md)、[NOTI03D3](game/server-to-client/NOTI-0x03D3.md)。旧生成NOTI-0x03F5名称不能作为CMD信封依据。自动化和当前PVF检查通过，原生本轮尚未验收。见[修复与验收](../Document/MarriageWeddingSixIssues-20261017.md)。


## 2026-10-17 普通婚礼修复（CurrentImplementation，待A21实机）

准备期保留回场上下文、原生文本保留补丁、持久终态清理队列、NPC商店空格、共享礼炮及祝词簿。关闭派送窗口不改变固定开场时刻。[实现与测试步骤](../Document/MarriageWeddingRepair-20261017.md)。

| cmd | type | 名称 | 证据状态 | 记录 |
|---|---|---|---|---|
| `0x01` | `0x03F8` | UPDATE_GUEST_COMMENT C2S | ClientStatic / CurrentImplementation | [请求](game/client-to-server/0x03F8.md) |
| `0x01` CMD | `0x03F8` | UPDATE_GUEST_COMMENT ACK | ClientStatic / CurrentImplementation | [回包](game/server-to-client/CMD-0x03F8.md) |
| `0x01` | `0x03F9` | DELETE_GUEST_COMMENT C2S | ClientStatic / CurrentImplementation | [请求](game/client-to-server/0x03F9.md) |
| `0x01` CMD | `0x03F9` | DELETE_GUEST_COMMENT ACK | ClientStatic / CurrentImplementation | [回包](game/server-to-client/CMD-0x03F9.md) |
| `0x01` | `0x03FA` | LOAD_GUEST_COMMENT C2S | ClientStatic / CurrentImplementation | [请求](game/client-to-server/0x03FA.md) |
| `0x01` CMD | `0x03FA` | LOAD_GUEST_COMMENT ACK | ClientStatic / CurrentImplementation | [回包](game/server-to-client/CMD-0x03FA.md) |
| `0x01` | `0x00FB` | USE_SHARED_EFFECT C2S | ClientStatic / CurrentImplementation | [请求](game/client-to-server/0x00FB.md) |
| `0x01` CMD | `0x00FB` | USE_SHARED_EFFECT ACK | ClientStatic / CurrentImplementation | [回包](game/server-to-client/CMD-0x00FB.md) |
| `0x00` NOTI | `0x00DB` | SHARED_EFFECT | ClientStatic / CurrentImplementation | [通知](game/server-to-client/NOTI-0x00DB.md) |


## 2026-10-16 普通婚礼完整流程（待双端实机）

CurrentImplementation：普通预约确认后，同一事务扣申请者50万、保存双方位置及入场许可，提交后双端自动入教堂；03D4为个人请柬额度及固定开场时刻，重登不续时。03F6派送、03F2礼金、03F7宾客入场已接；到点双方在场则幂等结算婚姻、邮件奖励/礼金/宾客回礼，03D7启动原生动画、03D0阶段4恢复已婚；缺席取消退款并移出教堂。协议及自动化通过不能代替ClientVerified。[流程与测试](../Document/MarriageWeddingFlow-20261016.md)、[客户端证据](../Document/MarriageChurchEntryEvidence-20261016.md)。

| cmd | type | 名称 | 证据状态 | 记录 |
|---|---|---|---|---|
| `0x01` | `0x03F7` | WEDDING_ENTER_CEREMONY C2S | ClientStatic / CurrentImplementation | [请求](game/client-to-server/0x03F7.md) |
| `0x01` CMD | `0x03F7` | WEDDING_ENTER_CEREMONY | ClientStatic / CurrentImplementation | [回包](game/server-to-client/CMD-0x03F7.md) |
| `0x01` | `0x03F6` | WEDDING_SEND_LETTER C2S | ClientStatic / CurrentImplementation | [请求](game/client-to-server/0x03F6.md) |
| `0x01` CMD | `0x03F6` | WEDDING_SEND_LETTER | ClientStatic / CurrentImplementation | [回包](game/server-to-client/CMD-0x03F6.md) |
| `0x01` | `0x03F2` | WEDDING_MONEY_GIFT C2S | ClientStatic / CurrentImplementation | [请求](game/client-to-server/0x03F2.md) |
| `0x01` CMD | `0x03F2` | WEDDING_MONEY_GIFT | ClientStatic / CurrentImplementation | [回包](game/server-to-client/CMD-0x03F2.md) |
| `0x00` NOTI | `0x03D4` | WEDDING_CEREMONY | ClientStatic / CurrentImplementation | [通知](game/server-to-client/NOTI-0x03D4.md) |
| `0x00` NOTI | `0x03CF` | WEDDING_AVATAR | ClientStatic / CurrentImplementation | [通知](game/server-to-client/NOTI-0x03CF.md) |
| `0x00` NOTI | `0x03D5` | WEDDING_LETTER | ClientStatic / CurrentImplementation | [通知](game/server-to-client/NOTI-0x03D5.md) |
| `0x00` NOTI | `0x03D6` | WEDDING_INVITED_GUESTS | ClientStatic / CurrentImplementation | [通知](game/server-to-client/NOTI-0x03D6.md) |
| `0x00` NOTI | `0x03D7` | WEDDING_BEGIN | ClientStatic / CurrentImplementation | [通知](game/server-to-client/NOTI-0x03D7.md) |

## 2026-10-16 普通婚礼预约与客户端自动拒绝

CurrentImplementation：03F0/03F1 action2接普通档预约，03CD第9字节为tier；独立持久预约，接受后双端03D0阶段2及重登恢复仍属于实现范围，不代表仪式完成。此为先前预约阶段范围；本轮普通档完整流程见上节，未实现婚姻道具仍拒绝且不误耗。详见[预约实现边界](../Document/MarriageReservation-20261016.md)。

有限范围ClientVerified：用户报告普通档手动拒绝、接受正常。上一版客户端路由补丁已由日志观察到自动outcome2答复；当前统一补丁将婚礼自动超时改发普通拒绝outcome1，邀请方走与手动点“否”相同的文本分支，接收方保留本地超时提示。用户已确认自动超时后邀请方正常显示被拒绝、等待窗口关闭，提升为该路径有限范围ClientVerified；未扩大为完整WireCaptured。[流程、协议链接与证据矩阵](patterns/flow-marriage-proposal.md)、[字节和日志补证](../Document/MarriageTimeoutProtocolEvidence-20261016.md)。

## 2026-10-16 组队申请方向与副本选择主机槽位（CurrentImplementation，待实机）

[000A](game/client-to-server/0x000A.md)补无队请求者申请加入现有队长，复用0007通知与000B答复，实际新成员和批准者分离，保留原队伍/队长/槽位。副本选择前奏[001A](game/server-to-client/NOTI-0x001A.md)由固定0改读当前队长slot，修正继任队长在slot1、新成员复用slot0时聊天与名册不一致。既有ClientVerified范围不自动扩大到本轮新方向或跨流程矩阵。[状态链报告](../Document/PartyStateAudit-20261016.md)。

## 2026-10-16 订婚状态、对象资料与婚前任务（CurrentImplementation，待实机）

12:32原生登录崩溃定位于03F3空外观槽写0；已补正为-1，保持98B正文，见[故障证据](../Document/MarriageEngagementCrashFix-20261016.md)。修复后原生登录待复测。

接受后双端推03D0持久订婚快照并刷新可接任务；选角/重登复用同一事实。补接客户端状态更新自动触发的03F3查询，成功正文98B，固定13个装备模板；只读自己的绑定对象，允许对象离线。阶段1为本期Engaged初始策略，不代表婚礼完成。20737/20738按当前PVF及绑定资格开放，试炼使用服务端确认的双方普通图Boss房清场、按run去重，材料任务复用通用扣物发奖。详见[实现与证据边界](../Document/MarriageEngagement-20261016.md)。

| 族 | Type | 名称/实现 | 当前证据 | 记录 |
|---|---|---|---|---|
| `0x01` | `0x03F3` | WEDDING_CHARAC C2S | ClientStatic / CurrentImplementation | [请求](game/client-to-server/0x03F3.md) |
| `0x01` CMD | `0x03F3` | WEDDING_CHARAC | ClientStatic / CurrentImplementation | [回包](game/server-to-client/CMD-0x03F3.md) |
| `0x00` NOTI | `0x03D0` | WEDDING_INFO | ClientStatic / CurrentImplementation | [通知](game/server-to-client/NOTI-0x03D0.md) |

用户已确认前一步双端求婚、拒绝、接受及订婚成功提示，服务端日志和SQLite吻合；这不覆盖本节新增菜单、任务、重登与对象资料的可见验收，也不等于完整实帧归档。以下同日静态调查段为当时快照，已由上文与对应人工协议区更新实现状态。

## 2026-10-16 原生求婚与答复（正常路径有限范围ClientVerified）

action1求婚、接受、拒绝与客户端超时已接入；action2婚礼预约见上节。请求正文21/22B（业务字段从正文+14开始），CMD正文12/13B，NOTI正文11/12B；outcome0接受、1拒绝、2超时取消。用户确认双端求婚、拒绝、接受与订婚成功提示，属于有限范围ClientVerified；不覆盖自动超时、完整正文归档或完整婚姻系统。SQLite订婚、关系唯一性与会话保护为CurrentImplementation；03D8现为204零空婚房兼容，不从旧彩票数据构造非空体。

| 族 | Type | 名称/实现 | 当前证据 | 记录 |
|---|---|---|---|---|
| `0x01` | `0x03F0` | WEDDING_REQUEST C2S | ClientStatic / CurrentImplementation | [请求](game/client-to-server/0x03F0.md) |
| `0x01` | `0x03F1` | WEDDING_RESPONSE C2S | ClientStatic / CurrentImplementation | [请求](game/client-to-server/0x03F1.md) |
| `0x01` CMD | `0x03F0` | WEDDING_REQUEST | ClientStatic / CurrentImplementation，C2S与S2C | [请求](game/client-to-server/0x03F0.md)、[回包](game/server-to-client/CMD-0x03F0.md) |
| `0x01` CMD | `0x03F1` | WEDDING_RESPONSE | ClientStatic / CurrentImplementation，C2S与S2C | [请求](game/client-to-server/0x03F1.md)、[回包](game/server-to-client/CMD-0x03F1.md) |
| `0x00` NOTI | `0x03CD` | WEDDING_REQUEST | ClientStatic / CurrentImplementation | [通知](game/server-to-client/NOTI-0x03CD.md) |
| `0x00` NOTI | `0x03CE` | WEDDING_RESPONSE | ClientStatic / CurrentImplementation | [通知](game/server-to-client/NOTI-0x03CE.md) |

## 2026-10-16 婚姻后续协议的静态边界

[03F7](game/client-to-server/0x03F7.md)正文23B、业务字段从+14开始；不能从原生结构再减去外层14B头。普通新人进入教堂已接入（见上节），原生双端入场待验收；来宾、仪式开始/结算已另接入CurrentImplementation（见本轮完整流程），仍不能由预约验收推定新流程已实机通过。

[NOTI03D8](game/server-to-client/NOTI-0x03D8.md)客户端读取 `u32 count + count×(u16+u32) + 13B tail`，消费17+6n；当前204零只用于空态兼容，不证明非空旧彩票语义。早期调查的“尚未修改发送路径”已不代表当前实现，历史推导见[一期调查](../Document/MarriagePhase1Research-20261016.md)。

## 2026-10-14 角色列表与登录外貌归一（CurrentImplementation，待实机验收）

角色页与登录Roster共用编码，A21尾部offset24与世界subtype0/0165共用显隐定义；修正固定0覆盖关闭设置，人物候选/最终计算与所有消费路径归一。见[职责与静态依据](../Document/CharacterAppearance-20261014.md)。

## 2026-11-18 A21 第二技能页状态（CurrentImplementation，ClientVerified）

[USERINFO](game/server-to-client/NOTI-0x0002.md) 子类型 0 的 64 字节尾部 `+61` 和子类型 1 使用同一技能页投影。包级测试验证锁定 `0xFF`、当前第 1 页 `0` 和当前第 2 页 `1`。A21 的 [切页请求 0x0104](game/client-to-server/0x0104.md) 在 CH11 和 CH50 都采得 5 字节请求。Client-01 在 CH11 切页通过。CH50 旧服回应失败，修正版保存独立决斗活动页，实机成功复验待补。

## 2026-10-14 职业外观与显示设置（CurrentImplementation，待实机验收）

[USERINFO subtype0](game/server-to-client/NOTI-0x0002.md)尾部+47不再固定写0，修复职业进阶在线刷新关闭特效。主设置00C5 blob仍为三项显示选项唯一真源，以只读视图解释槽1／55／74；保存变化提交后经EventBus投影[0165](game/server-to-client/NOTI-0x0165.md)，本人与当前同场景成员同步。登录、公开外观和完整角色状态同源，不改写旧user_state_bits、不新增数据库字段。[证据、结构与验收边界](../Document/CareerAppearanceVisibility-20261014.md)。

## 2026-10-14 大会APC编号与黑龙次数（CurrentImplementation，待实机验收）

[0183](game/server-to-client/NOTI-0x0183.md)的actorId独立于round；大会APC与玩家共用客户端类别0x111，原固定1..4使WireUserId=2的玩家第二轮重号。现开局生成避开玩家的四个唯一编号，并统一用于Cell、任务掉落与死亡门控。黑龙每日上限从PVF读取为9，经统一门禁、UsageQuota及EventBus持久化和[0227](game/server-to-client/NOTI-0x0227.md)投影；登录、完整角色状态及跨日刷新同源，无数据库结构变更。[修复证据及验收项](../Document/TournamentApcAndQuotaFix-20261014.md)。

## 2026-10-13 无尽／极限祭坛（CurrentImplementation，待实机验收）

DGN11006/11007由两个独立领域服务管理，复用凭证消费、UsageQuota、动态Cell与死亡事务。入场D4→D3→加载0025→CMD0102→D7/D2波次；极限0129/013D选择；最终D0→D1→经验/ITEMLIST，0048退出。D3为u32 mapId/15B；D1为四组8B行；D2尾u16为(tail==0)清房许可，非毫秒，人工区覆盖旧推断。不发送错误0104[0]退出就绪包。

每日各3次。PVF时段表空、70样本开放检查已patch恒通过，按用户查证优先授权默认全天，可配置OpeningWindows，不宣称原生日程已闭合。无尽真实PVF金币分档，不扣疲劳。历史最佳尚未持久化。没有本轮WireCaptured/ClientVerified。[契约](../Document/tasks/altar-dungeons/TaskContract.md)、[来源、协议顺序与测试清单](../Document/tasks/altar-dungeons/research-and-implementation.md)。

次数修复：NOTI0002 subtype1与[0227](game/server-to-client/NOTI-0x0227.md)共享角色次数缓存，完整角色状态已改读UsageQuota，避免旧默认3覆盖真实剩余。祭坛主动放弃/全灭按70参考免新增虚弱，保留既有虚弱；[0021](game/server-to-client/NOTI-0x0021.md)。两项修复为CurrentImplementation，待用户实机确认。

## 2026-10-11 黄龙／青龙大会一期（CurrentImplementation，待实机验收）

DGN120／121／122以独立大会领域服务复用统一门禁、单Cell四轮和死亡事务。入场[0183](game/server-to-client/NOTI-0x0183.md)260B＋[0184](game/server-to-client/NOTI-0x0184.md)15B替代普通地图包；客户端本地换轮，服务端按当前actor门控。四胜或死亡复活窗口超时发送[0185](game/server-to-client/NOTI-0x0185.md)，[CMD01CA](game/client-to-server/0x01CA.md)启动翻牌、[CMD01CB](game/client-to-server/0x01CB.md)每行一次选牌。单人自动补选窗口为1秒，后台每50ms检查，以适配客户端1500ms的可见初始化状态；不承诺高延迟下的显示。角色经验/金币、曲玉派发与领取标记同事务；满包邮寄。

静态字段已与当前上游交叉核对，旧0183自动平坦表由人工区显式校正。三大会配置与奖励分别读取自身PVF；黑龙122使用44个APC候选、难度0、无门票及不耗疲劳，任务掉落经通用预生成/死亡结算；祭坛使用独立实现。黑龙与二觉尚无新增WireCaptured或ClientVerified。[黑龙与二觉说明](../Document/BlackDragonAndSecondAwakening-20261013.md)。[契约、计划与研究](../Document/tasks/yellow-dragon-tournament/TaskContract.md)、[自动翻牌修复及青龙接入证据](../Document/outputs/tournament-autoflip-awakening-20261011.md)。

## 2026-10-11 装备/时装钻孔镶嵌（开孔一期接受，镶嵌待实测）

[037A](game/client-to-server/0x037A.md)/[00CE](game/client-to-server/0x00CE.md)开孔、[0379](game/client-to-server/0x0379.md)/[00C9](game/client-to-server/0x00C9.md)镶嵌已接独立领域服务与装备/时装实例。请求分别为8B、8B、7+n×7B、8+n×7B；0379自动区的前导列表字节已被客户端分支证据推翻，人工区为当前结论。成功开孔ACK只含两个u16并本地扣一；成功镶嵌ACK含材料槽/绝对剩余量，不含目标模板ID。首次ACK先于权威NOTI000E，事务失败不消耗、重放不重扣。孔色/布局来自PVF，时装通用投影限3孔；[说明](../Document/EquipmentSockets-20261011.md)。用户2026-10-11接受当前开孔功能一期，直接实机确认7421装扮开孔及说明正常，00CE正常路径记有限范围ClientVerified；无新增归档实帧，不提升逐字段线级证据。037A未单独补录实帧；镶嵌、替换、合成/转换和未测变体继续由[#53](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/53)跟踪。

## 已接受的制作、品级与合成正常路径

[CMD0051](game/client-to-server/0x0051.md)基础品级调级已实现，尚未单独补录明确实机接受反馈。[CMD01C8](game/client-to-server/0x01C8.md)魔法封印指定词条品级调整，用户确认所测试happy path可用；[CMD0313](game/client-to-server/0x0313.md)史诗制作已确认成功且成本消耗；[CMD0063](game/client-to-server/0x0063.md)已实际合出稀有透明装扮。其中01C8、0313、0063已确认的正常路径记有限范围ClientVerified，不将未测箱子/合成器变体、失败、重放、耗尽或重登矩阵一并升级为实机通过；没有新增逐字段归档帧。循环、镜像、异界沿各自验收文档的接受范围；[电梯00FE](game/server-to-client/NOTI-0x00FE.md)正常停梯/坠落分支继续HumanPending。

## 2026-10-10 融合异界单人基础可玩一期接受

异界继续使用 [CMD0010](game/client-to-server/0x0010.md)，CMD 业务层按 PVF 的 [dimension dungeon] 分流独立领域服务；不只按7100硬编码。
成功准备后 DirectAsync 更新持久化 UsageQuota，失败及事务回滚不扣；[NOTI0326](game/server-to-client/NOTI-0x0326.md)
投影普通/额外剩余次数，登录及每日周期切换刷新。装备使用全职业去重池、难度类别权重、精英概率与Boss基础/追加掉落，翻牌亦取消职业锁池；数值为本服策略，非原生概率。
一期部署代码为 fa7acdee，用户接受已测试单人基础可玩一期与跨职业掉落表现（有限范围 ClientVerified）。耗尽、日切、多人及全部地图各自仍待逐项实机。
抗魔不足削属性按用户观察归客户端行为，本期不重复实现服务端削属性；准确公式仍未闭合。
专属机关由 [#145](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/145) 延期追踪。[2026-11-29 采样准备](../Document/tasks/a21-issue-145/EvidenceAndSampling.md)复核了三套 PVF 与一期盘点，列出哥布林碉堡、虚无箱子/地板和米歇尔的逐房样本。
[NOTI0222](game/server-to-client/NOTI-0x0222.md#2026-11-29-a21-标志及-dgn3524-选图路径) 的 A21 handler 读取一字节并写入布尔状态，已定位的读取分支关联 DGN3524「异次元攻坚战」选图（ClientStatic）。实际线长与发送时点待取证，普通异界房间机关尚无适用证据。
[实现](../Document/DimensionDungeon-20261010.md)、[掉落策略](../Document/DimensionDungeonDropPolicy-20261010.md)、[验收与机制边界](../Document/DimensionDungeonCloseout-20261010.md)。#74/#54继续开放。

## 2026-10-10 镜像阿拉德（CurrentImplementation，未部署）

[CMD02B6](game/client-to-server/0x02B6.md)按8字节历史地下城/镜像任务配对接入独立入口；失败使用[专用响应](game/server-to-client/CMD-0x02B6.md)错误表，成功走[0278本局任务推送](game/server-to-client/NOTI-0x0278.md)及共用加载，不重复发送成功ACK。独立场次任务支持真实PVF候选目标，奖励和每日次数同事务；离场事实经 EventBus Reliable 订阅清理，通知消费时读取当前快照。普通 Quest 保持既有流程，仅必要刷新合并当前镜像任务。请求已有原始body运行日志，回包/交互依据 ClientStatic；未记作ClientVerified。[任务结果与边界](../Document/tasks/mirror-arad-entry-20261010/spec-result.md)。


## 2026-10-10 循环地下城单人阶段接受

[CMD0308请求](game/client-to-server/0x0308.md)为8B地图/任务对；[响应](game/server-to-client/CMD-0x0308.md)为成功9B或失败1B。
客户端据此继续CMD001F接取、CMD0010入场，服务端准备不接任务、不扣消耗。难度按请求取本图最近已解锁档位；再次挑战允许同循环区域的旧定向选择重新绑定。
[NOTI0023](game/server-to-client/NOTI-0x0023.md)逐怪列表使用房间怪物序号及个人已发放Base，结算不重复发奖；named独立×3与类别倍率叠乘，通关经验公式不变。

用户确认经验播报符合预期，并接受已测试单人主线一圈（有限范围ClientVerified）；没有新增逐字段原始包、全区域、组队或完整异常矩阵证据。
[完整协议流](patterns/flow-cycle-dungeon.md)、[验收及未完成范围](../Document/CycleDungeonCloseout-20261010.md)。#68保留OPEN追踪原多人/异常范围；#119续关不等同循环重试。

## 2026-10-09 普通/黄金装扮合成（CurrentImplementation，实机待测）

[CMD0063请求](game/client-to-server/0x0063.md)固定22B，点击合成器仅本地打开UI，确认才结算；独立领域/规则服务按职业、同部位、普通/高级档、合法目标/属性及21/899材料校验。当前PVF驱动三档概率和黄金加成，主高级产物+概率稀有赠送为本次兼容策略，不称原生概率。永久、未镶嵌材料的消费与新实例同事务；[成功响应](game/server-to-client/CMD-0x0063.md)含扣量与两结果，空模板不带附加块；首次不重复NOTI增量，重放先零扣量恢复ACK再权威库存快照。客户端/PVF未变更，玩家可见闭环待验收。
## 2026-10-09 魔法封印词条品级（CurrentImplementation，实机待测）

[CMD01C8](game/client-to-server/0x01C8.md)按A21三u16（目标槽、材料槽、指定词条序号）接入独立切片。70Reference确认只改所选词条品级，两品质字节同值，保留类型/其他词条/基础品级种子；真实PVF决定概率与不可调整名单。扣一箱与装备变化同事务；NOTI000E先刷新装备及材料，再回[单字节成功ACK](game/server-to-client/CMD-0x01C8.md)，失败00+原因。通过真实PVF、事务、重放及TCP检查；不修改客户端。尚待实机验证。

## 2026-10-09 装备品级调级箱（CurrentImplementation，实机待测）

[CMD0051请求](game/client-to-server/0x0051.md)按70Reference的目标槽/模板ID/材料槽接入。A21 ClientStatic确认[成功响应](game/server-to-client/CMD-0x0051.md)为成功信封、材料槽u16、剩余数量u32、操作类型u16=2，共9字节；之后以NOTI000E更新目标装备。扣一个箱子与重抽种子同事务，已有属性及身份保持，重复请求不重扣。普通装备生成的随机种子生产器统一并排除五个固定属性种子；不改旧装备、不改已公布的地面掉落种子。请求未采到A21实帧，UI与文案待用户验证；封蜡未实现。

## 2026-10-09 史诗图鉴制作（服务端已实现，实机待测）

[CMD0313 EPIC_BOOK_MAKE_ITEM](game/client-to-server/0x0313.md)：1123 点击“普拉塔尼的黄金石”制作，服务端入口 seq41 / body D4DD0600，对应 u32 小端装备 ID450004。请求字段为 WireCaptured / Confirmed；已接入领域事务：真实PVF配方、账号碎片与携带/共享材料扣除、独立装备生成；成功CMD0313 body01后，EventService按0465余额、000E物品及空槽投影。回包结构为ClientStatic，服务端为CurrentImplementation；成功闭环仍待ClientVerified。NOTI0313 属于另一协议族，不作为本 CMD 的响应。

## 2026-10-09 成就与称号簿（配套0200，用户验收通过）

[019C](game/client-to-server/0x019C.md)/[019D](game/client-to-server/0x019D.md)分别处理取消/佩戴和真实存取。称号簿保留原件，装备位13使用镜像；CMD确认释放请求等待，提交后经EventService投影0002装备/外观和静默[0166](game/server-to-client/NOTI-0x0166.md)。首次真实解锁才发送[0168](game/server-to-client/NOTI-0x0168.md)。0200读取自定义TBM1尾部，按精确书来源显示“装备中”；取消不搬书原件，不用000E制造获得提示。`grade=achievement`走受理任务正式完成，`grade=title`走被动条件，登录固定条件核对与只读查询分开。

用户于2026-10-09接受当前称号系统，玩家可见闭环记为ClientVerified（配套0200）；原生未知字段、冷启动和长时稳定性不扩大验收。流程、字段与证据边界见[协议流程](../Document/AchievementTitleBookFlow-20261009.md)，风险见[ClientHack #1](https://github.com/Gloria-GK-406/DNF-JP-86-ClientHack/issues/1)。历史隐藏原件、space=18+category和000E回填均已淘汰：前者造成消失，绕过ACK造成pending未释放，回填触发获得提示；相关取证保留在带日期的修复记录中。

## 2026-10-07 EXIT 与切频道

[CMD0003](game/client-to-server/0x0003.md) 改为纯协议成功 ACK，不再撤销登录凭据；断线后使用既有 300 秒重连宽限，新连接交接和密码重新登录失效规则保留。实际切频道日志已定位 EXIT 后的新 LOGIN `ticket_rejected`；Host 回归覆盖先 EXIT 再登录 CH100 与切回普通频道。用户已确认普通频道与CH100切换验收通过；该切换行为为ClientVerified，其他恢复边界仍按自动化证据区分。

## 2026-10-07 升级券

[CMD01A2](game/client-to-server/0x01A2.md) 已接入升级券领域服务：PVF 等级范围/升级幅度/模式限制，真实背包扣券与角色 SetLevel、旧主线清理同事务，提交后更新背包、经验点数、任务和技能。请求 `05 00 00` 已观察。首次部署使用原生非零分支，用户反馈升级后弹旧活动窗口；补追确认该分支在等级 >=60 时显示窗口 0x191，当前业务成功改为上游同样的 `00 00` 静默回执，并由 NOTI 同步状态。请求为 WireCaptured，修正为 ClientStatic + CurrentImplementation，修正后 UI 待实机验收。见[说明与验证](../Document/level-up-ticket-20261007.md)。

## 2026-10-07 深渊缺票拒绝修正

[CMD0010](game/client-to-server/0x0010.md) 的 `MissingHellTicket` 使用 A21 深渊专用码 `0x1B`，不再沿用普通材料不足 `0x11`。客户端分支与文案为 ClientStatic / Confirmed；回归覆盖拒绝帧和重试意图，修正后的控件恢复仍待实机验收。

## 2026-11-28 随机深渊前置取证（#140）

**ClientStatic / CurrentImplementation。** [NOTI 00CF](game/server-to-client/NOTI-0x00CF.md#a21-队伍深渊关注度)、[NOTI 001B](game/server-to-client/NOTI-0x001B.md#a21-深渊关注度初始投影) 和 [NOTI 0023](game/server-to-client/NOTI-0x0023.md#a21-通关结算深渊关注度) 投影同一队伍关注度。客户端侧人数 ≤1 时清零。普通深渊界面低于 PVF 门槛 63 时显示「无」。生产路由按已批准的 JP86 规则在普通准入上判定随机命中，并沿用 [NOTI 001C](game/server-to-client/NOTI-0x001C.md#a21-深渊房间坐标) 的深渊房投影。隔离双端实机确认固定命中及结算值 80 时显示「高」。原服累计、概率和生命周期仍待取证。[规则与实机记录](../Document/tasks/a21-issue-140/evidence-and-acceptance.md)

## 2026-10-07 主动深渊入场（CurrentImplementation）

[CMD0010](game/client-to-server/0x0010.md) 模式1经CMD类型判定和主动深渊领域服务，检查全队任务/等级/门票并冻结共享方案；随机深渊保留桩。[001C](game/server-to-client/NOTI-0x001C.md)/[001D](game/server-to-client/NOTI-0x001D.md)/[02A7](game/server-to-client/NOTI-0x02A7.md)消费同一方案，普通编码保留原向量。02A7资源消费链补证为ClientStatic；尚未部署/实机验收。柱、波次、掉落与结算不在此次范围。见[实现说明](../Document/tasks/manual-hell-entry/implementation.md)。

### #526 友情深渊首版

**CurrentImplementation / ClientVerified（限定）。** 活动日历用 [NOTI 0x006C](game/server-to-client/NOTI-0x006C.md)，玩家经 [CMD 0x0010](game/client-to-server/0x0010.md#526-友情深渊候选) 主动入场。A21 双人 DGN 77 验证了通行证优先、邀请函半价、深渊战斗和通关邮件。硬币支付行为经自动验证。原生 [CMD 0x04C3](game/client-to-server/0x04C3.md)、[NOTI 0x049C](game/server-to-client/NOTI-0x049C.md) 与华丽挑战 [CMD 0x0413](game/client-to-server/0x0413.md) 保持 ClientStatic。[规则与实机记录](../Document/tasks/a21-activity-526/README.md)

## 2026-10-06 A21 骑士马战大竞猜

[04E6](game/client-to-server/0x04E6.md)、[04E7](game/client-to-server/0x04E7.md)、[04E8](game/client-to-server/0x04E8.md)及[04B8](game/server-to-client/NOTI-0x04B8.md)/[04B9](game/server-to-client/NOTI-0x04B9.md)/[04BA](game/server-to-client/NOTI-0x04BA.md)/[04BB](game/server-to-client/NOTI-0x04BB.md)已接线原生查询、事务下注、历史、入场和提交后在线投影。成功04E6只返回ACK→04BA→04B9；04B8只用于入场初始化及实际生命周期事件，04BB只用于比赛结果事件。查询不推进、不结算、不发邮件。用户确认登录出现一次开启通知、操作窗口不再公告，并接受当前赔率；这些行为记为ClientVerified，其余布局/统计/完整动画仍按ClientStatic、CurrentImplementation或HumanPending区分。04E7槽位i32、04BB四个u8、历史错误也固定3505B；LinkKey必须`joust event/0/0`。详见[使用说明](../Document/JoustEvents.md)和[0.2.2收口边界](../Document/closeout-0.2.2-20261006.md)。

## 2026-10-04 消耗品耗尽后的槽位同步（待实机复测）

[CMD002C](game/client-to-server/0x002C.md#2026-10-04-a21-塔药耗尽后残留wirecaptured--currentimplementation修复待实机)使用结果后追加NOTI000E绝对槽位状态，耗尽清空；旧图标触发的空槽/物品不符请求拒绝并校准。死亡之塔临时背包有编码帧及永久背包隔离回归；故障已有用户观察和日志证据，修复仍为CurrentImplementation，未升级ClientVerified。

## 2026-10-03 迷妄之塔入场崩溃修正（待实机复测）

首次实机入场在 CMD0012 扣券回执的塔属性更新路径发生空指针异常。当前将扣券回执与背包更新前移到 [NOTI008E](game/server-to-client/NOTI-0x008E.md)/008F 之前；已有客户端异常日志、静态调用链和自动回归，尚未取得修正后成功入场的 ClientVerified。详见[故障记录](../Document/illusion-tower-entry-crash-20261003.md)。

## 2026-10-03 金库验收与四类扩容状态

个人仓库、账号金库、装扮栏与主背包容量按A21阶段实现。静态证据、实现与自动验证的边界见[设计与验收表](../Document/WarehouseStorageDesign-20261002.md)；2026-10-03用户接受当前金库交付范围，并明确确认点券升级即时回显正确；该路径为ClientVerified。其他未逐项反馈的扩容和边界测试不扩大验收，见[实机记录](../Document/WarehouseStorageHumanTest-20261002.md#2026-10-03-金库验收结论)。

| Command | Type | 当前入口/输出 | 证据与范围 |
|---|---|---|---|
| `0x01` | [0x0131](game/client-to-server/0x0131.md) | WarehouseDecoder / WarehouseHandler / WarehouseResponse | ClientStatic + ContentStatic + CurrentImplementation；HumanPending |
| `0x01` | [0x0132](game/client-to-server/0x0132.md) | WarehouseDecoder / WarehouseHandler / WarehouseResponse | ClientVerified：点券升级即时回显；其他边界见验收记录 |
| `0x01` | [0x0133](game/client-to-server/0x0133.md) | WarehouseDecoder / WarehouseHandler / WarehouseResponse | ClientStatic + ContentStatic + CurrentImplementation；HumanPending |
| `0x01` | [0x0134](game/client-to-server/0x0134.md) | WarehouseDecoder / WarehouseHandler / WarehouseResponse | ClientStatic + ContentStatic + CurrentImplementation；HumanPending |
| `0x01` | [0x0198](game/client-to-server/0x0198.md) | WarehouseDecoder / WarehouseHandler / WarehouseResponse | ClientStatic + ContentStatic + CurrentImplementation；HumanPending |
| `0x01` | [0x01AF](game/client-to-server/0x01AF.md) | WarehouseDecoder / WarehouseHandler；NOTI000D | ClientStatic + ContentStatic + CurrentImplementation；HumanPending |
| 原有入口扩展 | [0012](game/client-to-server/0x0012.md) / [0014](game/client-to-server/0x0014.md) / [0040](game/client-to-server/0x0040.md) | 仓库存取/整理/付费扩容 | 0040账号金库点券升级即时刷新ClientVerified；其余按验收记录限定 |

## 2026-10-03 教程完成持久化

[008F](game/client-to-server/0x008F.md)的31在事务中记录角色完成状态；[0004](game/client-to-server/0x0004.md)据此使已完成的1级角色跳过教程，选图投递同步处理。2026-10-03 用户确认新手地下城可以验收，修复客户端效果为 ClientVerified；无新增归档实帧，不扩大字节或失败边界证据，见[验收表](../Document/TutorialCompletionHumanTest-20261003.md)。

## 2026-10-03 共享材料容器归一化（CurrentImplementation）

11 种晶体/品级灵魂统一使用账号物品容器；[0013](game/client-to-server/0x0013.md) 的 Main/354..364 可映射共享局部槽并执行金库存取。[000D](game/server-to-client/NOTI-0x000D.md) 快照与 [000E](game/server-to-client/NOTI-0x000E.md) 增量改读真实容器；旧余额列停止生产读写。自动验证与真实 PVF 内容证据不代表客户端验收，本次尚未部署，见[模型](../Document/AccountMaterialBag.md)与[实机清单](../Document/SharedMaterialHumanTest-20261003.md)。

## 2026-10-01 0.2.0验收收口与新增接入

用户确认C01/C02/S01/S02通过，当前交付范围验收完成；红字净化／清除／赋予／扭转等未验组合移交[#49](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/49)。普通强化保护、已辨识首饰增幅、普通武器锻造、宝珠附魔、魔法封印解封／转换、设计图、通关出售与当前城镇药剂沿各页的限定反馈记录。整体接受不新增原服实帧，不覆盖隔离入口或历史未测分支。见[0.2.0范围](../Document/releases/0.2.0.md)及[effect流程](patterns/flow-item-effects.md)。下方带日期的旧阶段状态保留作历史。

新增于本PR的34个wire identity由当前注册／encoder与目标main对比取得。以下表只登记CurrentImplementation接入，不推断A21布局或GUI正确性；0065／007A等仅解析记录的入口不因此具有完整游戏行为。

| Command | Type | 方向 | 当前代码入口／输出 | 证据边界 | 文档 |
|---|---|---|---|---|---|
| `0x01` | `0x0014` | C2S | `SortItemMessageDecoder` | 仅证明注册／编码接入 | [0x0014](game/client-to-server/0x0014.md) |
| `0x01` | `0x0019` | C2S | `CompoundItemDecoder` | 仅证明注册／编码接入 | [0x0019](game/client-to-server/0x0019.md) |
| `0x01` | `0x0050` | C2S | `ReinforceItemMessageDecoder` | 仅证明注册／编码接入 | [0x0050](game/client-to-server/0x0050.md) |
| `0x01` | `0x0064` | C2S | `RenameCreatureMessageDecoder` | 仅证明注册／编码接入 | [0x0064](game/client-to-server/0x0064.md) |
| `0x01` | `0x0065` | C2S | `CreatureResponseReportDecoder` | 仅证明注册／编码接入 | [0x0065](game/client-to-server/0x0065.md) |
| `0x01` | `0x0066` | C2S | `HatchCreatureMessageDecoder` | 仅证明注册／编码接入 | [0x0066](game/client-to-server/0x0066.md) |
| `0x01` | `0x007A` | C2S | `CreatureScriptMessageReportDecoder` | 仅证明注册／编码接入 | [0x007A](game/client-to-server/0x007A.md) |
| `0x01` | `0x00CC` | C2S | `PurifyItemDecoder` | 仅证明注册／编码接入 | [0x00CC](game/client-to-server/0x00CC.md) |
| `0x01` | `0x00CD` | C2S | `InvestAmplifyOptionDecoder` | 仅证明注册／编码接入 | [0x00CD](game/client-to-server/0x00CD.md) |
| `0x01` | `0x00ED` | C2S | `TeleportDecoder` | 仅证明注册／编码接入 | [0x00ED](game/client-to-server/0x00ED.md) |
| `0x01` | `0x0110` | C2S | `EnchantByBeadDecoder` | 仅证明注册／编码接入 | [0x0110](game/client-to-server/0x0110.md) |
| `0x01` | `0x0191` | C2S | `UnsealRandomOptionDecoder` | 仅证明注册／编码接入 | [0x0191](game/client-to-server/0x0191.md) |
| `0x01` | `0x01B6` | C2S | `ChangeRandomOptionDecoder` | 仅证明注册／编码接入 | [0x01B6](game/client-to-server/0x01B6.md) |
| `0x01` | `0x01B7` | C2S | `ForgingDecoder` | 仅证明注册／编码接入 | [0x01B7](game/client-to-server/0x01B7.md) |
| `0x01` | `0x02CA` | C2S | `SortLockDecoder` | 仅证明注册／编码接入 | [0x02CA](game/client-to-server/0x02CA.md) |
| `0x01` | `0x02CB` | C2S | `SortUnlockDecoder` | 仅证明注册／编码接入 | [0x02CB](game/client-to-server/0x02CB.md) |
| `0x01` CMD | `0x0014` | S2C | `SortItemResponse` | 仅证明注册／编码接入 | [0x0014](game/client-to-server/0x0014.md) |
| `0x01` CMD | `0x0019` | S2C | `CompoundItemResponse` | 仅证明注册／编码接入 | [0x0019](game/server-to-client/CMD-0x0019.md) |
| `0x01` CMD | `0x0050` | S2C | `ReinforceItemResponse` | 仅证明注册／编码接入 | [0x0050](game/server-to-client/CMD-0x0050.md) |
| `0x01` CMD | `0x0064` | S2C | `RenameCreatureResponse` | 仅证明注册／编码接入 | [0x0064](game/client-to-server/0x0064.md) |
| `0x01` CMD | `0x0066` | S2C | `HatchCreatureResponse` | 仅证明注册／编码接入 | [0x0066](game/client-to-server/0x0066.md) |
| `0x01` CMD | `0x00CC` | S2C | `PurifyItemResponse` | 仅证明注册／编码接入 | [0x00CC](game/server-to-client/CMD-0x00CC.md) |
| `0x01` CMD | `0x00CD` | S2C | `InvestAmplifyOptionResponse` | 仅证明注册／编码接入 | [0x00CD](game/server-to-client/CMD-0x00CD.md) |
| `0x01` CMD | `0x00ED` | S2C | `TeleportResponse` | 仅证明注册／编码接入 | [0x00ED](game/server-to-client/CMD-0x00ED.md) |
| `0x01` CMD | `0x0110` | S2C | `EnchantByBeadResponse` | 仅证明注册／编码接入 | [0x0110](game/server-to-client/CMD-0x0110.md) |
| `0x01` CMD | `0x01B6` | S2C | `ChangeRandomOptionResponse` | 仅证明注册／编码接入 | [0x01B6](game/server-to-client/CMD-0x01B6.md) |
| `0x01` CMD | `0x01B7` | S2C | `ForgingResponse` | 仅证明注册／编码接入 | [0x01B7](game/server-to-client/CMD-0x01B7.md) |
| `0x01` CMD | `0x02CA` | S2C | `SortLockResponse` | 仅证明注册／编码接入；Locked动态分支 | [0x02CA](game/client-to-server/0x02CA.md) |
| `0x01` CMD | `0x02CB` | S2C | `SortLockResponse` | 仅证明注册／编码接入 | [0x02CB](game/client-to-server/0x02CB.md) |
| `0x00` NOTI | `0x0064` | S2C | `CreatureDeathNotification` | 仅证明注册／编码接入 | [0x0064](game/server-to-client/NOTI-0x0064.md) |
| `0x00` NOTI | `0x0065` | S2C | `CreatureRenameNotification` | 仅证明注册／编码接入 | [0x0065](game/server-to-client/NOTI-0x0065.md) |
| `0x00` NOTI | `0x0066` | S2C | `CreatureExperienceNotification` | 仅证明注册／编码接入 | [0x0066](game/server-to-client/NOTI-0x0066.md) |
| `0x00` NOTI | `0x0068` | S2C | `CreatureResponseNotification` | 仅证明注册／编码接入 | [0x0068](game/server-to-client/NOTI-0x0068.md) |
| `0x00` NOTI | `0x006A` | S2C | `CreatureEvolutionNotification` | 仅证明注册／编码接入 | [0x006A](game/server-to-client/NOTI-0x006A.md) |

## 2026-10-01 第三轮验收修复

[01B6词条转换](game/client-to-server/0x01B6.md)修正固定第二字段为0（解封仍-1）；[0016出售](game/client-to-server/0x0016.md)按通关run资格开放德利拉，普通购买拒绝通关专用商店。[00ED瞬移](game/client-to-server/0x00ED.md)城镇选择药剂接入统一effect，消耗／位置同事务，提交后当前场景与[00AC冷却](game/server-to-client/NOTI-0x00AC.md)投影；重复只刷新当前状态。新增范围为CurrentImplementation＋ClientStatic／ContentStatic，真实客户端HumanPending。H16满包错误修正一并部署；H19客户端旧PVF期限同步。见[第三轮验收表](../Document/tasks/item-effects-unification/human-test-list-20261001-round3.md)。下面带日期的旧缺陷状态保留作为历史，不扩大已通过范围。

| Command | Type | 当前入口／输出 | 证据边界 | 文档 |
|---:|---:|---|---|---|
| `0x01` | `0x00ED` | TeleportDecoder | 当前城镇选择变体；RuntimeLog／ContentStatic／CurrentImplementation，待实机 | [请求](game/client-to-server/0x00ED.md) |
| `0x01` CMD | `0x00ED` | TeleportResponse | 当前仅发送拒绝，成功沿NOTI投影；ClientStatic，待实机 | [拒绝响应](game/server-to-client/CMD-0x00ED.md) |
| `0x00` NOTI | `0x00AC` | TeleportCooldownNotification、ItemCooldownStateMessage | 秒数布局ClientStatic／CurrentImplementation，待实机 | [冷却](game/server-to-client/NOTI-0x00AC.md) |

## 2026-09-30 宠物常规范围收尾（当前状态）

P01–P10由用户确认通过；实例重构及常规事务回归已交付。当前协议覆盖如下，布局/流程以各页人工区和[生命周期流程](patterns/flow-creature-lifecycle.md)为准；下方按日期保存的取证/部署状态为历史记录。原完整宠物任务的技能、特殊成长及条件验收没有因此完成，见[收尾及剩余范围](../Document/tasks/creature-system/verification/closeout-20260930.md)。

| Command | Type | 当前入口/输出 | 当前证据及业务边界 | 文档 |
|---:|---:|---|---|---|
| `0x01` | `0x0064` | RenameCreatureMessageDecoder | ClientStatic；P05普通改名/扣卡/重登ClientVerified | [CMD0064](game/client-to-server/0x0064.md) |
| `0x01` | `0x0065` | CreatureResponseReportDecoder | ClientStatic；仅严格解析记录，不执行回应/技能 | [CMD0065](game/client-to-server/0x0065.md) |
| `0x01` | `0x0066` | HatchCreatureMessageDecoder | WireCaptured；P10普通63022蛋ClientVerified | [CMD0066](game/client-to-server/0x0066.md) |
| `0x01` | `0x007A` | CreatureScriptMessageReportDecoder | ClientStatic；仅严格解析记录，不执行脚本效果 | [CMD007A](game/client-to-server/0x007A.md) |
| `0x01` CMD | `0x0064` | RenameCreatureResponseEncoder | CurrentImplementation；P05普通成功效果通过，错误/全线级取值未实测 | [CMD0064响应](game/client-to-server/0x0064.md) |
| `0x01` CMD | `0x0066` | HatchCreatureResponseEncoder | CurrentImplementation；P10普通成功效果通过，0002仅本服拒绝选择 | [CMD0066响应](game/client-to-server/0x0066.md) |
| `0x00` NOTI | `0x0064` | CreatureDeathEncoder | ClientStatic + CurrentImplementation；零饱食死亡未单独验收 | [NOTI0064](game/server-to-client/NOTI-0x0064.md) |
| `0x00` NOTI | `0x0065` | CreatureRenameEncoder | ClientStatic + CurrentImplementation；P05普通改名通过，多人广播待验 | [NOTI0065](game/server-to-client/NOTI-0x0065.md) |
| `0x00` NOTI | `0x0066` | CreatureExperienceEncoder | ClientStatic + CurrentImplementation；P06普通经验通过，mode1含义未证 | [NOTI0066](game/server-to-client/NOTI-0x0066.md) |
| `0x00` NOTI | `0x0067` | CreatureStateEncoder | ClientStatic + CurrentImplementation；P06–P09普通饱食效果通过 | [NOTI0067](game/server-to-client/NOTI-0x0067.md) |
| `0x00` NOTI | `0x0068` | CreatureResponseEncoder | encoder已注册，业务不发送；回应语义/受众未证 | [NOTI0068](game/server-to-client/NOTI-0x0068.md) |
| `0x00` NOTI | `0x0069` | CreatureListMessage / CreatureListUpdateEncoder | ClientStatic + CurrentImplementation；P01/P04/P10非空详情与重登通过，删除语义未证 | [NOTI0069](game/server-to-client/NOTI-0x0069.md) |
| `0x00` NOTI | `0x006A` | CreatureEvolutionEncoder | ClientStatic + CurrentImplementation；普通单目标自动进化待实机 | [NOTI006A](game/server-to-client/NOTI-0x006A.md) |
| `0x00` NOTI | `0x006B` | CreatureRevivalEncoder | ClientStatic + CurrentImplementation；复活条件流程待实机 | [NOTI006B](game/server-to-client/NOTI-0x006B.md) |

## 2026-09-30 宠物孵化实机验收通过

用户确认P10通过，CMD0066普通63022蛋孵化路径记为ClientVerified；日志及数据库确认UID959→63023、同UID、初始状态，另一枚蛋保留。验收限列表中的普通路径，完整宠物任务仍在进行。见 [孵化验收结果](../Document/tasks/creature-system/verification/hatch-delivery-20260930.md#实机验收结果)。下方部署/取证阶段的待验状态为历史记录。

## 2026-09-30 宠物孵化接线交付（部署时历史）

[CMD0066](game/client-to-server/0x0066.md)已按实际3B请求接入同UID、同槽孵化事务，提交后回成功标志并刷新原槽与详情；重复、非法位置、非蛋、过期及不匹配产物拒绝。生产模块/真实PVF/当前库副本重放与相关回归通过，新服务已部署。当前为`WireCaptured`请求加`CurrentImplementation`响应/业务，P10 GUI/重登尚待用户复验，未标ClientVerified；下节Unhandled为接线前取证时状态。见 [孵化交付](../Document/tasks/creature-system/verification/hatch-delivery-20260930.md)。

## 2026-09-30 宠物普通路径验收与孵化请求取证（接线前历史）

用户确认P01–P09普通宠物路径实机通过，包括登录详情、移动穿戴、宠物装备、重登保存、改名、清房经验/饱食、喂食、城镇恢复与离线不累计。`ClientVerified`只覆盖验收列表的普通行为；错误、多人、进化/特殊成长和技能仍未闭合。[CMD0064改名](game/client-to-server/0x0064.md)已补限定验收结果；[CMD0066孵化](game/client-to-server/0x0066.md)实际请求 `070000` 已WireCaptured，但当前Unhandled、蛋未变化，孵化尚未验收。原始请求、只读快照及边界见 [本轮证据](../Document/tasks/creature-system/evidence/a21-acceptance-20260930.md)。

## 2026-09-30 武器锻造候选实现

[请求 `0x01B7`](game/client-to-server/0x01B7.md) 的 A21 构包包含目标列表/槽/模板、材料槽、动态名与尾标志。普通锻造使用尾标志 0，同事务扣料并保留装备 UID 和强化等级。#373 实帧确认固定锻造券、便携炉用 0，祝福随机券用 1，幸运券用 2。隔离服固定 0→7、祝福 0→3／6→3、便携 3→3／0→1、幸运 3→3／3→4 均有 A21 界面确认，便携与幸运都有重登记录。幸运锻造使用现行 PVF 的 0–6 阶行，+7 按缺行拒绝已有自动验证。[响应与验收](game/server-to-client/CMD-0x01B7.md#2026-12-01-固定券祝福券和便携炉)

## 2026-09-30 异界气息与异次元属性候选实现

[净化 `0x00CC`](game/client-to-server/0x00CC.md) 的 A21 静态普通分支为 12B，异界气息清除卷轴 `10000704` 的实机请求也是 12B。该成功路径已核对客户端显示、卷轴扣量与装备原槽保留，标记 `WireCaptured + ClientVerified`。[属性赋予/扭转 `0x00CD`](game/client-to-server/0x00CD.md) 的 action0/1 为 14B，action2 的动态尾待确认。本服按 PVF `etc/amplifyitem.etc` 接入净化、清除、赋予和扭转的材料规则，装备和材料同事务结算，随后发送 [00CC 结果](game/server-to-client/CMD-0x00CC.md)或 [00CD 结果](game/server-to-client/CMD-0x00CD.md)并刷新两槽。普通强化继续拒绝非零 `AmplifyType`。其他材料和玩法路径按[人工验收](../Document/tasks/equipment-development/attempts/spec-004-outworld-amplify/Human-Test-List.md)逐项验证。

## 2026-09-30 魔法封印装备候选实现

[解封 `0x0191`](game/client-to-server/0x0191.md) 与[词条变更 `0x01B6`](game/client-to-server/0x01B6.md) 已按 A21 静态请求宽度及真实 PVF 规则接入服务端事务；本服解封推装备/金币刷新，变更另发静态读法支持的最小成功 ACK。`0x0191` 未注册客户端响应 handler，两个请求的非哨兵第二字段均安全拒绝且不扣材料；`0x01B6` 的实际 S2C 实帧仍缺。[重置 `0x01C8`](game/client-to-server/0x01C8.md) 于2026-10-09按指定词条品级重抽接入，实机待测。状态仅 `CurrentImplementation + ClientStatic + ContentStatic`，没有 `ClientVerified`。固定样本与人工验收见 [Human Test List](../Document/tasks/equipment-development/attempts/spec-003-magic-seal/Human-Test-List.md)。

## 2026-11-28 赛利亚物品合成

[请求 `0x0197`](game/client-to-server/0x0197.md) 的六字节单底材路径按 PVF 配方扣料并生成装备，八字节形状安全拒绝。[结果](game/server-to-client/CMD-0x0197.md) 在库存投影后发送结果槽位。用户实机试用后确认功能符合预期，放入普通上衣后显示产物候选的界面行为记为有限范围 `ClientVerified`。逐项验收边界见[验证记录](../Document/tasks/seria-equipment-compound/verification/completion-evidence.md#a21-反馈)。

## 2026-09-30 CMD0110 宝珠附魔取证

[请求](game/client-to-server/0x0110.md)与[结果](game/server-to-client/CMD-0x0110.md)已复核 A21 客户端构包/接收静态路径：装备宝珠请求写六字节，成功结果读取目标列表与槽位，宠物目标共用请求号但走另一 UI 分支。当前仅 `ClientStatic + UpstreamReference + 70Reference`，本服附魔实现与用户实机验收仍在进行；另有不同的附魔师摊位 `0x025A` 入口，不能混为普通宝珠结算。

## 2026-09-29 CMD0050 普通强化候选实现

CMD0050 `method=0` 支持 PVF `[enchant random]` 祝福强化券，按声明权重覆盖等级、扣一张券、零金币，沿用原装备实例与 ACK／槽刷新。`[need material]` 由商店读取，独立动作或目标清单的活动券需要各自规则。来源与待验收范围见[祝福随机强化券](game/client-to-server/0x0050.md#祝福随机强化券2026-10-13currentimplementation)。

[请求](game/client-to-server/0x0050.md)与[结果](game/server-to-client/CMD-0x0050.md)已按 A21 静态读取路径、真实 PVF 和参考端规则接入普通强化；金币/材料/装备/破坏产物共命令事务，支持同连接同序列重放防二次消费。普通强化已有用户 GUI、保护券和重登反馈。2026-10-01 `method=1` 增幅事务已接入独立 `etc/amplifyupgrade.etc`，成功率、费用、失败处罚、保护券与返奖按增幅规则；高级 `method=2` 保持拒绝。增幅当前为 `ContentStatic + UpstreamReference + ClientStatic + CurrentImplementation`，实机确认待[验收清单](../Document/equipment-amplification-and-crystal-notifications.md)，不提前标记 ClientVerified。

#373 [实机复测](../Document/tasks/a21-upgrade-consumable-373/TaskContract.md#a21-候选结算复测) 确认幸运强化／增幅使用 `method=5` 且能结算升降级，+15 的强化目标拒绝。成功之兆使用 `method=0/1` 和实际器具槽，A21 确认强化 +14→+15 保留保护券，增幅 +14→+7 扣一张增幅超级券，普通券余额保持。[固定券](game/server-to-client/CMD-0x0050.md#固定券回执校验373) 实机验证偏移 10 为 0 时，`7275` 背包与穿戴都可 +3→+12，`10008100` 可 +3→+11。偏移 10 的完整校验条件及其与 #347 的关系仍待复现。

## 2026-09-29 自动整理接入

[CMD0014](game/client-to-server/0x0014.md) 装备默认请求 `00 01 00` 再次 WireCaptured；按 A21 分类接入事务整理和定向完整背包刷新。响应沿用 70/上游编排，用户已反馈自动排序测试通过。整理锁按钮是独立缺口：CMD02CA 请求已捕获；部署 102449aa 后用户确认锁定、重登保持、解锁整理验收通过（ClientVerified，限用户报告范围）；独立 C2S02CB 仍无实帧。见[流程](patterns/flow-inventory-sort.md)。

## 2026-09-28 黑钻默认资格投影

CMD0004 普通权益列表按服务器配置合成 type 56；CMD0041/NOTI01F7 改为无需购买提示，线布局不变。CurrentImplementation，黑钻显示尚待实机验收，不包含具体权益效果。见[黑钻默认权益](../Document/黑钻默认权益.md)。

## 2026-09-28 经验与成长契约分支验收收尾

用户已接受普通击杀经验、通关领主分类样例、成长契约经验；领主神器掉落与拾取完成两轮实测。CMD002C 秘药使用/计时已观察，通关加成实现按当前约定范围接受；非零字段逐槽差分、到期与跨会话组合不因此升级为 ClientVerified。领主神器加成复用既有死亡与拾取投影，没有新增协议。详见[本分支收尾](../Document/experience-premium-closeout-20260928.md)。下方各节保留当时调查阶段，最新实施/验收边界以本节为准。

## 2026-09-28 成长契约与精灵秘药实现

CMD002C新增秘药提交后效果；NOTI0042新增成长契约type84购买/续期/到期投影；NOTI0025使用已有成长奖励槽。属于CurrentImplementation，未新增ClientVerified结论，秘药即时UI槽仍未定，通关0023使用已知i1/i9/i18分列秘药与成长奖励/历史摘要。[规则与验收边界](../Document/成长契约与精灵秘药经验.md)。

## 2026-09-28 经验明细字段复核

| 协议 | 本轮证据与边界 | 记录 |
|---|---|---|
| NOTI `0x0025` EXP | ClientStatic复核83+8n布局、十项基础扣减；九个常用加成行沿用既有ClientVerified探针；变量列表键空间未定名 | [即时通知](game/server-to-client/NOTI-0x0025.md) |
| CMD `0x025B` 与 NOTI `0x0025` | 现代账号成长胶囊领取和同步。A21 静态确认空请求、业务结果和共享进度字段。实机确认领取、满包拒绝与腾格后重试。初始同步移到首次城镇坐标回包后，TCP 帧序和 A21 登录表现已验证 | [领取](game/client-to-server/0x025B.md) · [登录同步](patterns/world-entry.md#a21-进城同步成长胶囊) |
| NOTI `0x0023` CLEAR_DUNGEON_REWARD | 23固定槽的存储/求和与J/K明细标签完成静态对照；新增经验与历史摘要分离；领主+362单例已验收，新增非零加成行尚未实测 | [结算通知](game/server-to-client/NOTI-0x0023.md) |

汇总、保留未知项及下一步接入边界见 [A21经验加成字段映射](../Document/A21经验加成字段映射-20260928.md)。
本轮仅调查与文档修订，没有部署经验加成新功能。

## 2026-09-24 提示已读状态修订

CMD `0x01DE` / NOTI `0x01A1` = Primary；CMD `0x01F8` / NOTI `0x01B9` = Secondary。
已实现两组幂等持久化及全量定向回放，分别按账号/角色归属。01F8 不再仅记录日志；01B9 不再投影成长武器。
客户端静态链及 01DE(8) 实帧已确认；本次修复待用户实机验收。详见 [调查与实现边界](../Document/outputs/notice-flags-20260924/investigation.md)。


本页记录**已在线观察到、正在做或已做完**的协议：各自处于哪一阶段、细节在哪个文档。
细节不写在这里——每行链接到该协议自己的文档。

> **找一条这里没有的协议？** 去 [Game 协议全量索引](game/index.md)。
> 那里覆盖 846 个静态 CMD 交换页（762 个可见请求 builder type 与 671 个响应 handler type 的
> 并集）和 839 个静态 NOTI 页，并显式列出 `0x0075`、`0x0084` 等实帧证明的静态盲区例外。
> 每条都有官方名与静态分析得出的 body 初稿；
> 它是**地图**，本页是**进度**。两者的关系见[清单的完整性](#清单的完整性)。
>
> **想知道这些协议怎么被串起来用的？** 那是**流程层**，不在本页也不在单条协议文档里：
> [world-entry](patterns/world-entry.md)（选角色到站进城里）、`patterns/flow-*.md`。
> 本页按 type 排列，回答"有哪些、做到哪一步"；流程层按业务顺序排列，回答"怎么用"。
> 四层分界见 [README](README.md#四层每种事实各有一个归处)。

> 2026-09-22 拾取残留修正：掉落编号改为地下城实例内唯一，跨房间不复用；
> [0x0027 编号作用域证据](game/server-to-client/NOTI-0x0027.md#掉落编号作用域2026-09-22)。2026-09-22 跨房间保留旧掉落后在新房间拾取，用户实机验收通过。

> 2026-09-24 [C2S 0027 物件身份边界](game/client-to-server/0x0027.md#物件身份边界2026-09-23)：A21 u32 代码、+22 明细数、+29+10*n 物件位已由实帧/静态确认；无已证实例标识。按 Cell/模板队列领取的单人入包已实测；组队采样显示换攻击者仍同一客户端上报，逐角色同事务发奖已通过自动化，用户确认组队背包入账并验收通过；头顶获得物品提示仍待处理。

> 2026-09-23 [CMD0204任务完成券](game/client-to-server/0x0204.md#a21-任务完成券2026-09-23)：action77的19B请求已观察；首轮实机已观察批量清理生效；因选择题漏清，范围修订为仅当前等级及以下适配角色的Epic，不按接取前置/答案分支过滤，修订待复验。
> 2026-10-16 [赫拉斯次数券0204有界接入](game/client-to-server/0x0204.md#赫拉斯次数券有界接入2026-10-16)：通用19B静态路径补证；服务端按持有槽/PVF决定增次，未猜本券Action枚举。支持002C与0204并保护重放；本券真实请求和效果待实机验收。
> 2026-11-18 [CMD0204 动作 105 与 123](game/client-to-server/0x0204.md#a21-动作-105-与-123-实帧2026-11-18)：A21 实帧确认幸运星 `10002998` 为动作 `105`、光环栏扩展券 `10157209` 为动作 `123`。两样本均为 19B，动作位于 offset `7`。两个模板用后效果及扣量已实机通过，S→C 原始 ACK 待捕获。
> 2026-11-18 [CMD0204 动作 126](game/client-to-server/0x0204.md#a21-动作-126-实帧2026-11-18)：A21 使用深渊派对任务完成券 `10005122` 的 19B 请求已观察，动作值 `126`。服务端已结算任务和材料；隔离实机确认 EP1、EP2 完成，EP3 仍可接，扣 1 张券和 10 枚硬币。S→C 原始 ACK 待捕获。
> 2026-11-18 [CMD0204 外传任务完成券](game/client-to-server/0x0204.md#a21-外传任务完成券实帧2026-11-18)：`10157196` 确认后发送 19B 请求，与主线券共用动作 `77`。支持符合条件的普通外传、个性技能及后续步骤。通过 [USERINFO subtype 1](game/server-to-client/NOTI-0x0002.md#2026-11-18-subtype-1-永久属性任务列表371) 同步永久属性任务，实机重登确认火强 13、火抗 6。S→C 原始 ACK 待捕获。
> 2026-11-19 [CMD0204 动作 107](game/client-to-server/0x0204.md#a21-动作-107-实帧2026-11-19)：A21 右键神秘的魔界抗疲劳秘药 `2683466` 时收到 19B 请求，偏移 `7` 为动作 `107`。按用户确认的十万分权重规则接入。隔离实机恢复 25 点，只扣一瓶秘药，碎片保留。原版分布待取证。
> 2026-11-19 [CMD0204 材料语义复核](../Document/tasks/consumable-actions-371/investigation.md#2026-11-19-兑换材料复核)：按商店样本与任务裁定，`[need material]` 用于兑换定价。动作 `123`、`126` 现分别只消耗对应的券。前述额外扣料为旧版实机记录。
> 2026-11-30 [CMD0204 静态补证](game/client-to-server/0x0204.md#原生动作-126-与-81-的静态补证)：动作 `126` 读取任务列表并打开确认，动作 `81` 有独立的 19B 直发分支。新候选模板与效果仍待取样。业务拒绝日志记录槽内物品和动作号。
> 2026-12-01 [CMD0204 两张券实帧](game/client-to-server/0x0204.md#a21-克罗诺斯岛券与异界追加券实帧2026-12-01)：异界追加券 `10158126` 使用动作 `151`，克罗诺斯岛券 `10005434` 使用动作 `126`。已归档两条 19B 原生请求。实机确认指定的 29 项任务完成，以及异界券使用后选图显示额外入场次数 1。实际进图扣次及混队掉落仍为自动验证。

## 阶段

| 阶段 | 含义 |
|---|---|
| `未知` | 已在线观察到报文，但布局或语义尚未确立。可能只有长度、方向和出现时机。 |
| `确定语义` | 布局、字段宽度、条件分支与编码方式已有直接（指令级）证据，且至少一个真实样本可被无损解释。 |
| `实现服务端功能` | 服务端已解码为 typed message 并有消费者，parser/codec 与 handler 有回归测试。 |
| `双向验证结束` | 真实客户端端到端验证通过，双向行为（含"是否需要响应"）已用可观察结果确认。 |

进入 `双向验证结束` 需同时满足：

1. 方向、触发时机、是否需要响应均已确认（**触发时机与响应顺序记在流程层文档里**，
   不写进协议文档——协议文档只回答"这些字节是什么"）；
2. 客户端构包或解包路径有指令级证据；
3. 字段顺序、宽度、条件分支和编码方式已记录；
4. 至少一个真实样本可由记录的布局无损解释；
5. 服务端 parser/codec 与 typed message 有回归测试；
6. 实机客户端验证通过，并记录可观察结果。

## 死亡处理增量（2026-09-20，待实机）

| Command | Type | 名称 | 阶段 | 文档 |
|---|---|---|---|---|
| C2S `01` | `0028` | DIE_CHARACTER | 实现服务端功能；4/6B 解码、状态提交与幂等检查；未知字段保留 | [请求](game/client-to-server/0x0028.md) |
| S2C `00` | `0020` | DIE_STATE | 实现死亡通知；客户端静态确认读取，实机 UI 待验证 | [通知](game/server-to-client/NOTI-0x0020.md) |

## Game / Client → Server

| Command | Type | 名称 | 角色 | 阶段 | 文档 |
|---:|---:|---|---|---|---|
| `0x01` | `0x0001` | LOGIN | Query | 实现服务端功能 | [0x0001.md](game/client-to-server/0x0001.md) |
| `0x01` | `0x0002` | `SET_UDP_IP_PORT` | Mutation / 更新端点供后续队伍快照使用；当前无 CMD 回包 | ClientVerified（A21 双客户端组队路径） | [0x0002.md](game/client-to-server/0x0002.md) |
| `0x01` | `0x0003` | EXIT | Protocol ACK / 有响应 | 实现服务端功能（A21 七帧线级重放；真客户端完整退出待归档） | [0x0003.md](game/client-to-server/0x0003.md) |
| `0x01` | `0x0004` | `SELECT_CHARACTER` | Mutation / 有响应 | 实现服务端功能 | [0x0004.md](game/client-to-server/0x0004.md) |
| `0x01` | `0x0005` | `CREATE_CHARACTER` | Mutation / 有响应 | 实现服务端功能 | [0x0005.md](game/client-to-server/0x0005.md) |
| `0x01` | `0x0006` | `DELETE_CHARACTER` | Mutation / 有响应 | 实现服务端功能 | [0x0006.md](game/client-to-server/0x0006.md) |
| `0x01` | `0x0007` | `RETURN_SELECT_CHARACTER` | Mutation / 有响应 | 双向验证结束（A21） | [0x0007.md](game/client-to-server/0x0007.md) |
| `0x01` | `0x0008` | GET_USERINFO | Query / mode 2 名单与 mode 3 当前角色详情 | ClientVerified（A21 mode 2/3） | [0x0008.md](game/client-to-server/0x0008.md) |
| `0x01` | `0x000A` | `REQUEST_PEER` | Mutation / type 0 组队邀请；type 2 决斗房间邀请（2026-11-14，待实机）；type 1 范围外 | ClientVerified（A21 type 0） | [0x000A.md](game/client-to-server/0x000A.md) |
| `0x01` | `0x00A6` | `CALL_PARTY_MEMBER_REALTIME_INFO` | Query / 定向刷新队员实时摘要 | ClientVerified（A21 当前在队查询） | [0x00A6.md](game/client-to-server/0x00A6.md) |
| `0x01` | `0x000B` | `RESPONSE_PEER` | Mutation / type 0 接受邀请；type 2 接受决斗房间邀请（2026-11-14，待实机） | ClientVerified（A21 type 0；真实 body 待归档） | [0x000B.md](game/client-to-server/0x000B.md) |
| `0x01` | `0x000C` | `SET_PARTY_INFO` | Mutation / 无队时创建、在队时更新；当前成功路径无 CMD 回包 | ClientVerified（既有 A21 12B direct 创建/更新、inline-title 创建）；Normal 编辑残留目标规范化为 CurrentImplementation，新增边界及拒绝仍待实机；inline-title 长度上限 256 B 为 CurrentImplementation，客户端上限待 ClientStatic | [0x000C.md](game/client-to-server/0x000C.md) |
| `0x01` | `0x000D` | `LEAVE_PARTY` | Mutation / 离队或解散 | ClientVerified（A21 普通成员、多人队长与单人队主动离队） | [0x000D.md](game/client-to-server/0x000D.md) |
| `0x01` | `0x000E` | `WALKOUT_PARTY_MEMBER` | Mutation / 队长按稳定槽位踢出成员；成功无 CMD 回包 | ClientVerified（A21 城镇两人队成功路径；拒绝与地下城路径待验证） | [0x000E.md](game/client-to-server/0x000E.md) |
| `0x01` | `0x014F` | `CHANGE_PARTY_MEMBER_POSITION` | 普通队伍按源槽和方向换位 | ClientStatic，原帧与双端 P2P 待验，研究归档 | [0x014F.md](game/client-to-server/0x014F.md) |
| `0x01` | `0x02B4` | `RESERVE_LEAVE_PARTY` | 副本中预约或撤销退队 | ClientStatic，选图提交与解绑帧序待取证，研究归档 | [0x02B4.md](game/client-to-server/0x02B4.md) |
| `0x01` | `0x000F` | `ENTER_SELECT_DUNGEON` | Query / 推 NOTI | 实现服务端功能 | [0x000F.md](game/client-to-server/0x000F.md) |
| `0x01` | `0x0010` | `SELECT_DUNGEON` | Query / 成功路径推 NOTI，拒绝路径有响应 | A21 15B；#102 双人地图拒绝和按队长权限入场已实测。等级 `AC`、地图或难度不符 `15`、疲劳 `16` 见静态分支和现行映射。#532 专属准入待实机 | [0x0010.md](game/client-to-server/0x0010.md) |
| `0x01` | `0x0012` | `DELETE_ITEM` | Mutation / 有响应 | ClientVerified（A21 普通装备与堆叠物） | [0x0012.md](game/client-to-server/0x0012.md) |
| `0x01` | `0x0015` | `BUY_ITEM` | Mutation / 有响应 | 实现服务端功能（A21，部分商品实机通过） | [0x0015.md](game/client-to-server/0x0015.md) |
| `0x01` | `0x0016` | `SELL_ITEM` | Mutation / 有响应 | ClientVerified（A21 普通装备）；堆叠物自动化通过；特殊装备基础价/零价兜底已实现，实机待验 | [0x0016.md](game/client-to-server/0x0016.md) |
| `0x01` | `0x0017` | `REPAIR_EQUIPMENT` | Mutation / 有响应 | 普通修理及契约自动修理已实现。装备修复剂 `10015551` 的 8B 请求已抓包，收费全修的取消、报价和成功路径已实机验证 | [0x0017.md](game/client-to-server/0x0017.md) |
| `0x01` | `0x001A` | `DISJOINT_ITEM` | Mutation / 有响应 | ClientVerified（A21 系统/便携分解成功流程；便携 providerId=0、工具槽分档、批量逐件请求；`0x000E` 修复后当前角色刷新与同账号换角余额一致；成功 S2C body 未归档） | [0x001A.md](game/client-to-server/0x001A.md) |
| `0x01` | `0x001D` | `BUY_SKILL` | Mutation / 有响应 | 实现服务端功能（A21 普通加点，待实机） | [0x001D.md](game/client-to-server/0x001D.md) |
| `0x01` | `0x001E` | `INCREASE_STATUS` | Mutation / 有响应 | 已实现经验兵书；C2S有实帧、S2C静态补证；修复后实机待验 | [0x001E.md](game/client-to-server/0x001E.md) |
| `0x01` | `0x001F` | `ACCEPT_QUEST` | Mutation / 有响应 | ClientVerified（protocol3 接取及重复请求改回 00 12 后无崩溃、无弹窗；有服务端日志对照，特殊任务后续行为仍待实机） | [0x001F.md](game/client-to-server/0x001F.md) |
| `0x01` | `0x0020` | `GIVEUP_QUEST` | Mutation / 有响应 | 实现服务端功能；A21 静态证实 `0x0020+questId` 请求及成功回包读法，实帧/UI 待验证 | [0x0020.md](game/client-to-server/0x0020.md) |
| `0x01` | `0x0021` | `SET_QUEST_TRIGGER` | Mutation / 有响应 | 实现服务端功能（A21 赛丽亚任务往返有样本；服务端事实推进与背包重算另待验证） | [0x0021.md](game/client-to-server/0x0021.md) |
| `0x01` | `0x0022` | `FINISH_QUEST` | Mutation / 有响应 | 实现服务端常规结算；A21 另一静态构包路径末字段非恒定哨兵，具体触发与实帧待查 | [0x0022.md](game/client-to-server/0x0022.md) |
| `0x01` | `0x0023` | `SET_USER_POSITION` | Report / A12 无响应，A21 推 `NOTI 0x0016` | 实现服务端功能 | [0x0023.md](game/client-to-server/0x0023.md) |
| `0x01` | `0x002D` | `MOVE_MAP` | Mutation / 结构规则选图、回访复用；成功推 `START_MAP` | 实现服务端功能（A21 线级重放，真客户端待复验） | [0x002D.md](game/client-to-server/0x002D.md) |
| `0x01` | `0x0030` | `DECREASE_DURABILITY` | Mutation / 有响应 | 实现服务端功能；A21 双向静态支持请求 `u8`/成功回复 `01+u8`，成对实帧和显示待验证 | [0x0030.md](game/client-to-server/0x0030.md) |
| `0x01` | `0x003F` | `CERA` | Report / 无响应 | 实现服务端功能 | [0x003F.md](game/client-to-server/0x003F.md) |
| `0x01` | `0x0040` | `BUY_CERASHOP_ITEM` | Mutation / 有响应 | 实现服务端功能（A21，宠物蛋实机成功；契约礼包、技能页、装扮、标志 2 限购及角色栏扩展待实机） | [0x0040.md](game/client-to-server/0x0040.md) |
| `0x01` | `0x0041` | `GEN_CERATICKET` | Query / 有响应 | 实现服务端功能（仅不可用反馈，待实机） | [0x0041.md](game/client-to-server/0x0041.md) |
| `0x01` | `0x0045` | `SCORE_SCROLL_STATE` | Query / 有响应 | 实现服务端功能（与牌面计时共用状态；双客户端重测待归档） | [0x0045.md](game/client-to-server/0x0045.md) |
| `0x01` | `0x0046` | `CARD_SELECT_RIGHT_STATE` | Query / 首次请求与自动计时争用同一牌面状态 | 实现服务端功能（防重复牌面；双客户端重测待归档） | [0x0046.md](game/client-to-server/0x0046.md) |
| `0x01` | `0x0047` | `SELECT_CARD` | Mutation / 有响应（认领不到牌位时不答） | 实现服务端功能 | [0x0047.md](game/client-to-server/0x0047.md) |
| `0x01` | `0x0048` | `EPLP_COMMAND` | Mutation / 退出、选图与建局提交互斥；普通再次挑战保留普通迷宫分区 | 单人开始下一个任务已确认；普通再次挑战修复版用户测试完成并授权PR，组队等未覆盖组合保留 | [0x0048.md](game/client-to-server/0x0048.md) |
| `0x01` | `0x0075` | `BOSS_DIE_CHECK` | Report / 无 CMD 应答 | WireCaptured（A21 单次 39B 实帧；当前只核对，不以它触发通关） | [0x0075.md](game/client-to-server/0x0075.md) |
| `0x01` | `0x0076` | `REGISITER_TO_BLACKLIST` | Mutation / 有响应 | 实现服务端功能（黑名单，#60，待实机） | [0x0076.md](game/client-to-server/0x0076.md) |
| `0x01` | `0x0077` | `DELETE_TO_BLACKLIST` | Mutation / 有响应 | 实现服务端功能（黑名单，#60，待实机） | [0x0077.md](game/client-to-server/0x0077.md) |
| `0x01` | `0x0078` | `REQUEST_BLACKLIST` | Query / 有响应 | 实现服务端功能（黑名单，#60，待实机） | [0x0078.md](game/client-to-server/0x0078.md) |
| `0x01` | `0x0079` | `CHANGE_HOST` | Mutation / 按稳定槽位委任队长；成功无 CMD 回包 | ClientVerified（A21 城镇两人队 slot 1 接任且槽位不重排） | [0x0079.md](game/client-to-server/0x0079.md) |
| `0x01` | `0x0084` | `BACK_2_VILLAGE` | Mutation / 关闭选图界面并恢复城镇投影 | 实现服务端功能（A21 空请求实帧；实现后的按钮行为待复验） | [0x0084.md](game/client-to-server/0x0084.md) |
| `0x01` | `0x0088` | `QUERY_CHARAC_INFO` | Query / 有响应 | 实现服务端功能（A21 请求已采，回执待实机） | [0x0088.md](game/client-to-server/0x0088.md) |
| `0x01` | `0x008F` | `CHANGE_TUTORIAL_FLAG` | Report / 无响应 | 双向验证结束 | [0x008F.md](game/client-to-server/0x008F.md) |
| `0x01` | `0x00A0` | `USE_BOOSTER_ITEM` | Mutation / 有响应 | 实现服务端功能（A21，普通、自选礼包实机通过） | [0x00A0.md](game/client-to-server/0x00A0.md) |
| `0x01` | `0x00AB` | `CLIENT_SPEC_STATISTIC` | Report / 无响应 | 双向验证结束 | [0x00AB.md](game/client-to-server/0x00AB.md) |
| `0x01` | `0x00C2` | `FRAME_LAG_STATISTICS` | Report / 无响应 | 双向验证结束 | [0x00C2.md](game/client-to-server/0x00C2.md) |
| `0x01` | `0x00C5` | `SAVE_GAME_OPTION_1` | Report / 无响应 | 实现服务端功能 | [0x00C5.md](game/client-to-server/0x00C5.md) |
| `0x01` | `0x00D0` | `USE_RANDOMBOX_ITEM` | Mutation / 有响应 | ClientVerified（单开成功；满包错误码已修未部署、提示待复验；原始逐帧未归档） | [0x00D0.md](game/client-to-server/0x00D0.md) |
| `0x01` | `0x00FA` | `LODING_TIME_REPORT`（分段指标流） | Report / 无响应 | 双向验证结束 | [0x00FA.md](game/client-to-server/0x00FA.md) |
| `0x01` | `0x0117` | `LAG_STATISTICS`（多态信封） | Report / 当前 raw 消费且有意无响应 | 未知（接入不等于布局/语义闭合） | [0x0117.md](game/client-to-server/0x0117.md) |
| `0x01` | `0x0122` | `ADD_UNITED_SERVER_FRIEND` | Mutation / 有响应 | 实现服务端功能（好友，#60，待实机） | [0x0122.md](game/client-to-server/0x0122.md) |
| `0x01` | `0x0123` | `DELETE_UNITED_SERVER_FRIEND` | Mutation / 有响应 | 实现服务端功能（好友，#60，待实机） | [0x0123.md](game/client-to-server/0x0123.md) |
| `0x01` | `0x01A3` | `CREATE_GROUP` | Mutation / 无 CMD 应答，结果经 NOTI `0x016A` 推给双方 | 实现服务端功能（1:1 对话，#61，待实机） | [0x01A3.md](game/client-to-server/0x01A3.md) |
| `0x01` | `0x01BA` | `MERCENARY_INFO` | Query / 有响应；**另在入场批次主动发一帧** | 实现服务端功能 | [0x01BA.md](game/client-to-server/0x01BA.md) |
| `0x01` | `0x01CC` | `AVATAR_OPTION_CHANGE` | Mutation / 有响应 | ClientStatic / CurrentImplementation / ClientVerified（选项提示） | [0x01CC.md](game/client-to-server/0x01CC.md) |
| `0x01` | `0x01DD` | `COMPATIBILITY_INDEX` | Report / 无响应 | 双向验证结束 | [0x01DD.md](game/client-to-server/0x01DD.md) |
| `0x01` | `0x01F3` | `USE_DYE` | Mutation / 有响应 | ClientStatic / CurrentImplementation / ClientVerified（本人染色、洗色） | [0x01F3.md](game/client-to-server/0x01F3.md) |
| `0x01` | `0x01F8` | `INFORM_NOTICE_2ND` | 已读记录 / 无 ACK | 持久化已实现，待实机 | [0x01F8.md](game/client-to-server/0x01F8.md) |
| `0x01` | `0x0207` | `OPEN_CERAPACKAGE` | Mutation / 有响应 | 实现服务端功能（A21，装扮礼包实机通过） | [0x0207.md](game/client-to-server/0x0207.md) |
| `0x01` | `0x0252` | `SECURITY_STATUS` | Report / 无响应 | 实现服务端功能 | [0x0252.md](game/client-to-server/0x0252.md) |
| `0x01` | `0x0286` | `CHARAC_VIEW_HIDDEN_CHARAC_INFO` | Query / 有响应 | 实现服务端功能 | [0x0286.md](game/client-to-server/0x0286.md) |
| `0x01` | `0x0292` | `CHANGE_DECK_INFO` | Mutation / 有响应 | 已接持久化，待实机 | [0x0292.md](game/client-to-server/0x0292.md) |
| `0x01` | `0x02A8` | `LOAD_EXTEND_CHARACS` | Report / 无响应 | 双向验证结束 | [0x02A8.md](game/client-to-server/0x02A8.md) |
| `0x01` | `0x02B3` | `STATICS_RUNTIME_TING` | Report / 无响应 | 实现服务端功能 | [0x02B3.md](game/client-to-server/0x02B3.md) |
| `0x01` | `0x02B5` | `CHECK_DOUBLE_CHARACTER_NAME` | Query / 有响应 | 实现服务端功能 | [0x02B5.md](game/client-to-server/0x02B5.md) |
| `0x01` | `0x02C1` | `CONTENTS_PLAY_INFO` | Query / 有响应 | 实现服务端功能 | [0x02C1.md](game/client-to-server/0x02C1.md) |
| `0x01` | `0x02CC` | `SHOP_PURCHASE_COUNT` | Query / 有响应 | 实现服务端功能（A21，待实机） | [0x02CC.md](game/client-to-server/0x02CC.md) |
| `0x01` | `0x0323` | `REQUEST_USER_CHANNEL` | Query / 有响应 | 实现服务端功能（频道跟随，#60，待实机） | [0x0323.md](game/client-to-server/0x0323.md) |
| `0x01` | `0x0450` | `USE_RANDOMBOX_ITEM_EXPAND` | Mutation / 有响应 | ClientVerified（批量成功；满包错误码已修未部署、提示待复验；原始逐帧未归档） | [0x0450.md](game/client-to-server/0x0450.md) |
| `0x01` | `0x04DD` | `CHECK_USER_CONNECTION` | Query / 有响应 | 实现服务端功能 | [0x04DD.md](game/client-to-server/0x04DD.md) |

## Game / Server → Client

| Command | Type | 名称 | 角色 | 阶段 | 文档 |
|---:|---:|---|---|---|---|
| `0x01` CMD | `0x0001` | LOGIN response | Response | 实现服务端功能 | [CMD-0x0001.md](game/server-to-client/CMD-0x0001.md) |
| `0x00` NOTI | `0x0001` | `CHANNELINFO` 初始连接通知 | Notification | 实现服务端功能 | [NOTI-0x0001.md](game/server-to-client/NOTI-0x0001.md) |
| `0x00` NOTI | `0x0005` | `DUNGEON_PERMISSION` | Notification | A21 5B/项；150 通关升档与账号共享已实测，结算更新完整实帧待采 | [NOTI-0x0005.md](game/server-to-client/NOTI-0x0005.md) |
| `0x00` NOTI | `0x0024` | `FATIGUE` | Notification | A21 5×u16；历史单人扣点、重访和重登已实测，入场／换房增量实帧和队伍对照待采 | [NOTI-0x0024.md](game/server-to-client/NOTI-0x0024.md) |
| `0x01` CMD | `0x04DD` | `CHECK_USER_CONNECTION` response | Response | 实现服务端功能 | [0x04DD.md](game/client-to-server/0x04DD.md) |
| `0x00` NOTI | `0x0002` | 角色列表 | Notification | 实现服务端功能 | [NOTI-0x0002.md](game/server-to-client/NOTI-0x0002.md) |
| `0x01` CMD | `0x0003` | EXIT response | Response | 实现服务端功能（A21 七帧线级重放；真客户端完整退出待归档） | [0x0003.md](game/client-to-server/0x0003.md) |
| `0x01` CMD | `0x000E` | `WALKOUT_PARTY_MEMBER` refusal | Response / `00 13` | 实现服务端拒绝分支；上游与自动化字节向量确认，A21 实机待验证 | [0x000E.md](game/client-to-server/0x000E.md) |
| `0x01` CMD | `0x0040` | `BUY_CERASHOP_ITEM` response | Response | 实现服务端功能（A21，宠物蛋实机成功；契约礼包、技能页、装扮、标志 2 限购及角色栏扩展待实机） | [CMD-0x0040.md](game/server-to-client/CMD-0x0040.md) |
| `0x01` CMD | `0x0041` | `GEN_CERATICKET` response | Response | 实现服务端功能（失败分支，待实机） | [0x0041.md](game/client-to-server/0x0041.md) |
| `0x01` CMD | `0x01CC` | `AVATAR_OPTION_CHANGE` response | Response | ClientStatic / CurrentImplementation / ClientVerified（选项提示） | [0x01CC.md](game/client-to-server/0x01CC.md) |
| `0x01` CMD | `0x01F3` | `USE_DYE` response | Response | ClientStatic / CurrentImplementation / ClientVerified（本人染色、洗色） | [0x01F3.md](game/client-to-server/0x01F3.md) |
| `0x00` NOTI | `0x01F7` | `SERVER_NOTICE_MESSAGE` | Notification | A21 mode 0 弹窗、3 浮动提示 ClientStatic；mode 2 聊天系统行在 #102 双人地图前置拒绝已实测 | [NOTI-0x01F7.md](game/server-to-client/NOTI-0x01F7.md) |
| `0x00` NOTI | `0x0289` | `HONOR_LEVEL_INFO` | Notification | A21 ClientVerified（荣誉进度、跨品级及同账号两名满级角色共享）；字段见 ClientStatic、WireCaptured | [NOTI-0x0289.md](game/server-to-client/NOTI-0x0289.md) |
| `0x00` NOTI | `0x0003` | `USER_STATE` | Notification | 实现服务端功能 | [NOTI-0x0003.md](game/server-to-client/NOTI-0x0003.md) |
| `0x00` NOTI | `0x0002` | `USERINFO` | Notification | ClientVerified（A21 subtype 0 城镇同屏、subtype 1 首房队友虚弱、subtype 3 角色详情） | [NOTI-0x0002.md](game/server-to-client/NOTI-0x0002.md) |
| `0x00` NOTI | `0x0006` | `USER_LEAVE` | Notification | WireCaptured（A21 双客户端正常退出的 2B 离场通知；跨区使用已被实机反证） | [NOTI-0x0006.md](game/server-to-client/NOTI-0x0006.md) |
| `0x00` NOTI | `0x0007` | `REQUEST_PEER` | Notification / 组队邀请 | ClientVerified（A21 邀请 UI、虚弱刻度；真实 body 待归档） | [NOTI-0x0007.md](game/server-to-client/NOTI-0x0007.md) |
| `0x00` NOTI | `0x0008` | `RESPONSE_PEER` | Notification / 接受回执 | Implemented（接受链 UI 通过；待逐帧归因） | [NOTI-0x0008.md](game/server-to-client/NOTI-0x0008.md) |
| `0x00` NOTI | `0x0017` | `USER_AREA` | Notification | 编码器保留，**选副本时不发**——A21 参照只在回城路上发 | [NOTI-0x0017.md](game/server-to-client/NOTI-0x0017.md) |
| `0x00` NOTI | `0x001A` | UDP/P2P host 槽位通告 | Notification | ClientVerified（A21 换队长时 slot 1；与 `0x0009 type=2` 成对验证） | [NOTI-0x001A.md](game/server-to-client/NOTI-0x001A.md) |
| `0x00` NOTI | `0x001B` | 进图选择状态 | Notification | A21 单人普通选图实帧 37B；普通选图在逐人权限后发，原生 WDM/DGN 候选过滤有 ClientStatic 证据，双人显示待实机 | [NOTI-0x001B.md](game/server-to-client/NOTI-0x001B.md) |
| `0x00` NOTI | `0x007C` | `ENTER_GAMEWORLD_COMPLETE` | **阶段闸点** | 双向验证结束 | [NOTI-0x007C.md](game/server-to-client/NOTI-0x007C.md) |
| `0x00` NOTI | `0x0009` | `PARTY_INFO` | Notification / baseline、refresh、settings、host-change、clear | ClientVerified（A21 type-0/type-1/type-2/clear；原生 ID `0x11` add/update/delete） | [NOTI-0x0009.md](game/server-to-client/NOTI-0x0009.md) |
| `0x00` NOTI | `0x000B` | `USER_UDP_IP_PORT` | Notification / 队员 P2P 端点 | Implemented（双端已上报建队 UI 通过；待逐帧归因/回落/P2P） | [NOTI-0x000B.md](game/server-to-client/NOTI-0x000B.md) |
| `0x00` NOTI | `0x0099` | `PARTY_MEMBER_REALTIME_INFO` | Notification / 队员实时摘要 | ClientVerified（A21 城镇名册与查询）；ClientStatic（队员虚弱缓存） | [NOTI-0x0099.md](game/server-to-client/NOTI-0x0099.md) |
| `0x00` NOTI | `0x000D` | `ITEM_LIST` | Notification / 入场背包快照 | ClientVerified（A21 101 字节条目及虚拟材料槽；本服账号材料在同账号换角后余额一致；本次换角 S2C body 未归档） | [NOTI-0x000D.md](game/server-to-client/NOTI-0x000D.md) |
| `0x00` NOTI | `0x000E` | `UPDATE_ITEM_LIST` | Notification | ClientVerified（A21 随身金币绝对值及已观察分解刷新；分解 S2C body 未归档）；2026-10-15 同格不同 ID 替换限制为 ClientStatic，先清后填修复为 CurrentImplementation、待实机 | [NOTI-0x000E.md](game/server-to-client/NOTI-0x000E.md) |
| `0x00` NOTI | `0x0016` | `USER_POSITION` | Notification / 兼作 `0x0023` 的应答 | 实现服务端功能 | [NOTI-0x0016.md](game/server-to-client/NOTI-0x0016.md) |
| `0x00` NOTI | `0x0018` | `AREA_USERS` | Notification | ClientVerified（A21 `[gate]` 私有、`[normal]` 共享投影；旧区权威移除待复验）；ClientStatic（批量关闭直播窗口） | [NOTI-0x0018.md](game/server-to-client/NOTI-0x0018.md) |
| `0x00` NOTI | `0x00CA` | `VILLAGE_OBJECT_LIST` | Notification | 实现服务端功能 | [NOTI-0x00CA.md](game/server-to-client/NOTI-0x00CA.md) |
| `0x00` NOTI | `0x0165` | `CHARAC_INVISIBLE_FALGS` | Notification | 实现服务端功能 | [NOTI-0x0165.md](game/server-to-client/NOTI-0x0165.md) |
| `0x00` NOTI | `0x021E` | `SET_USABLE_COUNT_INFO` | Notification | 实现服务端功能 | [NOTI-0x021E.md](game/server-to-client/NOTI-0x021E.md) |
| `0x00` NOTI | `0x0344` | `BUY_RESTRICT_ITEM_LIST`（A21 号，A12 为 `0x02DA`） | Notification | ClientStatic；限购实现／实机待验收 | [NOTI-0x0344.md](game/server-to-client/NOTI-0x0344.md) |
| `0x00` NOTI | `0x036A` | `CONTRACT_OF_CUBE_INFO`（A21 号，A12 为 `0x0300`） | Notification | 实现服务端功能 | [NOTI-0x036A.md](game/server-to-client/NOTI-0x036A.md) |
| `0x00` NOTI | `0x03C1` | `EQUIPMENT_RENTAL_LIST`（A21 号，A12 为 `0x0357`） | Notification | 实现服务端功能 | [NOTI-0x03C1.md](game/server-to-client/NOTI-0x03C1.md) |
| `0x00` NOTI | `0x0465` | `EPIC_BOOK_INFO` | Notification | 实现服务端功能 | [NOTI-0x0465.md](game/server-to-client/NOTI-0x0465.md) |
| `0x00` NOTI | `0x049A` | `ACCOUNT_DUNGEON_INOUT_COUNT` | Notification | ClientStatic 确认 5B 绝对余量。#538 候选已接 DGN6004 账号投影，待 A21 实机 | [NOTI-0x049A.md](game/server-to-client/NOTI-0x049A.md) |
| `0x01` CMD | `0x0239` | `SET_CLONE_TITLE`（闸点之后） | Notification-shaped CMD | 实现服务端功能 | [0x0239.md](game/client-to-server/0x0239.md) |
| `0x01` CMD | `0x0009` | `RECOVER_STAMINA` | Request / response | 恢复与契约额度已有实机；成功ACK补齐u32金币余额，修复待实机（2026-09-22） | [0x0009.md](game/client-to-server/0x0009.md) |
| `0x01` CMD | `0x036F` | `PREMIUM_SERVICE`（A21 号，A12 为 `0x0312`） | Notification-shaped CMD | 购买提交后及正常入场结束发送完整快照；续期/重登期限显示ClientVerified（2026-09-22用户实测） | [CMD-0x036F.md](game/server-to-client/CMD-0x036F.md) |

角色生命周期五条 CMD 的响应与其请求同 type、同属一次交换，因此记在各自的 C→S 文档内而不另建
S→C 文档；理由见
[角色生命周期协议族](patterns/character-lifecycle.md#为什么请求和响应写在同一个文档里)。

S→C 的 command 取自服务端编码器（`GameLoginResponseEncoder` / `AccountCharacterRosterResponseEncoder`
/ `GameExitResponseEncoder`），并与客户端注册表归属交叉核对一致——**抓包对 S→C 的 command
字节零信息**，日志里的 `hdr` 是证据强度标志而非 command，详见
[game-receive](patterns/game-receive.md#抓包对-sc-的-command-字节零信息)。

服务端实现映射：CMD/NOTI 语义位于 `Dfo.Server.Protocol.Game`。每个出站 Game message
只属于 `IGameCmdMessage` 或 `IGameNotiMessage`，专属 encoder 固定写入 `0x01` 或 `0x00`，
专属 sender 方法在调用点约束类别。`Dfo.Server.Networking` 仅以不透明 `Selector + Type`
拆帧、路由和编码；全部 C→S Game decoder 由 Protocol 的 CMD helper 注册。

## A12 内容的退场

服务端服务的是 **A21**，而本资料库的绝大部分结论得出于 **A12** 客户端。两者的协议身份
本身就不一样（见上一节），所以 A12 的内容是**脚手架**，不是记录。

规则：

1. 一条协议在 A12 和 A21 上都存在、且 A12 已经做过的，**暂时保留** A12 的内容；
2. 该协议在 A21 上重做完成后，**整块删除** A12 的内容；
3. 终态：树里不再有任何 A12 内容。

为了让第 3 步可验证而不是靠记性，A12 的人工内容被包在

```html
<!-- rks:a12:begin -->  …  <!-- rks:a12:end -->
```

之间，A21 原生的页面则带 `<!-- rks:origin:a21 -->`。进度用
[`check-a12-residue.py`](patterns/data/check-a12-residue.py) 查：

```
python patterns/data/check-a12-residue.py . --list-mixed
```

它把每页归为 `a12-only` / `mixed` / `a21` / `empty` 四态。**`mixed` 就是待清单**——
那些页已经记下了 A21 的差异，但上面的字段表还是 A12 的。

**机器区已切到 A21。** 2026-08-24 已对 A21 客户端镜像重跑身份普查与布局提取，当前页脚绑定
SHA-256 `1F8244D3…`。仍带 `rks:a12` 标记的是尚未迁完的**人工区**；用
`check-a12-residue.py` 继续追踪，不能再把机器区整体描述成 A12。

## 阶段与 A21

**2026-08-24。** 上表的「阶段」列是在 **A12** 客户端上确立的。服务端现在服务 **A21**，
两者在若干协议上并不一致（`0x007C` 的 body 长度、闸点之后能不能继续发、四个号的归属……），
逐条差异记在各自文档的 `## A21` 一节，流程层差异见
[进入世界](patterns/world-entry.md)。

历史行的「双向验证结束」默认描述 A12，不能直接视为 A21 已验证。
**2026-09-08：`0x0007 RETURN_SELECT_CHARACTER` 已取得当前 A21 指令证据，并完成两轮返回选人、
再次进入的实机验证**，上表单独标记 A21；见[本次实机记录](patterns/data/traces/a21-return-selection-live-20260908.md)。
其余协议应以各自最新证据判定，不再用“所有协议都未验证”的全局结论代替逐条状态。

> 上面这句原本还写着「没有对 A21 客户端做过静态普查」。那一条已经不成立：2026-08-24 对 A21
> 镜像重跑了完整的身份普查与布局提取（[锚点](patterns/data/probes/a21-census-anchors.md)），
> 整棵文档树的机器区都由它重生成；下面「清单的完整性」数字已在本轮按当前 TSV 重算。

### 2026-08-25：入场批次逐帧对齐

本仓的入场批次与 A21 参照会话已**逐帧对齐**：两侧各 66 帧，协议多重集差为空。过程与全表见
[逐帧对账](patterns/data/traces/a21-entry-batch-diff-20260825.md)，实机会话见
[进城实录](patterns/data/traces/a21-live-entry-20260825.md)。

这一轮里有两条**被推翻的旧结论**。旧证据已从协议结论删除；下表只作为“走过的弯路”保留，
不能再被引用为当前事实：

| 旧结论 | 出处 | 推翻它的证据 |
|---|---|---|
| `GAME_OPTION` 的大小差是数据差异，不是布局差异 | [a21-world-entry-20260823](patterns/data/traces/a21-world-entry-20260823.log) `[S]` 节 | 客户端自己发的 `CMD 0x00C5` body 是 **154 = 4 + 150**，即它的选项表就是 150 字节；服务端发 134 不会解析失败，但那不是同一张表 |
| `ITEM_LIST` 的大小差是数据差异 | 同上 | 参照主背包声明 14 条、条目区 1414 字节，`1414/101` 整除——条目宽度本身变了 |

两条都属于同一类误判：**「大小不同不等于布局不同」是对的，但它不是「大小不同就一定是数据」**。
判据是能不能用角色数据把差额算平；算不平就要继续查。

## 清单的完整性

上面两张表只列**已在线观察到**的协议，不是客户端支持的全集。两个方向都已做过全量普查，
且**每一条普查到的身份现在都有自己的文档**——见 [Game 协议全量索引](game/index.md)：

| 方向 | 锚点 | 结果 | 数据 |
|---|---|---|---|
| C→S | `MakeHeader` 构包点 | 1411 个调用点；1391 点解析为 **762 type**（`0x0000`–`0x04F6`），另有 20 个未解析点 | [protocol-identity.tsv](patterns/data/protocol-identity.tsv) |
| S→C | `Register` 注册点 + 两个运行时转发器 | 1515 点 / **1510 个 `(command,type)` 对**（CMD 671 + NOTI 839） | 同上 |

> **2026-08-16**：普查已重建为单一的[身份普查](patterns/data/census-identity.py)，
> 补上了此前缺的两样东西——每条记录的**族归属**（CMD 表 / NOTI 表），以及 439 个
> **运行时转发器**注册点。旧的两份 TSV 记载"尚未写回动态注册点"的缺口至此闭合。
> 这段是 2026-08-16 的 A12 历史里程碑（604 / 538 / 728 / 两表共有 389），不是当前 A21 计数。
> 当前统计以表中的 762 / 671 / 839 和 TSV 为准。全量索引的 C→S/CMD 文档数是 846，
> 因为它还纳入 84 个只有响应 handler、静态未找到请求 builder 的 CMD type；这不是 762 的另一种写法。

**S→C 不能只看一个 type 数字。** 客户端按帧头第 0 字节
（command）把入站帧分给两张互不相干的注册表，它们对应两个**协议族**：

| 协议族 | command | 方向 | 客户端注册表 | 已普查 type | 线上 `END` 值 |
|---|---|---|---|---:|---:|
| **CMD** | `0x01` | 双向（C→S 请求 / S→C 响应） | 表 A | 671 | 1271 |
| **NOTI** | `0x00` | **仅 S→C**（服务端推送） | 表 B | 839 | 1218 |

末列是 A21 `NOTI 0x0001` 实帧携带的枚举 `END` 值，不是“已注册数量”或数组容量：CMD 为
`CmdPacketType.END = 1271`，NOTI 为 `NotiPacketType.END = 1218`。枚举成员数、可见注册身份数
与线上 END 值是三个不同口径，不能相互替代。

**客户端只发 CMD**——`MakeHeader`（所有出站帧唯一必经点）把 command 写死成 `1`。
所以 C→S 的 762 个已解析静态构包 type 全部属于 CMD 族；最大值为 `0x04F6`。像手写记录
[`0x0084`](game/client-to-server/0x0084.md) 这样的混淆区构包器仍可能落在普查盲区。

证据、分表依据与三条独立佐证见
[game-receive 的 CMD 与 NOTI](patterns/game-receive.md#两张注册表--cmd-与-noti)。

**写 S→C 的 CMD 响应前必读**：每一条 CMD 的 body 都以两字节结果信封开头
（`u8 ok`，`ok == 0` 时再加 `u8 reason`），由客户端接收层在分发之前读掉，各 type 的载荷从
第 2 或第 3 字节才开始。把状态码直接放首字节会被读成"成功"，拒绝时漏掉 reason 字节会
**吃掉下一帧的首字节**。规则与指令见
[game-receive 的两字节结果信封](patterns/game-receive.md#cmd-body-的两字节结果信封每一条-cmd-都有)。
NOTI 没有信封。

方法见 [game-frame](patterns/game-frame.md) 与 [game-receive](patterns/game-receive.md)。
所有数字仍是**下限**：C→S 有被混淆到第二代码区、扫不到的构包器（已观察到的 C→S `0x0002`
就是其一）；S→C 的 handler 虽然拿不到帧缓冲，但会从全局入站流里取字段（读取原语见
[game-receive](patterns/game-receive.md#入站流与读取原语sc-的取字段方式)），
约 25% 的 handler 完全不读 body，这部分布局无法从指令推出。
上表的 671 / 839 已包含运行时注册点，且**已写回**
[protocol-identity.tsv](patterns/data/protocol-identity.tsv)。

因此本清单的作用是"哪些协议已经在做/做完"，不是"客户端有哪些协议"；后者查
[Game 协议全量索引](game/index.md)。挑下一条协议时应先在索引里查它的构包点/handler 入口
与 body 初稿，再决定是否需要抓包。

### 族文档中的早期候选

下表保留最初按族推进时的候选入口。`SELECT_CHARACTER` 现已实现，且其中部分条目已经进入上方进度表
或当前服务端接入覆盖区；“列在这里”不再表示客户端不可达或服务端未实现。当前状态必须以各协议页、
上方进度表和本页末尾的机器覆盖区交叉判断。

| Command | Type | 方向 | 名称 | 文档 |
|---:|---:|---|---|---|
| `0x01` CMD | `0x00C5` | C→S | 主游戏选项上传 | [game-settings](patterns/game-settings.md) |
| `0x01` CMD | `0x00C6` | C→S | 键位文本上传（A21） | 同上 |
| `0x01` CMD | `0x0170` | C→S | 快速聊天上传（带 bankIndex） | 同上 |
| `0x01` CMD | `0x01C0` | C→S | 角色设置上传 | 同上 |
| `0x00` NOTI | `0x00AD` | S→C | 主游戏选项与两个快捷聊天bank下发（旧否证已撤回） | 同上 |
| `0x00` NOTI | `0x01C7` | S→C | 按键设置下发 | 同上 |
| `0x00` NOTI | `0x0187` | S→C | 角色设置下发 | 同上 |

## 命名与身份

- 名称来源必须可区分。**2026-08-16 起本清单内已无描述性命名**：当前 A21 上游枚举表含
  `CmdPacketType` 1272 个成员与 `NotiPacketType` 1219 个成员，覆盖了本轮普查身份的命名，
  此前的三个描述性命名均已换成官方名并在各自文档保留旧名映射：

  | 旧的描述性命名 | 官方名 | 文档 |
  |---|---|---|
  | `CLIENT_SPEC_PROFILE` | `FRAME_LAG_STATISTICS` | [0x00C2.md](game/client-to-server/0x00C2.md) |
  | `CLIENT_HARDWARE_DETAIL` | `COMPATIBILITY_INDEX` | [0x01DD.md](game/client-to-server/0x01DD.md) |
  | 荣誉等级下发 | `HONOR_LEVEL_INFO` | [NOTI-0x0289.md](game/server-to-client/NOTI-0x0289.md) |

  另有四条此前记为"未命名"的协议取得官方名：`0x008F` `CHANGE_TUTORIAL_FLAG`、
  `0x00FA` `LODING_TIME_REPORT`、`0x0117` `LAG_STATISTICS`、`0x02A8` `LOAD_EXTEND_CHARACS`。
  枚举值即 wire type——该映射经本清单中 16 条已双向验证协议交叉核对，含同号异义样例，零错位。
  **名称到位不等于字段到位**：官方名说明协议整体是什么，不说明每个字段是什么。
- 同一 type 在另一方向或端点出现时，必须新增独立行和独立文档，不能覆盖已有含义。
  `0x0001`、`0x0002`、`0x0003` 都已在两个方向观察到，即为此例。
- `未知` 行没有文档链接。它们的已知观察（长度、时机、字节片段）记在下方"未知协议的现有
  观察"里，避免重复发现；一旦开始逆向，就为它建独立文档并把观察搬进去。

## 未知协议的现有观察

采样自 2026-08-14 / 2026-08-15 四次实机会话（登录 → 角色列表 → 退出），使用
`[FrameCapture]` 全量双向抓包。**方向与长度是实测的**，语义均未确认。

### 登录握手段

| Type | 方向 | Body | 观察 |
|---:|---|---:|---|
| `0x0001` | C→S | 73 | LOGIN。历史参照样本含旧账号凭证与启动参数 auth hash（样本不得入库）；当前服务端沿用两个 DString 的线格式，解释为临时 `mId` 与一次性 `ticket` |
| `0x0002` | S→C | 18 | 角色列表；样本为空名单。`0x0008` `mode=2` 的响应；服务端编码器含旧服移植的字面量尾部，未验证 |
| `0x0002` | C→S | 31 | **已定名、实现并 ClientVerified：`SET_UDP_IP_PORT`**。15 字节端点前缀为 NAT、内/外 IPv4、BE 网络序端口、LE MTU；其后身份尾部原样保留。2026-09-15 双客户端 socket 对照确认 `F5 7A → 62842`、`D8 AD → 55469`，纠正了旧 type 5 样本未经 socket 对照得出的 LE 误判；同日第二实例实测上报 MTU `512`，与客户端静态确认的 `{512, 1024, 1280, 1472}` 四档一致。当前 decoder/handler 将端点归属精确 Game Session；Party 只沿角色的当前 Session 链投影端点。客户端是否要求同 type CMD response 仍无证据，但当前无回包路径已被实际接受。构包器仍位于静态普查未覆盖的第二代码区，详见协议页。 |

### 退出 flush 段

客户端**正常退出**时按固定顺序发出（Confirmed，四次会话逐帧一致）：

```text
0x0002(31B) → 0x00C2(361B) → 0x00FA(50B) → 0x0117(12B) → 0x0003 EXIT ⇄ → 0x008F(5B)
```

四条都已建独立文档：`0x00C2` / `0x00FA` / `0x008F` 均已双向验证结束，`0x0117` 仍为未知。
`0x008F` 严格说不属于 flush——它是 EXIT **响应**的反应，详见其文档。

> **A21 的这一段不一样（2026-08-27 实测）。** 顺序是
> `0x02EF(424B) → 0x00C2(362B) → 0x045C(21B) → 0x00FA(56B) → 0x0117(61B) → 0x0003 EXIT ⇄ → 0x02B3(1B)`，
> 且 **`0x00C2` 是 362 字节而不是 361**——A21 的包头比 A12 多一字节。本仓按 361 解码抛异常、
> **连接被拆**，表现是玩家在城里按退出游戏卡死。详见
> [0x00C2](game/client-to-server/0x00C2.md#a21包头是-25-字节不是-24--而且读错会掉线)
> 与 [a21-exit-and-return-20260827](patterns/data/traces/a21-exit-and-return-20260827.md)。

| Type | 方向 | Body | 观察 |
|---:|---|---:|---|
| `0x0003` | C→S | 1 | EXIT 请求（`00`）。服务端已实现 |
| `0x0003` | S→C | 1 | EXIT 响应（`01`）。服务端已实现；目前唯一已观察到的**有响应**对 |

只进频道并停留在角色列表的会话不会出现 flush 段；**强制结束进程也不会触发 flush**。
要采样退出序列的协议，必须走游戏内正常退出。

### 抓包并不完整：seq 4 与 seq 6（**已解决**）

五次会话的发送 seq 全部形如 `0…3, 5, 7, 8, …`——**seq 4 与 seq 6 从未被抓到**。
seq 只在真正发送时递增（第五次会话少发一帧，其后每个 seq 都相应下移一位，证明了这一点），
所以这两个号确实被某次发送消耗了，只是抓包看不到。

抓包引擎挂在 `Cipher::Encrypt` 上，因此**任何不走加密路径的发送都会漏**。
影响范围：可以断言"某两帧之间没有**入站**帧"（入站有独立的 Decrypt 钩子），
但**不能**断言"客户端只发了这些帧"。各协议记录里的"无响应"结论不受影响，
"发送序列完整"这类表述则必须留有余地。

**2026-08-16 补上了缺的那一半仪器。** 服务端此前对没有 decoder 的入站帧是静默丢弃——
不记日志、不回字节；补上「未识别入站帧」日志后，这两帧当场现形：

| seq | Type | Body | 文档 |
|---:|---:|---:|---|
| 4 | `0x0286` | 0 | [0x0286.md](game/client-to-server/0x0286.md) |
| 6 | `0x01BA` | 0 | [0x01BA.md](game/client-to-server/0x01BA.md) |
| 7 | `0x0002` | 31 | 见上「登录握手段」 |

客户端侧仍只记到 `0,1,2,3,5`，两边拼起来正好连续 `0–7`。

上面关于抓包的限制**依然成立**，但现在有了互补的第二个仪器：**服务端入站日志记录一切实际到达
的字节，不管发送方走没走加密**。两者盲区不重叠，合起来才能断言"客户端确实什么都没发"。
方法上的推论见
[角色生命周期协议族](patterns/character-lifecycle.md#顺带解决的旧悬案seq-4-与-seq-6)。

### 2026-08-26：副本段

`0x000F` / `0x0010` / `0x008F` / `0x0252` / `0x0025` / `0x00BF` 及其回包在**线级**上已与 A21
参照逐帧同形，见[副本段对照](patterns/data/traces/a21-dungeon-wire-20260826.md)。
**尚未由真客户端确认**——线级重放证明服务端答了什么，不证明客户端接受什么。

同时修掉一处会让排查代价极高的形状：解码器抛出的异常此前没有报告路径，
表现为连接静默消失。详见[进入世界](patterns/world-entry.md#断线的机制)。

## 当前服务端接入覆盖（实现现状，不是协议真相）

这张表补足上方进度表没有承担的代码覆盖职责。自动检查以此区与当前源码对账；发现差异后仍需回到 A21 逆向、线级记录与真实客户端行为裁决，不能按代码反推协议。

<!-- rks:server-coverage:begin -->

> **本区由 `patterns/data/check-server-documentation-sync.py --write-catalog` 从当前
> `Dfo.Server.Protocol` 接入面生成。**它只回答“代码目前注册/可发送什么”，不证明
> type、布局、响应或客户端效果正确；成熟度仍以本页上方进度表和协议页证据为准。

### C→S：已注册 decoder

| Command | Type | 当前代码入口 | 证据边界 | 文档 |
|---:|---:|---|---|---|
| `0x01` | `0x0001` | `GameLoginMessageDecoder` | 仅证明 decoder 已注册 | [0x0001](game/client-to-server/0x0001.md) |
| `0x01` | `0x0002` | `SetUdpIpPortDecoder` | 仅证明 decoder 已注册 | [0x0002](game/client-to-server/0x0002.md) |
| `0x01` | `0x0003` | `GameExitMessageDecoder` | 仅证明 decoder 已注册 | [0x0003](game/client-to-server/0x0003.md) |
| `0x01` | `0x0004` | `SelectCharacterMessageDecoder` | 仅证明 decoder 已注册 | [0x0004](game/client-to-server/0x0004.md) |
| `0x01` | `0x0005` | `CreateCharacterMessageDecoder` | 仅证明 decoder 已注册 | [0x0005](game/client-to-server/0x0005.md) |
| `0x01` | `0x0006` | `DeleteCharacterMessageDecoder` | 仅证明 decoder 已注册 | [0x0006](game/client-to-server/0x0006.md) |
| `0x01` | `0x0007` | `ReturnToSelectionMessageDecoder` | 仅证明 decoder 已注册 | [0x0007](game/client-to-server/0x0007.md) |
| `0x01` | `0x0008` | `GetUserInfoMessageDecoder` | 仅证明 decoder 已注册 | [0x0008](game/client-to-server/0x0008.md) |
| `0x01` | `0x0009` | `RecoverStaminaDecoder` | 仅证明 decoder 已注册 | [0x0009](game/client-to-server/0x0009.md) |
| `0x01` | `0x000A` | `RequestPeerDecoder` | 仅证明 decoder 已注册 | [0x000A](game/client-to-server/0x000A.md) |
| `0x01` | `0x000B` | `ResponsePeerDecoder` | 仅证明 decoder 已注册 | [0x000B](game/client-to-server/0x000B.md) |
| `0x01` | `0x000C` | `SetPartyInfoDecoder` | 仅证明 decoder 已注册 | [0x000C](game/client-to-server/0x000C.md) |
| `0x01` | `0x000D` | `LeavePartyDecoder` | 仅证明 decoder 已注册 | [0x000D](game/client-to-server/0x000D.md) |
| `0x01` | `0x000E` | `RemovePartyMemberDecoder` | 仅证明 decoder 已注册 | [0x000E](game/client-to-server/0x000E.md) |
| `0x01` | `0x000F` | `EnterSelectDungeonDecoder` | 仅证明 decoder 已注册 | [0x000F](game/client-to-server/0x000F.md) |
| `0x01` | `0x0010` | `SelectDungeonDecoder` | 仅证明 decoder 已注册 | [0x0010](game/client-to-server/0x0010.md) |
| `0x01` | `0x0012` | `DeleteItemMessageDecoder` | 仅证明 decoder 已注册 | [0x0012](game/client-to-server/0x0012.md) |
| `0x01` | `0x0013` | `MoveItemSpaceDecoder` | 仅证明 decoder 已注册 | [0x0013](game/client-to-server/0x0013.md) |
| `0x01` | `0x0014` | `SortItemMessageDecoder` | 仅证明 decoder 已注册 | [0x0014](game/client-to-server/0x0014.md) |
| `0x01` | `0x0015` | `BuyItemMessageDecoder` | 仅证明 decoder 已注册 | [0x0015](game/client-to-server/0x0015.md) |
| `0x01` | `0x0016` | `SellItemMessageDecoder` | 仅证明 decoder 已注册 | [0x0016](game/client-to-server/0x0016.md) |
| `0x01` | `0x0017` | `RepairItemMessageDecoder` | 仅证明 decoder 已注册 | [0x0017](game/client-to-server/0x0017.md) |
| `0x01` | `0x0019` | `CompoundItemDecoder` | 仅证明 decoder 已注册 | [0x0019](game/client-to-server/0x0019.md) |
| `0x01` | `0x001A` | `DisjointItemMessageDecoder` | 仅证明 decoder 已注册 | [0x001A](game/client-to-server/0x001A.md) |
| `0x01` | `0x001B` | `LotteryOpeningDecoder` | 仅证明 decoder 已注册 | [0x001B](game/client-to-server/0x001B.md) |
| `0x01` | `0x001C` | `ChangeSkillSlotDecoder` | 仅证明 decoder 已注册 | [0x001C](game/client-to-server/0x001C.md) |
| `0x01` | `0x001D` | `LearnSkillMessageDecoder` | 仅证明 decoder 已注册 | [0x001D](game/client-to-server/0x001D.md) |
| `0x01` | `0x001E` | `IncreaseStatusDecoder` | 仅证明 decoder 已注册 | [0x001E](game/client-to-server/0x001E.md) |
| `0x01` | `0x001F` | `AcceptQuestMessageDecoder` | 仅证明 decoder 已注册 | [0x001F](game/client-to-server/0x001F.md) |
| `0x01` | `0x0020` | `GiveUpQuestMessageDecoder` | 仅证明 decoder 已注册 | [0x0020](game/client-to-server/0x0020.md) |
| `0x01` | `0x0021` | `SetQuestTriggerMessageDecoder` | 仅证明 decoder 已注册 | [0x0021](game/client-to-server/0x0021.md) |
| `0x01` | `0x0022` | `FinishQuestMessageDecoder` | 仅证明 decoder 已注册 | [0x0022](game/client-to-server/0x0022.md) |
| `0x01` | `0x0023` | `SetUserPositionDecoder` | 仅证明 decoder 已注册 | [0x0023](game/client-to-server/0x0023.md) |
| `0x01` | `0x0024` | `SetUserAreaDecoder` | 仅证明 decoder 已注册 | [0x0024](game/client-to-server/0x0024.md) |
| `0x01` | `0x0025` | `FinishLoadingDecoder` | 仅证明 decoder 已注册 | [0x0025](game/client-to-server/0x0025.md) |
| `0x01` | `0x0026` | `UseSkillDecoder` | 仅证明 decoder 已注册 | [0x0026](game/client-to-server/0x0026.md) |
| `0x01` | `0x0027` | `MonsterDeathDecoder` | 仅证明 decoder 已注册 | [0x0027](game/client-to-server/0x0027.md) |
| `0x01` | `0x0028` | `CharacterDeathDecoder` | 仅证明 decoder 已注册 | [0x0028](game/client-to-server/0x0028.md) |
| `0x01` | `0x0029` | `UseRevivalCoinDecoder` | 仅证明 decoder 已注册 | [0x0029](game/client-to-server/0x0029.md) |
| `0x01` | `0x002A` | `GiveUpGameDecoder` | 仅证明 decoder 已注册 | [0x002A](game/client-to-server/0x002A.md) |
| `0x01` | `0x002B` | `GetItemDecoder` | A21 勇者确认与掷点已有双端实帧。本服组队掷点经双 A21 验收，已见队友获胜 | [0x002B](game/client-to-server/0x002B.md) |
| `0x01` | `0x002C` | `UseStackableDecoder` | 仅证明 decoder 已注册 | [0x002C](game/client-to-server/0x002C.md) |
| `0x01` | `0x002D` | `MoveMapDecoder` | 仅证明 decoder 已注册 | [0x002D](game/client-to-server/0x002D.md) |
| `0x01` | `0x002E` | `SetPlayResultDecoder` | 仅证明 decoder 已注册 | [0x002E](game/client-to-server/0x002E.md) |
| `0x01` | `0x0030` | `DecreaseDurabilityMessageDecoder` | 仅证明 decoder 已注册 | [0x0030](game/client-to-server/0x0030.md) |
| `0x01` | `0x003F` | `CeraQueryDecoder` | 仅证明 decoder 已注册 | [0x003F](game/client-to-server/0x003F.md) |
| `0x01` | `0x0040` | `CeraShopPurchaseMessageDecoder` | 仅证明 decoder 已注册 | [0x0040](game/client-to-server/0x0040.md) |
| `0x01` | `0x0041` | `GenCeraTicketMessageDecoder` | 仅证明 decoder 已注册 | [0x0041](game/client-to-server/0x0041.md) |
| `0x01` | `0x0045` | `ScoreScrollStateDecoder` | 仅证明 decoder 已注册 | [0x0045](game/client-to-server/0x0045.md) |
| `0x01` | `0x0046` | `CardSelectRightStateDecoder` | 仅证明 decoder 已注册 | [0x0046](game/client-to-server/0x0046.md) |
| `0x01` | `0x0047` | `SelectCardDecoder` | 仅证明 decoder 已注册 | [0x0047](game/client-to-server/0x0047.md) |
| `0x01` | `0x0048` | `EplpCommandDecoder` | 仅证明 decoder 已注册 | [0x0048](game/client-to-server/0x0048.md) |
| `0x01` | `0x0050` | `ReinforceItemMessageDecoder` | 仅证明 decoder 已注册 | [0x0050](game/client-to-server/0x0050.md) |
| `0x01` | `0x0051` | `ResetItemQualityDecoder` | 仅证明 decoder 已注册 | [0x0051](game/client-to-server/0x0051.md) |
| `0x01` | `0x005E` | `MailboxSendDecoder` | 仅证明 decoder 已注册 | [0x005E](game/client-to-server/0x005E.md) |
| `0x01` | `0x005F` | `MailboxClaimDecoder` | 仅证明 decoder 已注册 | [0x005F](game/client-to-server/0x005F.md) |
| `0x01` | `0x0060` | `MailboxOpenDecoder` | 仅证明 decoder 已注册 | [0x0060](game/client-to-server/0x0060.md) |
| `0x01` | `0x0063` | `AvatarCompoundDecoder` | 仅证明 decoder 已注册 | [0x0063](game/client-to-server/0x0063.md) |
| `0x01` | `0x0064` | `RenameCreatureMessageDecoder` | 仅证明 decoder 已注册 | [0x0064](game/client-to-server/0x0064.md) |
| `0x01` | `0x0065` | `CreatureResponseReportDecoder` | 仅证明 decoder 已注册 | [0x0065](game/client-to-server/0x0065.md) |
| `0x01` | `0x0066` | `HatchCreatureMessageDecoder` | 仅证明 decoder 已注册 | [0x0066](game/client-to-server/0x0066.md) |
| `0x01` | `0x0075` | `BossDieCheckDecoder` | 仅证明 decoder 已注册 | [0x0075](game/client-to-server/0x0075.md) |
| `0x01` | `0x0076` | `RegisterBlacklistDecoder` | 仅证明 decoder 已注册 | [0x0076](game/client-to-server/0x0076.md) |
| `0x01` | `0x0077` | `DeleteBlacklistDecoder` | 仅证明 decoder 已注册 | [0x0077](game/client-to-server/0x0077.md) |
| `0x01` | `0x0078` | `BlacklistListDecoder` | 仅证明 decoder 已注册 | [0x0078](game/client-to-server/0x0078.md) |
| `0x01` | `0x0079` | `ChangePartyLeaderDecoder` | 仅证明 decoder 已注册 | [0x0079](game/client-to-server/0x0079.md) |
| `0x01` | `0x007A` | `CreatureScriptMessageReportDecoder` | 仅证明 decoder 已注册 | [0x007A](game/client-to-server/0x007A.md) |
| `0x01` | `0x007B` | `CharacterStatisticDecoder` | 仅证明 decoder 已注册 | [0x007B](game/client-to-server/0x007B.md) |
| `0x01` | `0x0087` | `RenameCharacterDecoder` | 仅证明 decoder 已注册 | [0x0087](game/client-to-server/0x0087.md) |
| `0x01` | `0x0084` | `BackToVillageDecoder` | 仅证明 decoder 已注册 | [0x0084](game/client-to-server/0x0084.md) |
| `0x01` | `0x0086` | `MailboxActionDecoder` | 仅证明 decoder 已注册 | [0x0086](game/client-to-server/0x0086.md) |
| `0x01` | `0x0088` | `CeraShopRecipientDecoder` | 仅证明 decoder 已注册 | [0x0088](game/client-to-server/0x0088.md) |
| `0x01` | `0x008F` | `TaggedIdReportMessageDecoder` | 仅证明 decoder 已注册 | [0x008F](game/client-to-server/0x008F.md) |
| `0x01` | `0x009F` | `IllusionTowerStageDecoder` | 仅证明 decoder 已注册 | [0x009F](game/client-to-server/0x009F.md) |
| `0x01` | `0x00A0` | `PackageOpeningDecoder` | 仅证明 decoder 已注册 | [0x00A0](game/client-to-server/0x00A0.md) |
| `0x01` | `0x00A6` | `CallPartyMemberRealtimeInfoDecoder` | 仅证明 decoder 已注册 | [0x00A6](game/client-to-server/0x00A6.md) |
| `0x01` | `0x00AB` | `ClientSpecStatisticMessageDecoder` | 仅证明 decoder 已注册 | [0x00AB](game/client-to-server/0x00AB.md) |
| `0x01` | `0x00BF` | `StoryPauseDecoder` | 仅证明 decoder 已注册 | [0x00BF](game/client-to-server/0x00BF.md) |
| `0x01` | `0x00C2` | `ClientSpecProfileMessageDecoder` | 仅证明 decoder 已注册 | [0x00C2](game/client-to-server/0x00C2.md) |
| `0x01` | `0x00C5` | `SaveGameOption1MessageDecoder` | 仅证明 decoder 已注册 | [0x00C5](game/client-to-server/0x00C5.md) |
| `0x01` | `0x00C6` | `SaveHotkeysDecoder` | 仅证明 decoder 已注册 | [0x00C6](game/client-to-server/0x00C6.md) |
| `0x01` | `0x00C9` | `ItemSocketDecoder` | 仅证明 decoder 已注册 | [0x00C9](game/client-to-server/0x00C9.md) |
| `0x01` | `0x00CA` | `AvatarDisjointDecoder` | 仅证明 decoder 已注册 | [0x00CA](game/client-to-server/0x00CA.md) |
| `0x01` | `0x00CC` | `PurifyItemDecoder` | 仅证明 decoder 已注册 | [0x00CC](game/client-to-server/0x00CC.md) |
| `0x01` | `0x00CD` | `InvestAmplifyOptionDecoder` | 仅证明 decoder 已注册 | [0x00CD](game/client-to-server/0x00CD.md) |
| `0x01` | `0x00CE` | `ItemSocketDecoder` | 仅证明 decoder 已注册 | [0x00CE](game/client-to-server/0x00CE.md) |
| `0x01` | `0x00CF` | `DailyReviveCoinDecoder` | 仅证明 decoder 已注册 | [0x00CF](game/client-to-server/0x00CF.md) |
| `0x01` | `0x00D0` | `MagicBoxSingleOpeningDecoder` | 仅证明 decoder 已注册 | [0x00D0](game/client-to-server/0x00D0.md) |
| `0x01` | `0x00D4` | `TownDisguiseCancelDecoder` | A21 静态空正文，通用 COS 已接解除，原生解除帧待采集 | [0x00D4](game/client-to-server/0x00D4.md) |
| `0x01` | `0x00D7` | `VendingMachineDecoder` | 仅证明 decoder 已注册 | [0x00D7](game/client-to-server/0x00D7.md) |
| `0x01` | `0x00D9` | `OverflowInfoDecoder` | 仅证明 decoder 已注册 | [0x00D9](game/client-to-server/0x00D9.md) |
| `0x01` | `0x00ED` | `TeleportDecoder` | 仅证明 decoder 已注册 | [0x00ED](game/client-to-server/0x00ED.md) |
| `0x01` | `0x00FA` | `SessionMetricsMessageDecoder` | 仅证明 decoder 已注册 | [0x00FA](game/client-to-server/0x00FA.md) |
| `0x01` | `0x00FB` | `SharedEffectDecoder` | 仅证明 decoder 已注册 | [0x00FB](game/client-to-server/0x00FB.md) |
| `0x01` | `0x00FE` | `CharacterMoodDecoder` | 仅证明 decoder 已注册 | [0x00FE](game/client-to-server/0x00FE.md) |
| `0x01` | `0x00FF` | `AltarDeathBatchDecoder` | 仅证明 decoder 已注册 | [0x00FF](game/client-to-server/0x00FF.md) |
| `0x01` | `0x0102` | `AltarPrepareDecoder` | 仅证明 decoder 已注册 | [0x0102](game/client-to-server/0x0102.md) |
| `0x01` | `0x0104` | `SwitchSkillBuildDecoder` | 仅证明 decoder 已注册 | [0x0104](game/client-to-server/0x0104.md) |
| `0x01` | `0x010B` | `LockEquipmentDecoder` | 仅证明 decoder 已注册 | [0x010B](game/client-to-server/0x010B.md) |
| `0x01` | `0x010C` | `RequestEquipmentUnlockDecoder` | 仅证明 decoder 已注册 | [0x010C](game/client-to-server/0x010C.md) |
| `0x01` | `0x010D` | `CancelEquipmentUnlockDecoder` | 仅证明 decoder 已注册 | [0x010D](game/client-to-server/0x010D.md) |
| `0x01` | `0x0110` | `EnchantByBeadDecoder` | 仅证明 decoder 已注册 | [0x0110](game/client-to-server/0x0110.md) |
| `0x01` | `0x0117` | `LagStatisticsDecoder` | 仅证明 decoder 已注册 | [0x0117](game/client-to-server/0x0117.md) |
| `0x01` | `0x011B` | `PiDecoder` | 仅证明 decoder 已注册 | [0x011B](game/client-to-server/0x011B.md) |
| `0x01` | `0x0122` | `AddFriendDecoder` | 仅证明 decoder 已注册 | [0x0122](game/client-to-server/0x0122.md) |
| `0x01` | `0x0123` | `DeleteFriendDecoder` | 仅证明 decoder 已注册 | [0x0123](game/client-to-server/0x0123.md) |
| `0x01` | `0x0131` | `WarehouseDecoder` | 仅证明 decoder 已注册 | [0x0131](game/client-to-server/0x0131.md) |
| `0x01` | `0x0132` | `WarehouseDecoder` | 仅证明 decoder 已注册 | [0x0132](game/client-to-server/0x0132.md) |
| `0x01` | `0x0133` | `WarehouseDecoder` | 仅证明 decoder 已注册 | [0x0133](game/client-to-server/0x0133.md) |
| `0x01` | `0x0134` | `WarehouseDecoder` | 仅证明 decoder 已注册 | [0x0134](game/client-to-server/0x0134.md) |
| `0x01` | `0x013B` | `MailboxSendMultiDecoder` | 仅证明 decoder 已注册 | [0x013B](game/client-to-server/0x013B.md) |
| `0x01` | `0x013D` | `AltarDifficultyDecoder` | 仅证明 decoder 已注册 | [0x013D](game/client-to-server/0x013D.md) |
| `0x01` | `0x016C` | `SeriaCommissionCheckDecoder` | CurrentImplementation，委托检查候选 | [0x016C](game/client-to-server/0x016C.md) |
| `0x01` | `0x0144` | `MailboxQueryDecoder` | 仅证明 decoder 已注册 | [0x0144](game/client-to-server/0x0144.md) |
| `0x01` | `0x014B` | `CustomizeSkillCommandsDecoder` | 仅证明 decoder 已注册 | [0x014B](game/client-to-server/0x014B.md) |
| `0x01` | `0x014C` | `ResetSkillCommandsDecoder` | 仅证明 decoder 已注册 | [0x014C](game/client-to-server/0x014C.md) |
| `0x01` | `0x0170` | `SaveQuickChatDecoder` | 仅证明 decoder 已注册 | [0x0170](game/client-to-server/0x0170.md) |
| `0x01` | `0x0191` | `UnsealRandomOptionDecoder` | 仅证明 decoder 已注册 | [0x0191](game/client-to-server/0x0191.md) |
| `0x01` | `0x0198` | `WarehouseDecoder` | 仅证明 decoder 已注册 | [0x0198](game/client-to-server/0x0198.md) |
| `0x01` | `0x019C` | `StoreTitleDecoder` | 仅证明 decoder 已注册 | [0x019C](game/client-to-server/0x019C.md) |
| `0x01` | `0x019D` | `WithdrawTitleDecoder` | 仅证明 decoder 已注册 | [0x019D](game/client-to-server/0x019D.md) |
| `0x01` | `0x019E` | `MonsterCardCompoundDecoder` | 仅证明 decoder 已注册 | [0x019E](game/client-to-server/0x019E.md) |
| `0x01` | `0x01A1` | `AchievementTriggerDecoder` | 仅证明 decoder 已注册 | [0x01A1](game/client-to-server/0x01A1.md) |
| `0x01` | `0x01A2` | `LevelUpTicketDecoder` | 仅证明 decoder 已注册 | [0x01A2](game/client-to-server/0x01A2.md) |
| `0x01` | `0x01A8` | `QueryTitleBookDecoder` | 仅证明 decoder 已注册 | [0x01A8](game/client-to-server/0x01A8.md) |
| `0x01` | `0x01AF` | `WarehouseDecoder` | 仅证明 decoder 已注册 | [0x01AF](game/client-to-server/0x01AF.md) |
| `0x01` | `0x01B6` | `ChangeRandomOptionDecoder` | 仅证明 decoder 已注册 | [0x01B6](game/client-to-server/0x01B6.md) |
| `0x01` | `0x01B7` | `ForgingDecoder` | 仅证明 decoder 已注册 | [0x01B7](game/client-to-server/0x01B7.md) |
| `0x01` | `0x01BA` | `MercenaryInfoMessageDecoder` | 仅证明 decoder 已注册 | [0x01BA](game/client-to-server/0x01BA.md) |
| `0x01` | `0x01E5` | `AccountStrikerSkillInfoDecoder` | 仅证明 decoder 已注册 | [0x01E5](game/client-to-server/0x01E5.md) |
| `0x01` | `0x01E6` | `CraneStartDecoder` | 仅证明 decoder 已注册 | [0x01E6](game/client-to-server/0x01E6.md) |
| `0x01` | `0x01E7` | `CranePickupDecoder` | 仅证明 decoder 已注册 | [0x01E7](game/client-to-server/0x01E7.md) |
| `0x01` | `0x01E8` | `AccountStrikerSelectDecoder` | 仅证明 decoder 已注册 | [0x01E8](game/client-to-server/0x01E8.md) |
| `0x01` | `0x01C0` | `SaveCharacterOptionDecoder` | 仅证明 decoder 已注册 | [0x01C0](game/client-to-server/0x01C0.md) |
| `0x01` | `0x01FE` | `ActivateCharacterRenameCardDecoder` | 仅证明 decoder 已注册 | [0x01FE](game/client-to-server/0x01FE.md) |
| `0x01` | `0x01FD` | `SaveDarkKnightComboDecoder` | 仅证明 decoder 已注册 | [0x01FD](game/client-to-server/0x01FD.md) |
| `0x01` | `0x01FF` | `ResetDarkKnightExtensionDecoder` | 仅证明 decoder 已注册 | [0x01FF](game/client-to-server/0x01FF.md) |
| `0x01` | `0x01C8` | `ResetRandomOptionDecoder` | 仅证明 decoder 已注册 | [0x01C8](game/client-to-server/0x01C8.md) |
| `0x01` | `0x01CA` | `TournamentStatusDecoder` | 仅证明 decoder 已注册 | [0x01CA](game/client-to-server/0x01CA.md) |
| `0x01` | `0x01CB` | `TournamentSelectionDecoder` | 仅证明 decoder 已注册 | [0x01CB](game/client-to-server/0x01CB.md) |
| `0x01` | `0x01DD` | `ClientHardwareDetailMessageDecoder` | 仅证明 decoder 已注册 | [0x01DD](game/client-to-server/0x01DD.md) |
| `0x01` | `0x01DE` | `NoticeSeenDecoder` | 仅证明 decoder 已注册 | [0x01DE](game/client-to-server/0x01DE.md) |
| `0x01` | `0x01E4` | `TutorialLevelUpDecoder` | 仅证明 decoder 已注册 | [0x01E4](game/client-to-server/0x01E4.md) |
| `0x01` | `0x01F7` | `CareerChangeBookDecoder` | 仅证明 decoder 已注册 | [0x01F7](game/client-to-server/0x01F7.md) |
| `0x01` | `0x01F8` | `InformNoticeSecondDecoder` | 仅证明 decoder 已注册 | [0x01F8](game/client-to-server/0x01F8.md) |
| `0x01` | `0x0201` | `SeriaDecorationDecoder` | 仅证明 decoder 已注册 | [0x0201](game/client-to-server/0x0201.md) |
| `0x01` | `0x0204` | `QuestClearCouponDecoder` | 仅证明 decoder 已注册 | [0x0204](game/client-to-server/0x0204.md) |
| `0x01` | `0x0207` | `AvatarPackageOpeningDecoder` | 仅证明 decoder 已注册 | [0x0207](game/client-to-server/0x0207.md) |
| `0x01` | `0x0211` | `EntranceSummonDecoder` | 仅证明 decoder 已注册 | [0x0211](game/client-to-server/0x0211.md) |
| `0x01` | `0x0218` | `CrystalContractDecoder` | 仅证明 decoder 已注册 | [0x0218](game/client-to-server/0x0218.md) |
| `0x01` | `0x022E` | `CargoTransportDecoder` | CurrentImplementation，正常流程通过 A21 用户验收 | [0x022E](game/client-to-server/0x022E.md) |
| `0x01` | `0x0233` | `LuckyCharacterBurningDecoder` | 仅证明 decoder 已注册 | [0x0233](game/client-to-server/0x0233.md) |
| `0x01` | `0x0239` | `SetTitleAppearanceDecoder` | 仅证明 decoder 已注册 | [0x0239](game/client-to-server/0x0239.md) |
| `0x01` | `0x0252` | `SecurityStatusDecoder` | 仅证明 decoder 已注册 | [0x0252](game/client-to-server/0x0252.md) |
| `0x01` | `0x025B` | `GrowthCapsuleDecoder` | 仅证明 decoder 已注册 | [0x025B](game/client-to-server/0x025B.md) |
| `0x01` | `0x0286` | `HiddenCharacterInfoMessageDecoder` | 仅证明 decoder 已注册 | [0x0286](game/client-to-server/0x0286.md) |
| `0x01` | `0x0292` | `ChangeKnightShieldDeckDecoder` | 仅证明 decoder 已注册 | [0x0292](game/client-to-server/0x0292.md) |
| `0x01` | `0x02A8` | `RosterFollowUpMessageDecoder` | 仅证明 decoder 已注册 | [0x02A8](game/client-to-server/0x02A8.md) |
| `0x01` | `0x02B3` | `RuntimeTingStatisticDecoder` | 仅证明 decoder 已注册 | [0x02B3](game/client-to-server/0x02B3.md) |
| `0x01` | `0x02B5` | `CheckCharacterNameMessageDecoder` | 仅证明 decoder 已注册 | [0x02B5](game/client-to-server/0x02B5.md) |
| `0x01` | `0x02B6` | `MirrorDungeonEntryDecoder` | 仅证明 decoder 已注册 | [0x02B6](game/client-to-server/0x02B6.md) |
| `0x01` | `0x02BE` | `FarmDecoder` | CurrentImplementation，候选动作闭环，待实机 | [0x02BE](game/client-to-server/0x02BE.md) |
| `0x01` | `0x02C1` | `ContentsPlayInfoMessageDecoder` | 仅证明 decoder 已注册 | [0x02C1](game/client-to-server/0x02C1.md) |
| `0x01` | `0x02CA` | `SortLockDecoder` | 仅证明 decoder 已注册 | [0x02CA](game/client-to-server/0x02CA.md) |
| `0x01` | `0x02CB` | `SortUnlockDecoder` | 仅证明 decoder 已注册 | [0x02CB](game/client-to-server/0x02CB.md) |
| `0x01` | `0x02CC` | `ShopPurchaseCountDecoder` | 仅证明 decoder 已注册 | [0x02CC](game/client-to-server/0x02CC.md) |
| `0x01` | `0x02EF` | `FpsPerformanceStatisticDecoder` | 仅证明 decoder 已注册 | [0x02EF](game/client-to-server/0x02EF.md) |
| `0x01` | `0x0308` | `PrepareCycleDungeonEntryDecoder` | 仅证明 decoder 已注册 | [0x0308](game/client-to-server/0x0308.md) |
| `0x01` | `0x0310` | `PaidCareerChangeDecoder` | 仅证明 decoder 已注册 | [0x0310](game/client-to-server/0x0310.md) |
| `0x01` | `0x0313` | `EpicCraftDecoder` | 仅证明 decoder 已注册 | [0x0313](game/client-to-server/0x0313.md) |
| `0x01` | `0x0314` | `MailRecipientRosterDecoder` | 空体，帧头偏移 11 为区服组，本服名单显示已实机 | [0x0314](game/client-to-server/0x0314.md) |
| `0x01` | `0x0323` | `UserChannelDecoder` | 仅证明 decoder 已注册 | [0x0323](game/client-to-server/0x0323.md) |
| `0x01` | `0x032C` | `RuinsPlayResultDecoder` | 仅证明 decoder 已注册 | [0x032C](game/client-to-server/0x032C.md) |
| `0x01` | `0x032D` | `RuinsRewardDecoder` | 仅证明 decoder 已注册 | [0x032D](game/client-to-server/0x032D.md) |
| `0x01` | `0x034E` | `MainHudInfoDecoder` | 164 字节原生请求 | [0x034E](game/client-to-server/0x034E.md) |
| `0x01` | `0x0357` | `AuraSkinSlotDecoder` | 仅证明 decoder 已注册 | [0x0357](game/client-to-server/0x0357.md) |
| `0x01` | `0x035C` | `SyncItemSpaceDecoder` | 仅证明 decoder 已注册 | [0x035C](game/client-to-server/0x035C.md) |
| `0x01` | `0x036F` | `PremiumServiceUsageReportDecoder` | 仅证明 decoder 已注册 | [0x036F](game/client-to-server/0x036F.md) |
| `0x01` | `0x0379` | `ItemSocketDecoder` | 仅证明 decoder 已注册 | [0x0379](game/client-to-server/0x0379.md) |
| `0x01` | `0x037A` | `ItemSocketDecoder` | 仅证明 decoder 已注册 | [0x037A](game/client-to-server/0x037A.md) |
| `0x01` | `0x0392` | `GuardianAltarOpenDecoder` | 仅证明 decoder 已注册 | [0x0392](game/client-to-server/0x0392.md) |
| `0x01` | `0x0393` | `GuardianAltarBuyDecoder` | 仅证明 decoder 已注册 | [0x0393](game/client-to-server/0x0393.md) |
| `0x01` | `0x0394` | `GuardianAltarSetSlotDecoder` | 仅证明 decoder 已注册 | [0x0394](game/client-to-server/0x0394.md) |
| `0x01` | `0x0395` | `GuardianAltarUpgradeDecoder` | 仅证明 decoder 已注册 | [0x0395](game/client-to-server/0x0395.md) |
| `0x01` | `0x0396` | `GuardianAltarSummonDecoder` | 仅证明 decoder 已注册 | [0x0396](game/client-to-server/0x0396.md) |
| `0x01` | `0x0397` | `GuardianAltarExchangeDecoder` | 仅证明 decoder 已注册 | [0x0397](game/client-to-server/0x0397.md) |
| `0x01` | `0x0398` | `GuardianAltarPauseDecoder` | 仅证明 decoder 已注册 | [0x0398](game/client-to-server/0x0398.md) |
| `0x01` | `0x0399` | `GuardianAltarAchievementDecoder` | 仅证明 decoder 已注册 | [0x0399](game/client-to-server/0x0399.md) |
| `0x01` | `0x039A` | `GuardianAltarResetDecoder` | 仅证明 decoder 已注册 | [0x039A](game/client-to-server/0x039A.md) |
| `0x01` | `0x039D` | `RequestIgaVersionDecoder` | 仅证明 decoder 已注册 | [0x039D](game/client-to-server/0x039D.md) |
| `0x01` | `0x03CF` | `RentEquipmentDecoder` | 仅证明 decoder 已注册 | [0x03CF](game/client-to-server/0x03CF.md) |
| `0x01` | `0x03BA` | `GoldLimitUpgradeDecoder` | 特定角色目标档升档 | [0x03BA](game/client-to-server/0x03BA.md) |
| `0x01` | `0x03D0` | `ChargeRentPointDecoder` | 仅证明 decoder 已注册 | [0x03D0](game/client-to-server/0x03D0.md) |
| `0x01` | `0x03E5` | `CollectionBoxSelectDecoder` | 仅证明 decoder 已注册 | [0x03E5](game/client-to-server/0x03E5.md) |
| `0x01` | `0x03E6` | `CollectionBoxPutDecoder` | 仅证明 decoder 已注册 | [0x03E6](game/client-to-server/0x03E6.md) |
| `0x01` | `0x03E7` | `CollectionBoxWithdrawDecoder` | 仅证明 decoder 已注册 | [0x03E7](game/client-to-server/0x03E7.md) |
| `0x01` | `0x03E8` | `CollectionBoxExtendDecoder` | 仅证明 decoder 已注册 | [0x03E8](game/client-to-server/0x03E8.md) |
| `0x01` | `0x03F0` | `WeddingProposalDecoder` | 仅证明 decoder 已注册 | [0x03F0](game/client-to-server/0x03F0.md) |
| `0x01` | `0x03F1` | `WeddingResponseDecoder` | 仅证明 decoder 已注册 | [0x03F1](game/client-to-server/0x03F1.md) |
| `0x01` | `0x03F2` | `WeddingGiftDecoder` | 仅证明 decoder 已注册 | [0x03F2](game/client-to-server/0x03F2.md) |
| `0x01` | `0x03F3` | `WeddingPartnerDecoder` | 仅证明 decoder 已注册 | [0x03F3](game/client-to-server/0x03F3.md) |
| `0x01` | `0x03F4` | `HousingRingDecoder` | 仅证明 decoder 已注册 | [0x03F4](game/client-to-server/0x03F4.md) |
| `0x01` | `0x03F5` | `WeddingLovePointDecoder` | 仅证明 decoder 已注册 | [0x03F5](game/client-to-server/0x03F5.md) |
| `0x01` | `0x03F6` | `WeddingLetterDecoder` | 仅证明 decoder 已注册 | [0x03F6](game/client-to-server/0x03F6.md) |
| `0x01` | `0x03F7` | `WeddingChurchEnterDecoder` | 仅证明 decoder 已注册 | [0x03F7](game/client-to-server/0x03F7.md) |
| `0x01` | `0x03F8` | `WeddingCommentPostDecoder` | 仅证明 decoder 已注册 | [0x03F8](game/client-to-server/0x03F8.md) |
| `0x01` | `0x03F9` | `WeddingCommentDeleteDecoder` | 仅证明 decoder 已注册 | [0x03F9](game/client-to-server/0x03F9.md) |
| `0x01` | `0x03FA` | `WeddingCommentReadDecoder` | 仅证明 decoder 已注册 | [0x03FA](game/client-to-server/0x03FA.md) |
| `0x01` | `0x03FD` | `HousingStorageDecoder` | 仅证明 decoder 已注册 | [0x03FD](game/client-to-server/0x03FD.md) |
| `0x01` | `0x03FE` | `HousingMoveDecoder` | 仅证明 decoder 已注册 | [0x03FE](game/client-to-server/0x03FE.md) |
| `0x01` | `0x03FF` | `HousingDeleteDecoder` | 仅证明 decoder 已注册 | [0x03FF](game/client-to-server/0x03FF.md) |
| `0x01` | `0x0400` | `HousingPlantDecoder` | 仅证明 decoder 已注册 | [0x0400](game/client-to-server/0x0400.md) |
| `0x01` | `0x0401` | `HousingWaterDecoder` | 仅证明 decoder 已注册 | [0x0401](game/client-to-server/0x0401.md) |
| `0x01` | `0x0402` | `HousingHarvestDecoder` | 仅证明 decoder 已注册 | [0x0402](game/client-to-server/0x0402.md) |
| `0x01` | `0x0403` | `HousingClearDecoder` | 仅证明 decoder 已注册 | [0x0403](game/client-to-server/0x0403.md) |
| `0x01` | `0x0404` | `CapsuleMakeDecoder` | 仅证明 decoder 已注册 | [0x0404](game/client-to-server/0x0404.md) |
| `0x01` | `0x0405` | `CapsuleGiveDecoder` | 仅证明 decoder 已注册 | [0x0405](game/client-to-server/0x0405.md) |
| `0x01` | `0x0406` | `CapsuleTakeDecoder` | 仅证明 decoder 已注册 | [0x0406](game/client-to-server/0x0406.md) |
| `0x01` | `0x0436` | `PairPuzzleChoiceDecoder` | 首版候选，隔离派发验证 | [0x0436](game/client-to-server/0x0436.md) |
| `0x01` | `0x0437` | `PairPuzzleRedeemDecoder` | 首版候选，隔离派发验证 | [0x0437](game/client-to-server/0x0437.md) |
| `0x01` | `0x0441` | `WeeklyAttendanceDecoder` | 仅证明 decoder 已注册 | [0x0441](game/client-to-server/0x0441.md) |
| `0x01` | `0x0447` | `AvatarCompoundPlusDecoder` | 仅证明 decoder 已注册 | [0x0447](game/client-to-server/0x0447.md) |
| `0x01` | `0x0450` | `MagicBoxBatchOpeningDecoder` | 仅证明 decoder 已注册 | [0x0450](game/client-to-server/0x0450.md) |
| `0x01` | `0x045C` | `FrameLagPerDungeonDecoder` | 仅证明 decoder 已注册 | [0x045C](game/client-to-server/0x045C.md) |
| `0x01` | `0x04BC` | `CardGameDecoder` | CurrentImplementation，活动对局和领取 | [0x04BC](game/client-to-server/0x04BC.md) |
| `0x01` | `0x04BD` | `CardGameCompoundDecoder` | CurrentImplementation，活动卡合成 | [0x04BD](game/client-to-server/0x04BD.md) |
| `0x01` | `0x04D7` | `LogConnectProcessDecoder` | 仅证明 decoder 已注册 | [0x04D7](game/client-to-server/0x04D7.md) |
| `0x01` | `0x04DD` | `ConnectionCheckMessageDecoder` | 仅证明 decoder 已注册 | [0x04DD](game/client-to-server/0x04DD.md) |
| `0x01` | `0x04E6` | `JoustQueryDecoder` | 仅证明 decoder 已注册 | [0x04E6](game/client-to-server/0x04E6.md) |
| `0x01` | `0x04E7` | `JoustBetDecoder` | 仅证明 decoder 已注册 | [0x04E7](game/client-to-server/0x04E7.md) |
| `0x01` | `0x04E8` | `JoustQueryDecoder` | 仅证明 decoder 已注册 | [0x04E8](game/client-to-server/0x04E8.md) |
| `0x01` | `0x04F1` | `LogDomainConnectDecoder` | 仅证明 decoder 已注册 | [0x04F1](game/client-to-server/0x04F1.md) |

### S→C：encoder-backed wire identity

| Command | Type | 当前代码入口 | 证据边界 | 文档 |
|---:|---:|---|---|---|
| `0x01` CMD | `0x0001` | `GameLoginResponse` | 仅证明 encoder 可产生该 identity | [0x0001](game/client-to-server/0x0001.md) |
| `0x01` CMD | `0x0003` | `GameExitResponse` | 仅证明 encoder 可产生该 identity | [0x0003](game/client-to-server/0x0003.md) |
| `0x01` CMD | `0x0004` | `CharacterEntryAcceptedMessage`、`EntryAdmissionRejectedCommandMessage` | 仅证明 encoder 可产生该 identity | [0x0004](game/client-to-server/0x0004.md) |
| `0x01` CMD | `0x0005` | `CreateCharacterResponse` | 仅证明 encoder 可产生该 identity | [0x0005](game/client-to-server/0x0005.md) |
| `0x01` CMD | `0x0006` | `DeleteCharacterResponse` | 仅证明 encoder 可产生该 identity | [0x0006](game/client-to-server/0x0006.md) |
| `0x01` CMD | `0x0007` | `ReturnToSelectionResponse` | 仅证明 encoder 可产生该 identity | [0x0007](game/client-to-server/0x0007.md) |
| `0x01` CMD | `0x0009` | `RecoverStaminaResponse` | 仅证明 encoder 可产生该 identity | [0x0009](game/client-to-server/0x0009.md) |
| `0x01` CMD | `0x000E` | `RemovePartyMemberRefusal` | 仅证明 encoder 可产生该 identity | [0x000E](game/client-to-server/0x000E.md) |
| `0x01` CMD | `0x000F` | `EnterSelectDungeonAcknowledgement` | 仅证明 encoder 可产生该 identity | [0x000F](game/client-to-server/0x000F.md) |
| `0x01` CMD | `0x0010` | `SelectDungeonRefusal` | 仅证明 encoder 可产生该 identity | [0x0010](game/client-to-server/0x0010.md) |
| `0x01` CMD | `0x000A` | `StreetAssaultInvitationClosedMessage` | 隔离候选，type 4 关闭等待窗 | [0x000A](game/client-to-server/0x000A.md#街决斗邀请451) |
| `0x01` CMD | `0x000B` | `ResponsePeerRefusal` | type 4 隔离候选，自动取消时关闭被邀请窗 | [0x000B](game/client-to-server/0x000B.md#街决斗应答451) |
| `0x01` CMD | `0x0012` | `DeleteItemResponse` | 仅证明 encoder 可产生该 identity | [0x0012](game/client-to-server/0x0012.md) |
| `0x01` CMD | `0x0013` | `MoveItemSpaceResponse` | 仅证明 encoder 可产生该 identity | [0x0013](game/client-to-server/0x0013.md) |
| `0x01` CMD | `0x0014` | `SortItemResponse` | 仅证明 encoder 可产生该 identity | [0x0014](game/client-to-server/0x0014.md) |
| `0x01` CMD | `0x0015` | `BuyItemResponse` | 仅证明 encoder 可产生该 identity | [0x0015](game/client-to-server/0x0015.md) |
| `0x01` CMD | `0x0016` | `SellItemResponse` | 仅证明 encoder 可产生该 identity | [0x0016](game/client-to-server/0x0016.md) |
| `0x01` CMD | `0x0017` | `RepairItemResponse` | 仅证明 encoder 可产生该 identity | [0x0017](game/client-to-server/0x0017.md) |
| `0x01` CMD | `0x0019` | `CompoundItemResponse` | 仅证明 encoder 可产生该 identity | [0x0019](game/client-to-server/0x0019.md) |
| `0x01` CMD | `0x001A` | `DisjointItemResponse` | 仅证明 encoder 可产生该 identity | [0x001A](game/client-to-server/0x001A.md) |
| `0x01` CMD | `0x001B` | `LotteryOpeningResponse` | 仅证明 encoder 可产生该 identity | [0x001B](game/client-to-server/0x001B.md) |
| `0x01` CMD | `0x001C` | `ChangeSkillSlotResponse` | 仅证明 encoder 可产生该 identity | [0x001C](game/client-to-server/0x001C.md) |
| `0x01` CMD | `0x001D` | `LearnSkillResponse` | 仅证明 encoder 可产生该 identity | [0x001D](game/client-to-server/0x001D.md) |
| `0x01` CMD | `0x001E` | `IncreaseStatusResponse` | 仅证明 encoder 可产生该 identity | [0x001E](game/client-to-server/0x001E.md) |
| `0x01` CMD | `0x001F` | `AcceptQuestAcknowledgement` | 仅证明 encoder 可产生该 identity | [0x001F](game/client-to-server/0x001F.md) |
| `0x01` CMD | `0x0020` | `GiveUpQuestAcknowledgement` | 仅证明 encoder 可产生该 identity | [0x0020](game/client-to-server/0x0020.md) |
| `0x01` CMD | `0x0021` | `SetQuestTriggerAcknowledgement` | 仅证明 encoder 可产生该 identity | [0x0021](game/client-to-server/0x0021.md) |
| `0x01` CMD | `0x0022` | `FinishQuestAcknowledgement` | 仅证明 encoder 可产生该 identity | [0x0022](game/client-to-server/0x0022.md) |
| `0x01` CMD | `0x0025` | `FinishLoadingResponse` | 仅证明 encoder 可产生该 identity | [0x0025](game/client-to-server/0x0025.md) |
| `0x01` CMD | `0x0028` | `CharacterDeathResponse` | 仅证明 encoder 可产生该 identity | [0x0028](game/client-to-server/0x0028.md) |
| `0x01` CMD | `0x0029` | `UseRevivalCoinResponse` | 仅证明 encoder 可产生该 identity | [0x0029](game/client-to-server/0x0029.md) |
| `0x01` CMD | `0x002A` | `GiveUpGameResponse` | 仅证明 encoder 可产生该 identity | [0x002A](game/client-to-server/0x002A.md) |
| `0x01` CMD | `0x002B` | `GetItemResponse` | 普通拾取 ACK 已抓包，本服掷点成功 01、满包 00 04 已打线，原生线序待证 | [0x002B](game/client-to-server/0x002B.md) |
| `0x01` CMD | `0x002C` | `UseStackableResponse` | 仅证明 encoder 可产生该 identity | [0x002C](game/client-to-server/0x002C.md) |
| `0x01` CMD | `0x002E` | `RuinsAcknowledgement` | 仅证明 encoder 可产生该 identity | [0x002E](game/client-to-server/0x002E.md) |
| `0x01` CMD | `0x0030` | `DecreaseDurabilityResponse` | 仅证明 encoder 可产生该 identity | [0x0030](game/client-to-server/0x0030.md) |
| `0x01` CMD | `0x0040` | `CeraShopPurchaseResponse` | 仅证明 encoder 可产生该 identity | [0x0040](game/client-to-server/0x0040.md) |
| `0x01` CMD | `0x0041` | `GenCeraTicketUnavailable` | 仅证明 encoder 可产生该 identity | [0x0041](game/client-to-server/0x0041.md) |
| `0x01` CMD | `0x0045` | `ScoreScrollStateResponse` | 仅证明 encoder 可产生该 identity | [0x0045](game/client-to-server/0x0045.md) |
| `0x01` CMD | `0x0046` | `CardSelectRightStateResponse` | 仅证明 encoder 可产生该 identity | [0x0046](game/client-to-server/0x0046.md) |
| `0x01` CMD | `0x0047` | `SelectCardResponse` | 仅证明 encoder 可产生该 identity | [0x0047](game/client-to-server/0x0047.md) |
| `0x01` CMD | `0x0048` | `EplpCommandResponse` | 仅证明 encoder 可产生该 identity | [0x0048](game/client-to-server/0x0048.md) |
| `0x01` CMD | `0x0050` | `ReinforceItemResponse` | 仅证明 encoder 可产生该 identity | [0x0050](game/client-to-server/0x0050.md) |
| `0x01` CMD | `0x0051` | `ResetItemQualityResponse` | 仅证明 encoder 可产生该 identity | [0x0051](game/client-to-server/0x0051.md) |
| `0x01` CMD | `0x005E` | `MailboxSendResponse` | 仅证明 encoder 可产生该 identity | [0x005E](game/client-to-server/0x005E.md) |
| `0x01` CMD | `0x005F` | `MailboxClaimResponse` | 仅证明 encoder 可产生该 identity | [0x005F](game/client-to-server/0x005F.md) |
| `0x01` CMD | `0x0060` | `MailboxOpenResponse` | 仅证明 encoder 可产生该 identity | [0x0060](game/client-to-server/0x0060.md) |
| `0x01` CMD | `0x0063` | `AvatarCompoundResponse` | 仅证明 encoder 可产生该 identity | [0x0063](game/client-to-server/0x0063.md) |
| `0x01` CMD | `0x0064` | `RenameCreatureResponse` | 仅证明 encoder 可产生该 identity | [0x0064](game/client-to-server/0x0064.md) |
| `0x01` CMD | `0x0066` | `HatchCreatureResponse` | 仅证明 encoder 可产生该 identity | [0x0066](game/client-to-server/0x0066.md) |
| `0x01` CMD | `0x0076` | `RegisterBlacklistResponse` | 仅证明 encoder 可产生该 identity | [0x0076](game/client-to-server/0x0076.md) |
| `0x01` CMD | `0x0077` | `DeleteBlacklistResponse` | 仅证明 encoder 可产生该 identity | [0x0077](game/client-to-server/0x0077.md) |
| `0x01` CMD | `0x0078` | `BlacklistListResponse`、`BlacklistListStateMessage` | 仅证明 encoder 可产生该 identity | [0x0078](game/client-to-server/0x0078.md) |
| `0x01` CMD | `0x0084` | `BackToVillageResponse` | 仅证明 encoder 可产生该 identity | [0x0084](game/client-to-server/0x0084.md) |
| `0x01` CMD | `0x0086` | `MailboxActionResponse` | 仅证明 encoder 可产生该 identity | [0x0086](game/client-to-server/0x0086.md) |
| `0x01` CMD | `0x0087` | `RenameCharacterResponse` | 仅证明 encoder 可产生该 identity | [0x0087](game/client-to-server/0x0087.md) |
| `0x01` CMD | `0x0088` | `CeraShopRecipientResponse` | 仅证明 encoder 可产生该 identity | [0x0088](game/client-to-server/0x0088.md) |
| `0x01` CMD | `0x008F` | `TutorialFlagAcknowledgement` | 仅证明 encoder 可产生该 identity | [0x008F](game/client-to-server/0x008F.md) |
| `0x01` CMD | `0x00A0` | `OpeningRewardPopup`、`PackageOpeningResponse` | 仅证明 encoder 可产生该 identity | [0x00A0](game/client-to-server/0x00A0.md) |
| `0x01` CMD | `0x00C9` | `ItemSocketResponse` | 仅证明 encoder 可产生该 identity | [0x00C9](game/client-to-server/0x00C9.md) |
| `0x01` CMD | `0x00CA` | `AvatarDisjointResponse` | 仅证明 encoder 可产生该 identity | [0x00CA](game/client-to-server/0x00CA.md) |
| `0x01` CMD | `0x00CC` | `PurifyItemResponse` | 仅证明 encoder 可产生该 identity | [0x00CC](game/client-to-server/0x00CC.md) |
| `0x01` CMD | `0x00CD` | `InvestAmplifyOptionResponse` | 仅证明 encoder 可产生该 identity | [0x00CD](game/client-to-server/0x00CD.md) |
| `0x01` CMD | `0x00CE` | `ItemSocketResponse` | 仅证明 encoder 可产生该 identity | [0x00CE](game/client-to-server/0x00CE.md) |
| `0x01` CMD | `0x00CF` | `DailyReviveCoinResponse` | 仅证明 encoder 可产生该 identity | [0x00CF](game/client-to-server/0x00CF.md) |
| `0x01` CMD | `0x00D0` | `MagicBoxSingleOpeningResponse` | 仅证明 encoder 可产生该 identity | [0x00D0](game/client-to-server/0x00D0.md) |
| `0x01` CMD | `0x00D7` | `VendingMachineResponse` | 仅证明 encoder 可产生该 identity | [0x00D7](game/client-to-server/0x00D7.md) |
| `0x01` CMD | `0x00ED` | `TeleportResponse` | 仅证明 encoder 可产生该 identity | [0x00ED](game/client-to-server/0x00ED.md) |
| `0x01` CMD | `0x00FB` | `SharedEffectAck` | 仅证明 encoder 可产生该 identity | [0x00FB](game/client-to-server/0x00FB.md) |
| `0x01` CMD | `0x00FE` | `CharacterMoodResponse` | 仅证明 encoder 可产生该 identity | [0x00FE](game/client-to-server/0x00FE.md) |
| `0x01` CMD | `0x0104` | `SwitchSkillBuildResponse` | 仅证明 encoder 可产生该 identity | [0x0104](game/client-to-server/0x0104.md) |
| `0x01` CMD | `0x01FF` | `ResetDarkKnightExtensionResponse` | 仅证明 encoder 可产生该 identity | [0x01FF](game/client-to-server/0x01FF.md) |
| `0x01` CMD | `0x010B` | `EquipmentLockReply` | 仅证明 encoder 可产生该 identity | [0x010B](game/client-to-server/0x010B.md) |
| `0x01` CMD | `0x010C` | `EquipmentLockReply` | 仅证明 encoder 可产生该 identity | [0x010C](game/client-to-server/0x010C.md) |
| `0x01` CMD | `0x010D` | `EquipmentLockReply` | 仅证明 encoder 可产生该 identity | [0x010D](game/client-to-server/0x010D.md) |
| `0x01` CMD | `0x0110` | `EnchantByBeadResponse` | 仅证明 encoder 可产生该 identity | [0x0110](game/client-to-server/0x0110.md) |
| `0x01` CMD | `0x0122` | `AddFriendResponse` | 仅证明 encoder 可产生该 identity | [0x0122](game/client-to-server/0x0122.md) |
| `0x01` CMD | `0x0123` | `DeleteFriendResponse` | 仅证明 encoder 可产生该 identity | [0x0123](game/client-to-server/0x0123.md) |
| `0x01` CMD | `0x0131` | `WarehouseResponse` | 仅证明 encoder 可产生该 identity | [0x0131](game/client-to-server/0x0131.md) |
| `0x01` CMD | `0x0132` | `CargoCapacityUpgradeMessage`、`WarehouseResponse` | 仅证明 encoder 可产生该 identity | [0x0132](game/client-to-server/0x0132.md) |
| `0x01` CMD | `0x0133` | `WarehouseResponse` | 仅证明 encoder 可产生该 identity | [0x0133](game/client-to-server/0x0133.md) |
| `0x01` CMD | `0x0134` | `WarehouseResponse` | 仅证明 encoder 可产生该 identity | [0x0134](game/client-to-server/0x0134.md) |
| `0x01` CMD | `0x013B` | `MailboxSendResponse` | 仅证明 encoder 可产生该 identity | [0x013B](game/client-to-server/0x013B.md) |
| `0x01` CMD | `0x013D` | `AltarDifficultyResponse` | 仅证明 encoder 可产生该 identity | [0x013D](game/client-to-server/0x013D.md) |
| `0x01` CMD | `0x0144` | `MailboxQueryResponse` | 仅证明 encoder 可产生该 identity | [0x0144](game/client-to-server/0x0144.md) |
| `0x01` CMD | `0x014B` | `CustomizeSkillCommandsResponse` | 仅证明 encoder 可产生该 identity | [0x014B](game/client-to-server/0x014B.md) |
| `0x01` CMD | `0x014C` | `ResetSkillCommandsResponse` | 仅证明 encoder 可产生该 identity | [0x014C](game/client-to-server/0x014C.md) |
| `0x01` CMD | `0x016C` | `SeriaCommissionCheckResponse` | CurrentImplementation，委托结果确认 | [0x016C](game/client-to-server/0x016C.md) |
| `0x01` CMD | `0x0198` | `CargoCapacityUpgradeMessage`、`WarehouseResponse` | 仅证明 encoder 可产生该 identity | [0x0198](game/client-to-server/0x0198.md) |
| `0x01` CMD | `0x019C` | `TitleBookMutationResponse` | 仅证明 encoder 可产生该 identity | [0x019C](game/client-to-server/0x019C.md) |
| `0x01` CMD | `0x019D` | `TitleBookMutationResponse` | 仅证明 encoder 可产生该 identity | [0x019D](game/client-to-server/0x019D.md) |
| `0x01` CMD | `0x019E` | `MonsterCardCompoundResponse` | 仅证明 encoder 可产生该 identity | [0x019E](game/client-to-server/0x019E.md) |
| `0x01` CMD | `0x01A1` | `AchievementTriggerResponse` | 仅证明 encoder 可产生该 identity | [0x01A1](game/client-to-server/0x01A1.md) |
| `0x01` CMD | `0x01A2` | `LevelUpTicketResponse` | 仅证明 encoder 可产生该 identity | [0x01A2](game/client-to-server/0x01A2.md) |
| `0x01` CMD | `0x01B6` | `ChangeRandomOptionResponse` | 仅证明 encoder 可产生该 identity | [0x01B6](game/client-to-server/0x01B6.md) |
| `0x01` CMD | `0x01B7` | `ForgingResponse` | 仅证明 encoder 可产生该 identity | [0x01B7](game/client-to-server/0x01B7.md) |
| `0x01` CMD | `0x01BA` | `MercenaryInfoResponse`、`MercenarySupportStateMessage` | 仅证明 encoder 可产生该 identity | [0x01BA](game/client-to-server/0x01BA.md) |
| `0x01` CMD | `0x01E5` | `AccountStrikerSkillInfoResponse` | 仅证明 encoder 可产生该 identity | [0x01E5](game/client-to-server/0x01E5.md) |
| `0x01` CMD | `0x01E6` | `CraneStartResponse` | 仅证明 encoder 可产生该 identity | [0x01E6](game/client-to-server/0x01E6.md) |
| `0x01` CMD | `0x01E7` | `CranePickupResponse` | 仅证明 encoder 可产生该 identity | [0x01E7](game/client-to-server/0x01E7.md) |
| `0x01` CMD | `0x01E8` | `AccountStrikerSelectRefusal` | 仅证明 encoder 可产生该 identity | [0x01E8](game/client-to-server/0x01E8.md) |
| `0x01` CMD | `0x01C8` | `ResetRandomOptionResponse` | 仅证明 encoder 可产生该 identity | [0x01C8](game/client-to-server/0x01C8.md) |
| `0x01` CMD | `0x01CA` | `TournamentStatusResponse` | 仅证明 encoder 可产生该 identity | [0x01CA](game/client-to-server/0x01CA.md) |
| `0x01` CMD | `0x01CB` | `TournamentSelectionResponse` | 仅证明 encoder 可产生该 identity | [0x01CB](game/client-to-server/0x01CB.md) |
| `0x01` CMD | `0x01E4` | `TutorialLevelUpResponse` | 仅证明 encoder 可产生该 identity | [0x01E4](game/client-to-server/0x01E4.md) |
| `0x01` CMD | `0x01F7` | `CareerChangeReply` | 仅证明 encoder 可产生该 identity | [0x01F7](game/client-to-server/0x01F7.md) |
| `0x01` CMD | `0x01FE` | `ActivateCharacterRenameCardResponse` | 仅证明 encoder 可产生该 identity | [0x01FE](game/client-to-server/0x01FE.md) |
| `0x01` CMD | `0x0201` | `SeriaDecorationResponse` | 仅证明 encoder 可产生该 identity | [0x0201](game/client-to-server/0x0201.md) |
| `0x01` CMD | `0x0204` | `QuestClearCouponResponse` | 仅证明 encoder 可产生该 identity | [0x0204](game/client-to-server/0x0204.md) |
| `0x01` CMD | `0x0207` | `AvatarPackageOpeningResponse` | 仅证明 encoder 可产生该 identity | [0x0207](game/client-to-server/0x0207.md) |
| `0x01` CMD | `0x0211` | `EntranceSummonResponse` | 仅证明 encoder 可产生该 identity | [0x0211](game/client-to-server/0x0211.md) |
| `0x01` CMD | `0x0218` | `CrystalContractResponse` | 仅证明 encoder 可产生该 identity | [0x0218](game/client-to-server/0x0218.md) |
| `0x01` CMD | `0x022E` | `CargoTransportResponse` | CurrentImplementation，正常流程通过 A21 用户验收 | [0x022E](game/client-to-server/0x022E.md) |
| `0x01` CMD | `0x0233` | `LuckyCharacterBurningResponse` | 仅证明 encoder 可产生该 identity | [0x0233](game/client-to-server/0x0233.md) |
| `0x01` CMD | `0x0239` | `CloneTitleStateMessage`、`SetTitleAppearanceResponse` | 仅证明 encoder 可产生该 identity | [0x0239](game/client-to-server/0x0239.md) |
| `0x01` CMD | `0x0252` | `SecurityStatusAcknowledgement` | 仅证明 encoder 可产生该 identity | [0x0252](game/client-to-server/0x0252.md) |
| `0x01` CMD | `0x025B` | `GrowthCapsuleResponse` | 仅证明 encoder 可产生该 identity | [0x025B](game/client-to-server/0x025B.md) |
| `0x01` CMD | `0x0286` | `HiddenCharacterInfoResponse` | 仅证明 encoder 可产生该 identity | [0x0286](game/client-to-server/0x0286.md) |
| `0x01` CMD | `0x0292` | `ChangeKnightShieldDeckResponse` | 仅证明 encoder 可产生该 identity | [0x0292](game/client-to-server/0x0292.md) |
| `0x01` CMD | `0x02A8` | `RosterFollowUpResponse` | 仅证明 encoder 可产生该 identity | [0x02A8](game/client-to-server/0x02A8.md) |
| `0x01` CMD | `0x02B5` | `CheckCharacterNameResponse` | 仅证明 encoder 可产生该 identity | [0x02B5](game/client-to-server/0x02B5.md) |
| `0x01` CMD | `0x02B6` | `SelectDungeonRefusal` | 仅证明 encoder 可产生该 identity | [0x02B6](game/client-to-server/0x02B6.md) |
| `0x01` CMD | `0x02C1` | `ContentsPlayInfoResponse` | 仅证明 encoder 可产生该 identity | [0x02C1](game/client-to-server/0x02C1.md) |
| `0x01` CMD | `0x02CA` | `SortLockResponse` | 仅证明 encoder 可产生该 identity | [0x02CA](game/client-to-server/0x02CA.md) |
| `0x01` CMD | `0x02CB` | `SortLockResponse` | 仅证明 encoder 可产生该 identity | [0x02CB](game/client-to-server/0x02CB.md) |
| `0x01` CMD | `0x02CC` | `ShopPurchaseCountResponse` | 仅证明 encoder 可产生该 identity | [0x02CC](game/client-to-server/0x02CC.md) |
| `0x01` CMD | `0x0308` | `PrepareCycleDungeonEntryResponse` | 仅证明 encoder 可产生该 identity | [0x0308](game/client-to-server/0x0308.md) |
| `0x01` CMD | `0x0310` | `CareerChangeReply` | 仅证明 encoder 可产生该 identity | [0x0310](game/client-to-server/0x0310.md) |
| `0x01` CMD | `0x0313` | `EpicCraftResponse` | 仅证明 encoder 可产生该 identity | [0x0313](game/client-to-server/0x0313.md) |
| `0x01` CMD | `0x032C` | `RuinsAcknowledgement` | 仅证明 encoder 可产生该 identity | [0x032C](game/client-to-server/0x032C.md) |
| `0x01` CMD | `0x032D` | `RuinsAcknowledgement` | 仅证明 encoder 可产生该 identity | [0x032D](game/client-to-server/0x032D.md) |
| `0x01` CMD | `0x034E` | `MainHudInfoResponse` | 保存应答与登录回放 | [0x034E](game/client-to-server/0x034E.md) |
| `0x01` CMD | `0x0357` | `AuraSkinSlotResponse` | 仅证明 encoder 可产生该 identity | [0x0357](game/client-to-server/0x0357.md) |
| `0x01` CMD | `0x036F` | `PremiumServiceStateMessage` | 仅证明 encoder 可产生该 identity | [0x036F](game/client-to-server/0x036F.md) |
| `0x01` CMD | `0x0379` | `ItemSocketResponse` | 仅证明 encoder 可产生该 identity | [0x0379](game/client-to-server/0x0379.md) |
| `0x01` CMD | `0x037A` | `ItemSocketResponse` | 仅证明 encoder 可产生该 identity | [0x037A](game/client-to-server/0x037A.md) |
| `0x01` CMD | `0x0392` | `GuardianAltarOpenResponse` | 仅证明 encoder 可产生该 identity | [0x0392](game/client-to-server/0x0392.md) |
| `0x01` CMD | `0x0393` | `GuardianAltarActionResponse` | 仅证明 encoder 可产生该 identity | [0x0393](game/client-to-server/0x0393.md) |
| `0x01` CMD | `0x0394` | `GuardianAltarActionResponse` | 仅证明 encoder 可产生该 identity | [0x0394](game/client-to-server/0x0394.md) |
| `0x01` CMD | `0x0395` | `GuardianAltarActionResponse` | 仅证明 encoder 可产生该 identity | [0x0395](game/client-to-server/0x0395.md) |
| `0x01` CMD | `0x0396` | `GuardianAltarActionResponse` | 仅证明 encoder 可产生该 identity | [0x0396](game/client-to-server/0x0396.md) |
| `0x01` CMD | `0x0397` | `GuardianAltarActionResponse` | 仅证明 encoder 可产生该 identity | [0x0397](game/client-to-server/0x0397.md) |
| `0x01` CMD | `0x0398` | `GuardianAltarActionResponse` | 仅证明 encoder 可产生该 identity | [0x0398](game/client-to-server/0x0398.md) |
| `0x01` CMD | `0x0399` | `GuardianAltarActionResponse` | 仅证明 encoder 可产生该 identity | [0x0399](game/client-to-server/0x0399.md) |
| `0x01` CMD | `0x039A` | `GuardianAltarActionResponse` | 仅证明 encoder 可产生该 identity | [0x039A](game/client-to-server/0x039A.md) |
| `0x01` CMD | `0x03CF` | `RentEquipmentResponse` | 仅证明 encoder 可产生该 identity | [0x03CF](game/client-to-server/0x03CF.md) |
| `0x01` CMD | `0x03BA` | `GoldLimitUpgradeReply` | 升档成功或拒绝 | [0x03BA](game/client-to-server/0x03BA.md) |
| `0x01` CMD | `0x03D0` | `ChargeRentPointResponse` | 仅证明 encoder 可产生该 identity | [0x03D0](game/client-to-server/0x03D0.md) |
| `0x01` CMD | `0x03E5` | `CollectionBoxAck` | 仅证明 encoder 可产生该 identity | [0x03E5](game/client-to-server/0x03E5.md) |
| `0x01` CMD | `0x03E6` | `CollectionBoxAck` | 仅证明 encoder 可产生该 identity | [0x03E6](game/client-to-server/0x03E6.md) |
| `0x01` CMD | `0x03E7` | `CollectionBoxAck` | 仅证明 encoder 可产生该 identity | [0x03E7](game/client-to-server/0x03E7.md) |
| `0x01` CMD | `0x03E8` | `CollectionBoxAck` | 仅证明 encoder 可产生该 identity | [0x03E8](game/client-to-server/0x03E8.md) |
| `0x01` CMD | `0x03F0` | `WeddingProposalAck` | 仅证明 encoder 可产生该 identity | [0x03F0](game/client-to-server/0x03F0.md) |
| `0x01` CMD | `0x03F1` | `WeddingResponseAck` | 仅证明 encoder 可产生该 identity | [0x03F1](game/client-to-server/0x03F1.md) |
| `0x01` CMD | `0x03F2` | `WeddingGiftAck` | 仅证明 encoder 可产生该 identity | [0x03F2](game/client-to-server/0x03F2.md) |
| `0x01` CMD | `0x03F3` | `WeddingPartnerAck` | 仅证明 encoder 可产生该 identity | [0x03F3](game/client-to-server/0x03F3.md) |
| `0x01` CMD | `0x03F4` | `HousingAck` | 仅证明 encoder 可产生该 identity | [0x03F4](game/client-to-server/0x03F4.md) |
| `0x01` CMD | `0x03F5` | `WeddingLovePointAck` | 仅证明 encoder 可产生该 identity | [0x03F5](game/client-to-server/0x03F5.md) |
| `0x01` CMD | `0x03F6` | `WeddingLetterAck` | 仅证明 encoder 可产生该 identity | [0x03F6](game/client-to-server/0x03F6.md) |
| `0x01` CMD | `0x03F7` | `WeddingChurchEnterAck` | 仅证明 encoder 可产生该 identity | [0x03F7](game/client-to-server/0x03F7.md) |
| `0x01` CMD | `0x03F8` | `WeddingCommentAck` | 仅证明 encoder 可产生该 identity | [0x03F8](game/client-to-server/0x03F8.md) |
| `0x01` CMD | `0x03F9` | `WeddingCommentAck` | 仅证明 encoder 可产生该 identity | [0x03F9](game/client-to-server/0x03F9.md) |
| `0x01` CMD | `0x03FA` | `WeddingCommentAck` | 仅证明 encoder 可产生该 identity | [0x03FA](game/client-to-server/0x03FA.md) |
| `0x01` CMD | `0x03FD` | `HousingAck` | 仅证明 encoder 可产生该 identity | [0x03FD](game/client-to-server/0x03FD.md) |
| `0x01` CMD | `0x03FE` | `HousingAck` | 仅证明 encoder 可产生该 identity | [0x03FE](game/client-to-server/0x03FE.md) |
| `0x01` CMD | `0x03FF` | `HousingAck` | 仅证明 encoder 可产生该 identity | [0x03FF](game/client-to-server/0x03FF.md) |
| `0x01` CMD | `0x0400` | `HousingAck` | 仅证明 encoder 可产生该 identity | [0x0400](game/client-to-server/0x0400.md) |
| `0x01` CMD | `0x0401` | `HousingAck` | 仅证明 encoder 可产生该 identity | [0x0401](game/client-to-server/0x0401.md) |
| `0x01` CMD | `0x0402` | `HousingAck` | 仅证明 encoder 可产生该 identity | [0x0402](game/client-to-server/0x0402.md) |
| `0x01` CMD | `0x0403` | `HousingAck` | 仅证明 encoder 可产生该 identity | [0x0403](game/client-to-server/0x0403.md) |
| `0x01` CMD | `0x0404` | `CapsuleAck` | 仅证明 encoder 可产生该 identity | [0x0404](game/client-to-server/0x0404.md) |
| `0x01` CMD | `0x0405` | `CapsuleAck` | 仅证明 encoder 可产生该 identity | [0x0405](game/client-to-server/0x0405.md) |
| `0x01` CMD | `0x0406` | `CapsuleAck` | 仅证明 encoder 可产生该 identity | [0x0406](game/client-to-server/0x0406.md) |
| `0x01` CMD | `0x0436` | `PairPuzzleReply` | 首版候选，成功与错配的自动编码验证 | [0x0436](game/client-to-server/0x0436.md) |
| `0x01` CMD | `0x0437` | `PairPuzzleReply` | 首版候选，兑换结果的自动编码验证 | [0x0437](game/client-to-server/0x0437.md) |
| `0x01` CMD | `0x0441` | `WeeklyAttendanceResponse` | 仅证明 encoder 可产生该 identity | [0x0441](game/client-to-server/0x0441.md) |
| `0x01` CMD | `0x0447` | `AvatarCompoundPlusResponse` | 仅证明 encoder 可产生该 identity | [0x0447](game/client-to-server/0x0447.md) |
| `0x01` CMD | `0x0450` | `MagicBoxBatchOpeningResponse` | 仅证明 encoder 可产生该 identity | [0x0450](game/client-to-server/0x0450.md) |
| `0x01` CMD | `0x04BC` | `CardGameReply` | CurrentImplementation，对局和领取消费结果 | [0x04BC](game/client-to-server/0x04BC.md) |
| `0x01` CMD | `0x04BD` | `CardGameCompoundReply` | CurrentImplementation，合成结果 | [0x04BD](game/client-to-server/0x04BD.md) |
| `0x01` CMD | `0x04DD` | `ConnectionCheckResponse` | 仅证明 encoder 可产生该 identity | [0x04DD](game/client-to-server/0x04DD.md) |
| `0x01` CMD | `0x04E6` | `JoustResponse` | 仅证明 encoder 可产生该 identity | [0x04E6](game/client-to-server/0x04E6.md) |
| `0x01` CMD | `0x04E7` | `JoustResponse` | 仅证明 encoder 可产生该 identity | [0x04E7](game/client-to-server/0x04E7.md) |
| `0x01` CMD | `0x04E8` | `JoustResponse` | 仅证明 encoder 可产生该 identity | [0x04E8](game/client-to-server/0x04E8.md) |
| `0x00` NOTI | `0x0001` | `GameInitialConnectionNotice` | 仅证明 encoder 可产生该 identity | [0x0001](game/server-to-client/NOTI-0x0001.md) |
| `0x00` NOTI | `0x0002` | `AccountCharacterRosterResponse`、`AccountRosterStateMessage`、`CurrentUserStateMessage`、`ExtendedUserStateMessage`、`OtherCharacterDetailResponse`、`PvpLobbySnapshotMessage`、`PvpParticipantPublicationMessage`、`TownReadyStateMessage` | 仅证明 encoder 可产生该 identity | [0x0002](game/server-to-client/NOTI-0x0002.md) |
| `0x00` NOTI | `0x0003` | `UserStateBaselineMessage`、`UserStateNotification` | 仅证明 encoder 可产生该 identity | [0x0003](game/server-to-client/NOTI-0x0003.md) |
| `0x00` NOTI | `0x0005` | `DungeonPermissionStateMessage` | 仅证明 encoder 可产生该 identity | [0x0005](game/server-to-client/NOTI-0x0005.md) |
| `0x00` NOTI | `0x0006` | `TownDepartureMessage` | 仅证明 encoder 可产生该 identity | [0x0006](game/server-to-client/NOTI-0x0006.md) |
| `0x00` NOTI | `0x0007` | `PartyInviteRequestMessage` | 仅证明 encoder 可产生该 identity | [0x0007](game/server-to-client/NOTI-0x0007.md) |
| `0x00` NOTI | `0x0008` | `PartyInviteAcceptedMessage` | 仅证明 encoder 可产生该 identity | [0x0008](game/server-to-client/NOTI-0x0008.md) |
| `0x00` NOTI | `0x0009` | `PartyBaselineMessage`、`PartyRosterMessage`、`PartySettingsMessage` | 仅证明 encoder 可产生该 identity | [0x0009](game/server-to-client/NOTI-0x0009.md) |
| `0x00` NOTI | `0x000B` | `PartyEndpointsMessage` | 仅证明 encoder 可产生该 identity | [0x000B](game/server-to-client/NOTI-0x000B.md) |
| `0x00` NOTI | `0x000D` | `GuildMedalBaselineMessage`、`InventoryFullSnapshotMessage`、`InventorySnapshotMessage` | 仅证明 encoder 可产生该 identity | [0x000D](game/server-to-client/NOTI-0x000D.md) |
| `0x00` NOTI | `0x000E` | `InventoryDeltaMessage` | 仅证明 encoder 可产生该 identity | [0x000E](game/server-to-client/NOTI-0x000E.md) |
| `0x00` NOTI | `0x0013` | `SkillStateMessage` | 仅证明 encoder 可产生该 identity | [0x0013](game/server-to-client/NOTI-0x0013.md) |
| `0x00` NOTI | `0x0015` | `AvailableQuestListMessage` | 仅证明 encoder 可产生该 identity | [0x0015](game/server-to-client/NOTI-0x0015.md) |
| `0x00` NOTI | `0x0016` | `CharacterPositionStateMessage`、`UserPositionNotification` | 仅证明 encoder 可产生该 identity | [0x0016](game/server-to-client/NOTI-0x0016.md) |
| `0x00` NOTI | `0x0017` | `UserAreaNotification` | 仅证明 encoder 可产生该 identity | [0x0017](game/server-to-client/NOTI-0x0017.md) |
| `0x00` NOTI | `0x0018` | `AreaUsersNotification` | 仅证明 encoder 可产生该 identity | [0x0018](game/server-to-client/NOTI-0x0018.md) |
| `0x00` NOTI | `0x001A` | `UdpHostNotification` | 仅证明 encoder 可产生该 identity | [0x001A](game/server-to-client/NOTI-0x001A.md) |
| `0x00` NOTI | `0x001B` | `EnterSelectDungeonNotification` | 仅证明 encoder 可产生该 identity | [0x001B](game/server-to-client/NOTI-0x001B.md) |
| `0x00` NOTI | `0x001C` | `DungeonInfoNotification` | 仅证明 encoder 可产生该 identity | [0x001C](game/server-to-client/NOTI-0x001C.md) |
| `0x00` NOTI | `0x001D` | `StartMapNotification` | 仅证明 encoder 可产生该 identity | [0x001D](game/server-to-client/NOTI-0x001D.md) |
| `0x00` NOTI | `0x001E` | `LoadingCompleteNotification` | 仅证明 encoder 可产生该 identity | [0x001E](game/server-to-client/NOTI-0x001E.md) |
| `0x00` NOTI | `0x001F` | `EnableClearDungeonNotification` | 仅证明 encoder 可产生该 identity | [0x001F](game/server-to-client/NOTI-0x001F.md) |
| `0x00` NOTI | `0x0020` | `CharacterLifeStateNotification` | 仅证明 encoder 可产生该 identity | [0x0020](game/server-to-client/NOTI-0x0020.md) |
| `0x00` NOTI | `0x0021` | `WeaknessProjectionNotification` | 仅证明 encoder 可产生该 identity | [0x0021](game/server-to-client/NOTI-0x0021.md) |
| `0x00` NOTI | `0x0022` | `PlayResultNotification` | 仅证明 encoder 可产生该 identity | [0x0022](game/server-to-client/NOTI-0x0022.md) |
| `0x00` NOTI | `0x0023` | `ClearDungeonRewardNotification` | 仅证明 encoder 可产生该 identity | [0x0023](game/server-to-client/NOTI-0x0023.md) |
| `0x00` NOTI | `0x0024` | `FatigueNotification` | 仅证明 encoder 可产生该 identity | [0x0024](game/server-to-client/NOTI-0x0024.md) |
| `0x00` NOTI | `0x0025` | `ExperienceNotification`、`GrowthCapsuleStateMessage` | 仅证明 encoder 可产生该 identity | [0x0025](game/server-to-client/NOTI-0x0025.md) |
| `0x00` NOTI | `0x0026` | `MonsterDeathNotification` | 仅证明 encoder 可产生该 identity | [0x0026](game/server-to-client/NOTI-0x0026.md) |
| `0x00` NOTI | `0x0027` | `GroundGoldPickupNotification`、`GroundPickupNotification` | A21 普通拾取与本服队友掷点获胜已有双端实帧，分别写发起者、胜者和背包槽 | [0x0027](game/server-to-client/NOTI-0x0027.md) |
| `0x00` NOTI | `0x0029` | `PvpLobbySnapshotMessage` | 仅证明 encoder 可产生该 identity | [0x0029](game/server-to-client/NOTI-0x0029.md) |
| `0x00` NOTI | `0x0035` | `CeraBalanceStateMessage`、`CeraBalanceUpdateMessage` | 仅证明 encoder 可产生该 identity | [0x0035](game/server-to-client/NOTI-0x0035.md) |
| `0x00` NOTI | `0x0042` | `PremiumGrantedMessage` | 仅证明 encoder 可产生该 identity | [0x0042](game/server-to-client/NOTI-0x0042.md) |
| `0x00` NOTI | `0x0061` | `MailboxStateMessage` | CurrentImplementation，已验收普通邮件及跨界宠物附件 | [0x0061](game/server-to-client/NOTI-0x0061.md) |
| `0x00` NOTI | `0x0063` | `MailboxAlarm` | 仅证明 encoder 可产生该 identity | [0x0063](game/server-to-client/NOTI-0x0063.md) |
| `0x00` NOTI | `0x0064` | `CreatureDeathNotification` | 仅证明 encoder 可产生该 identity | [0x0064](game/server-to-client/NOTI-0x0064.md) |
| `0x00` NOTI | `0x0065` | `CreatureRenameNotification` | 仅证明 encoder 可产生该 identity | [0x0065](game/server-to-client/NOTI-0x0065.md) |
| `0x00` NOTI | `0x0066` | `CreatureExperienceNotification` | 仅证明 encoder 可产生该 identity | [0x0066](game/server-to-client/NOTI-0x0066.md) |
| `0x00` NOTI | `0x0067` | `CreatureStateNotification`、`PetRevivalStateMessage` | 仅证明 encoder 可产生该 identity | [0x0067](game/server-to-client/NOTI-0x0067.md) |
| `0x00` NOTI | `0x0068` | `CreatureResponseNotification` | 仅证明 encoder 可产生该 identity | [0x0068](game/server-to-client/NOTI-0x0068.md) |
| `0x00` NOTI | `0x0069` | `CreatureListMessage`、`CreatureListUpdateMessage` | 仅证明 encoder 可产生该 identity | [0x0069](game/server-to-client/NOTI-0x0069.md) |
| `0x00` NOTI | `0x006A` | `CreatureEvolutionNotification` | 仅证明 encoder 可产生该 identity | [0x006A](game/server-to-client/NOTI-0x006A.md) |
| `0x00` NOTI | `0x006B` | `CreatureRevivalNotification`、`PetRevivalStateMessage` | 仅证明 encoder 可产生该 identity | [0x006B](game/server-to-client/NOTI-0x006B.md) |
| `0x00` NOTI | `0x006C` | `EventInformationMessage`、`ServerEventBaselineMessage` | CurrentImplementation，ManagedEvents 汇总注册活动的日历条目，包括格拉西亚入口 109 | [0x006C](game/server-to-client/NOTI-0x006C.md) |
| `0x00` NOTI | `0x0073` | `RuinsBossNotification` | 仅证明 encoder 可产生该 identity | [0x0073](game/server-to-client/NOTI-0x0073.md) |
| `0x00` NOTI | `0x0077` | `PetWelcomeStateMessage` | 仅证明 encoder 可产生该 identity | [0x0077](game/server-to-client/NOTI-0x0077.md) |
| `0x00` NOTI | `0x007C` | `EntryMarkerMessage` | 仅证明 encoder 可产生该 identity | [0x007C](game/server-to-client/NOTI-0x007C.md) |
| `0x00` NOTI | `0x008A` | `ForcedTownPositionNotification` | 仅证明 encoder 可产生该 identity | [0x008A](game/server-to-client/NOTI-0x008A.md) |
| `0x00` NOTI | `0x008E` | `IllusionTowerInfoNotification` | 仅证明 encoder 可产生该 identity | [0x008E](game/server-to-client/NOTI-0x008E.md) |
| `0x00` NOTI | `0x008F` | `IllusionTowerMapNotification` | 仅证明 encoder 可产生该 identity | [0x008F](game/server-to-client/NOTI-0x008F.md) |
| `0x00` NOTI | `0x0090` | `IllusionTowerRankingNotification` | 仅证明 encoder 可产生该 identity | [0x0090](game/server-to-client/NOTI-0x0090.md) |
| `0x00` NOTI | `0x0091` | `IllusionTowerRewardNotification` | 仅证明 encoder 可产生该 identity | [0x0091](game/server-to-client/NOTI-0x0091.md) |
| `0x00` NOTI | `0x0092` | `IllusionTowerContinueNotification` | 仅证明 encoder 可产生该 identity | [0x0092](game/server-to-client/NOTI-0x0092.md) |
| `0x00` NOTI | `0x0099` | `PartyRealtimeMessage` | 仅证明 encoder 可产生该 identity | [0x0099](game/server-to-client/NOTI-0x0099.md) |
| `0x00` NOTI | `0x00AA` | `StoryPauseNotification` | 仅证明 encoder 可产生该 identity | [0x00AA](game/server-to-client/NOTI-0x00AA.md) |
| `0x00` NOTI | `0x00AC` | `ItemCooldownStateMessage`、`TeleportCooldownNotification` | 仅证明 encoder 可产生该 identity | [0x00AC](game/server-to-client/NOTI-0x00AC.md) |
| `0x00` NOTI | `0x00AD` | `AccountGameOptionsMessage` | 仅证明 encoder 可产生该 identity | [0x00AD](game/server-to-client/NOTI-0x00AD.md) |
| `0x00` NOTI | `0x00AE` | `ItemEffectStateMessage` | 仅证明 encoder 可产生该 identity | [0x00AE](game/server-to-client/NOTI-0x00AE.md) |
| `0x00` NOTI | `0x00B1` | `DailyReviveCoinStateMessage` | 仅证明 encoder 可产生该 identity | [0x00B1](game/server-to-client/NOTI-0x00B1.md) |
| `0x00` NOTI | `0x00B7` | `AuctionServiceStateNotice` | 仅证明 encoder 可产生该 identity | [0x00B7](game/server-to-client/NOTI-0x00B7.md) |
| `0x00` NOTI | `0x00CA` | `VillageObjectListMessage` | 仅证明 encoder 可产生该 identity | [0x00CA](game/server-to-client/NOTI-0x00CA.md) |
| `0x00` NOTI | `0x00CD` | `ExpertJobStateMessage` | 仅证明 encoder 可产生该 identity | [0x00CD](game/server-to-client/NOTI-0x00CD.md) |
| `0x00` NOTI | `0x00CF` | `HellPartyInterestNotification` | 仅证明 encoder 可产生该 identity | [0x00CF](game/server-to-client/NOTI-0x00CF.md) |
| `0x00` NOTI | `0x00D0` | `AltarRankingMessage` | 仅证明 encoder 可产生该 identity | [0x00D0](game/server-to-client/NOTI-0x00D0.md) |
| `0x00` NOTI | `0x00D1` | `AltarRewardMessage` | 仅证明 encoder 可产生该 identity | [0x00D1](game/server-to-client/NOTI-0x00D1.md) |
| `0x00` NOTI | `0x00D2` | `AltarWaveMessage` | 仅证明 encoder 可产生该 identity | [0x00D2](game/server-to-client/NOTI-0x00D2.md) |
| `0x00` NOTI | `0x00D3` | `AltarMapMessage` | 仅证明 encoder 可产生该 identity | [0x00D3](game/server-to-client/NOTI-0x00D3.md) |
| `0x00` NOTI | `0x00D4` | `AltarInfoMessage` | 仅证明 encoder 可产生该 identity | [0x00D4](game/server-to-client/NOTI-0x00D4.md) |
| `0x00` NOTI | `0x00D7` | `AltarIntervalMessage` | 仅证明 encoder 可产生该 identity | [0x00D7](game/server-to-client/NOTI-0x00D7.md) |
| `0x00` NOTI | `0x00DB` | `SharedEffectNotification` | 仅证明 encoder 可产生该 identity | [0x00DB](game/server-to-client/NOTI-0x00DB.md) |
| `0x00` NOTI | `0x00FB` | `EquipmentLockStateMessage`、`InventoryLocksMessage`、`TrailingEquipmentLockSnapshotMessage` | 仅证明 encoder 可产生该 identity | [0x00FB](game/server-to-client/NOTI-0x00FB.md) |
| `0x00` NOTI | `0x00FC` | `EquipmentUnlockedNotice` | 仅证明 encoder 可产生该 identity | [0x00FC](game/server-to-client/NOTI-0x00FC.md) |
| `0x00` NOTI | `0x00FE` | `ElevatorStateMessage` | 仅证明 encoder 可产生该 identity | [0x00FE](game/server-to-client/NOTI-0x00FE.md) |
| `0x00` NOTI | `0x0105` | `EplpRechallengeNotification` | 仅证明 encoder 可产生该 identity | [0x0105](game/server-to-client/NOTI-0x0105.md) |
| `0x00` NOTI | `0x0111` | `FriendListMessage`、`FriendRemovedMessage`、`FriendListStateMessage` | 仅证明 encoder 可产生该 identity | [0x0111](game/server-to-client/NOTI-0x0111.md) |
| `0x00` NOTI | `0x0112` | `FriendPresenceMessage` | 仅证明 encoder 可产生该 identity | [0x0112](game/server-to-client/NOTI-0x0112.md) |
| `0x00` NOTI | `0x0114` | `SeriaCommissionWelcomeMessage` | CurrentImplementation，首次答谢礼提示 | [0x0114](game/server-to-client/NOTI-0x0114.md) |
| `0x00` NOTI | `0x0117` | `SecretShopNpcNotification` | 仅证明 encoder 可产生该 identity | [0x0117](game/server-to-client/NOTI-0x0117.md) |
| `0x00` NOTI | `0x0129` | `AltarDifficultyPromptMessage`、`AltarDifficultyResolvedMessage` | 仅证明 encoder 可产生该 identity | [0x0129](game/server-to-client/NOTI-0x0129.md) |
| `0x00` NOTI | `0x0138` | `DungeonEntranceConditionPassedNotification` | 仅证明 encoder 可产生该 identity | [0x0138](game/server-to-client/NOTI-0x0138.md) |
| `0x00` NOTI | `0x0139` | `SeriaCommissionStateMessage` | CurrentImplementation，进城恢复状态 | [0x0139](game/server-to-client/NOTI-0x0139.md) |
| `0x00` NOTI | `0x0158` | `PvpMissionStateMessage` | 仅证明 encoder 可产生该 identity | [0x0158](game/server-to-client/NOTI-0x0158.md) |
| `0x00` NOTI | `0x015B` | `DespairApcInfoNotification` | 仅证明 encoder 可产生该 identity | [0x015B](game/server-to-client/NOTI-0x015B.md) |
| `0x00` NOTI | `0x015C` | `DespairClearRewardNotification` | 仅证明 encoder 可产生该 identity | [0x015C](game/server-to-client/NOTI-0x015C.md) |
| `0x00` NOTI | `0x015F` | `SkillPointSlotStateMessage` | 仅证明 encoder 可产生该 identity | [0x015F](game/server-to-client/NOTI-0x015F.md) |
| `0x00` NOTI | `0x0164` | `QuestVisibilityMessage` | 仅证明 encoder 可产生该 identity | [0x0164](game/server-to-client/NOTI-0x0164.md) |
| `0x00` NOTI | `0x0165` | `UserVisibilityMessage` | 仅证明 encoder 可产生该 identity | [0x0165](game/server-to-client/NOTI-0x0165.md) |
| `0x00` NOTI | `0x0166` | `TitleBookStateMessage` | 仅证明 encoder 可产生该 identity | [0x0166](game/server-to-client/NOTI-0x0166.md) |
| `0x00` NOTI | `0x0167` | `AchievementStateMessage` | 仅证明 encoder 可产生该 identity | [0x0167](game/server-to-client/NOTI-0x0167.md) |
| `0x00` NOTI | `0x0168` | `TitleUnlockedMessage` | 仅证明 encoder 可产生该 identity | [0x0168](game/server-to-client/NOTI-0x0168.md) |
| `0x00` NOTI | `0x017B` | `ClientEffectBaselineMessage` | 仅证明 encoder 可产生该 identity | [0x017B](game/server-to-client/NOTI-0x017B.md) |
| `0x00` NOTI | `0x0183` | `TournamentInfoMessage` | 仅证明 encoder 可产生该 identity | [0x0183](game/server-to-client/NOTI-0x0183.md) |
| `0x00` NOTI | `0x0184` | `TournamentMapMessage` | 仅证明 encoder 可产生该 identity | [0x0184](game/server-to-client/NOTI-0x0184.md) |
| `0x00` NOTI | `0x0185` | `TournamentRewardMessage` | 仅证明 encoder 可产生该 identity | [0x0185](game/server-to-client/NOTI-0x0185.md) |
| `0x00` NOTI | `0x0187` | `CharacterOptionStateMessage` | 仅证明 encoder 可产生该 identity | [0x0187](game/server-to-client/NOTI-0x0187.md) |
| `0x00` NOTI | `0x019D` | `LuckyStarStateMessage` | 仅证明 encoder 可产生该 identity | [0x019D](game/server-to-client/NOTI-0x019D.md) |
| `0x00` NOTI | `0x019F` | `SupportCharacterStateMessage`、`SupportTagNotification` | 仅证明 encoder 可产生该 identity | [0x019F](game/server-to-client/NOTI-0x019F.md) |
| `0x00` NOTI | `0x01A0` | `AdventureGroupLevelUpNotice` | 仅证明 encoder 可产生该 identity | [0x01A0](game/server-to-client/NOTI-0x01A0.md) |
| `0x00` NOTI | `0x01A1` | `InformNoticeNotice` | 仅证明 encoder 可产生该 identity | [0x01A1](game/server-to-client/NOTI-0x01A1.md) |
| `0x00` NOTI | `0x01A8` | `PcRoomPlayTimeStateMessage` | 仅证明 encoder 可产生该 identity | [0x01A8](game/server-to-client/NOTI-0x01A8.md) |
| `0x00` NOTI | `0x01B9` | `SecondaryNoticeStateMessage` | 仅证明 encoder 可产生该 identity | [0x01B9](game/server-to-client/NOTI-0x01B9.md) |
| `0x00` NOTI | `0x01BC` | `StreetAssaultInvitationMessage` | 隔离候选，B 邀请窗 | [0x01BC](game/server-to-client/NOTI-0x01BC.md) |
| `0x00` NOTI | `0x01BD` | `StreetAssaultWaitingMessage` | 隔离候选，A 等待窗 | [0x01BD](game/server-to-client/NOTI-0x01BD.md) |
| `0x00` NOTI | `0x01C0` | `DarkKnightComboStateMessage` | 仅证明 encoder 可产生该 identity | [0x01C0](game/server-to-client/NOTI-0x01C0.md) |
| `0x00` NOTI | `0x01C4` | `SeriaDecorationStage` | 仅证明 encoder 可产生该 identity | [0x01C4](game/server-to-client/NOTI-0x01C4.md) |
| `0x00` NOTI | `0x01C7` | `HotkeyStateMessage`、`LoginHotkeyStateMessage` | 仅证明 encoder 可产生该 identity | [0x01C7](game/server-to-client/NOTI-0x01C7.md) |
| `0x00` NOTI | `0x01EB` | `FatigueAccelerationStateMessage` | 仅证明 encoder 可产生该 identity | [0x01EB](game/server-to-client/NOTI-0x01EB.md) |
| `0x00` NOTI | `0x01F7` | `EntryAdmissionNoticeMessage`、`GameServerNoticeMessage` | 仅证明 encoder 可产生该 identity | [0x01F7](game/server-to-client/NOTI-0x01F7.md) |
| `0x00` NOTI | `0x021C` | `ExpertStoreClosedMessage` | 仅证明 encoder 可产生该 identity | [0x021C](game/server-to-client/NOTI-0x021C.md) |
| `0x00` NOTI | `0x021E` | `ItemUsageCountMessage`、`UsableCountBaselineMessage` | 仅证明 encoder 可产生该 identity | [0x021E](game/server-to-client/NOTI-0x021E.md) |
| `0x00` NOTI | `0x021F` | `BossTowerBaselineMessage` | 仅证明 encoder 可产生该 identity | [0x021F](game/server-to-client/NOTI-0x021F.md) |
| `0x00` NOTI | `0x0227` | `DungeonRemainingEntriesMessage` | CurrentImplementation，投影绝对剩余次数。格拉西亚 4108–4111 已接入并待 A21 实机 | [0x0227](game/server-to-client/NOTI-0x0227.md) |
| `0x00` NOTI | `0x022F` | `DungeonEntranceTargetIconsNotification` | 仅证明 encoder 可产生该 identity | [0x022F](game/server-to-client/NOTI-0x022F.md) |
| `0x00` NOTI | `0x023F` | `AcceptedQuestProgressMessage` | 仅证明 encoder 可产生该 identity | [0x023F](game/server-to-client/NOTI-0x023F.md) |
| `0x00` NOTI | `0x0245` | `KnightShieldDeckMessage` | 仅证明 encoder 可产生该 identity | [0x0245](game/server-to-client/NOTI-0x0245.md) |
| `0x00` NOTI | `0x025B` | `ChampionBreakStateMessage` | 仅证明 encoder 可产生该 identity | [0x025B](game/server-to-client/NOTI-0x025B.md) |
| `0x00` NOTI | `0x025C` | `DungeonClearTimeLimitMessage` | 仅证明 encoder 可产生该 identity | [0x025C](game/server-to-client/NOTI-0x025C.md) |
| `0x00` NOTI | `0x0264` | `DungeonFeverGaugeMessage` | 仅证明 encoder 可产生该 identity | [0x0264](game/server-to-client/NOTI-0x0264.md) |
| `0x00` NOTI | `0x0278` | `MirrorDungeonMissionNotification` | 仅证明 encoder 可产生该 identity | [0x0278](game/server-to-client/NOTI-0x0278.md) |
| `0x00` NOTI | `0x0279` | `MirrorDungeonQuotaMessage` | 仅证明 encoder 可产生该 identity | [0x0279](game/server-to-client/NOTI-0x0279.md) |
| `0x00` NOTI | `0x027F` | `CardGameNpcMessage` | CurrentImplementation，活动 NPC 投影 | [0x027F](game/server-to-client/NOTI-0x027F.md) |
| `0x00` NOTI | `0x0286` | `DailyChallengeStateMessage` | 仅证明 encoder 可产生该 identity | [0x0286](game/server-to-client/NOTI-0x0286.md) |
| `0x00` NOTI | `0x0289` | `HonorLevelInfoNotice`、`HonorProgressStateMessage` | 仅证明 encoder 可产生该 identity | [0x0289](game/server-to-client/NOTI-0x0289.md) |
| `0x00` NOTI | `0x02A7` | `HellPartyMonsterInfoNotification` | 仅证明 encoder 可产生该 identity | [0x02A7](game/server-to-client/NOTI-0x02A7.md) |
| `0x00` NOTI | `0x02CE` | `MailRecipientRosterNotice` | 本服名单显示和软删除后更新已实机 | [0x02CE](game/server-to-client/NOTI-0x02CE.md) |
| `0x00` NOTI | `0x02D5` | `DailyScheduleStateMessage` | 仅证明 encoder 可产生该 identity | [0x02D5](game/server-to-client/NOTI-0x02D5.md) |
| `0x00` NOTI | `0x02F7` | `RuinsLicenseNotification` | 仅证明 encoder 可产生该 identity | [0x02F7](game/server-to-client/NOTI-0x02F7.md) |
| `0x00` NOTI | `0x02F8` | `RuinsByteNotification` | 仅证明 encoder 可产生该 identity | [0x02F8](game/server-to-client/NOTI-0x02F8.md) |
| `0x00` NOTI | `0x02F9` | `RuinsClearNotification` | 仅证明 encoder 可产生该 identity | [0x02F9](game/server-to-client/NOTI-0x02F9.md) |
| `0x00` NOTI | `0x02FA` | `RuinsByteNotification` | 仅证明 encoder 可产生该 identity | [0x02FA](game/server-to-client/NOTI-0x02FA.md) |
| `0x00` NOTI | `0x02FB` | `RuinsByteNotification` | 仅证明 encoder 可产生该 identity | [0x02FB](game/server-to-client/NOTI-0x02FB.md) |
| `0x00` NOTI | `0x0326` | `DimensionDungeonQuotaMessage` | 仅证明 encoder 可产生该 identity | [0x0326](game/server-to-client/NOTI-0x0326.md) |
| `0x00` NOTI | `0x0331` | `IpGnoLimitStateMessage` | 入场零计数 IPGNO 列表 | [0x0331](game/server-to-client/NOTI-0x0331.md) |
| `0x00` NOTI | `0x0333` | `BossTowerInfoNotification` | 仅证明 encoder 可产生该 identity | [0x0333](game/server-to-client/NOTI-0x0333.md) |
| `0x00` NOTI | `0x0334` | `BossTowerMapNotification` | 仅证明 encoder 可产生该 identity | [0x0334](game/server-to-client/NOTI-0x0334.md) |
| `0x00` NOTI | `0x0335` | `BossTowerRewardNotification` | 仅证明 encoder 可产生该 identity | [0x0335](game/server-to-client/NOTI-0x0335.md) |
| `0x00` NOTI | `0x0336` | `BossTowerContinueNotification` | 仅证明 encoder 可产生该 identity | [0x0336](game/server-to-client/NOTI-0x0336.md) |
| `0x00` NOTI | `0x033F` | `ScheduledActivityStateMessage`、`ScheduledDungeonStateMessage`、`ScheduledQuestStateMessage` | CurrentImplementation，ManagedEvents 编码声明贡献的定时开放状态，含疯狂实验室 4130 候选 | [0x033F](game/server-to-client/NOTI-0x033F.md) |
| `0x00` NOTI | `0x0344` | `PurchaseRestrictionCompatibilityMessage` | 仅证明 encoder 可产生该 identity | [0x0344](game/server-to-client/NOTI-0x0344.md) |
| `0x00` NOTI | `0x0353` | `LotteryCounterStateMessage` | 仅证明 encoder 可产生该 identity | [0x0353](game/server-to-client/NOTI-0x0353.md) |
| `0x00` NOTI | `0x035B` | `GuardianAltarStageInfoMessage` | 仅证明 encoder 可产生该 identity | [0x035B](game/server-to-client/NOTI-0x035B.md) |
| `0x00` NOTI | `0x035C` | `GuardianAltarMapMessage` | 仅证明 encoder 可产生该 identity | [0x035C](game/server-to-client/NOTI-0x035C.md) |
| `0x00` NOTI | `0x035D` | `GuardianAltarSpawnMessage` | 仅证明 encoder 可产生该 identity | [0x035D](game/server-to-client/NOTI-0x035D.md) |
| `0x00` NOTI | `0x0360` | `GuardianAltarEplpMessage` | 仅证明 encoder 可产生该 identity | [0x0360](game/server-to-client/NOTI-0x0360.md) |
| `0x00` NOTI | `0x0361` | `GuardianAltarResultMessage` | 仅证明 encoder 可产生该 identity | [0x0361](game/server-to-client/NOTI-0x0361.md) |
| `0x00` NOTI | `0x0362` | `GuardianAltarProfileMessage` | 仅证明 encoder 可产生该 identity | [0x0362](game/server-to-client/NOTI-0x0362.md) |
| `0x00` NOTI | `0x036A` | `CubeProgressionStateMessage` | 仅证明 encoder 可产生该 identity | [0x036A](game/server-to-client/NOTI-0x036A.md) |
| `0x00` NOTI | `0x0381` | `CollectionBoxCompatibilityMessage` | 仅证明 encoder 可产生该 identity | [0x0381](game/server-to-client/NOTI-0x0381.md) |
| `0x00` NOTI | `0x039B` | `GoldLimitStateMessage` | 升档成功和选角中的共用档位 | [0x039B](game/server-to-client/NOTI-0x039B.md) |
| `0x00` NOTI | `0x03C1` | `RentalStateMessage` | 仅证明 encoder 可产生该 identity | [0x03C1](game/server-to-client/NOTI-0x03C1.md) |
| `0x00` NOTI | `0x03CD` | `WeddingProposalNotification` | 仅证明 encoder 可产生该 identity | [0x03CD](game/server-to-client/NOTI-0x03CD.md) |
| `0x00` NOTI | `0x03CE` | `WeddingResponseNotification` | 仅证明 encoder 可产生该 identity | [0x03CE](game/server-to-client/NOTI-0x03CE.md) |
| `0x00` NOTI | `0x03CF` | `WeddingAvatarNotification` | 仅证明 encoder 可产生该 identity | [0x03CF](game/server-to-client/NOTI-0x03CF.md) |
| `0x00` NOTI | `0x03D0` | `WeddingInfoMessage` | 仅证明 encoder 可产生该 identity | [0x03D0](game/server-to-client/NOTI-0x03D0.md) |
| `0x00` NOTI | `0x03D1` | `HousingRingMessage` | 仅证明 encoder 可产生该 identity | [0x03D1](game/server-to-client/NOTI-0x03D1.md) |
| `0x00` NOTI | `0x03D3` | `WeddingLovePointNotification` | 仅证明 encoder 可产生该 identity | [0x03D3](game/server-to-client/NOTI-0x03D3.md) |
| `0x00` NOTI | `0x03D4` | `WeddingChurchPreparationNotification` | 仅证明 encoder 可产生该 identity | [0x03D4](game/server-to-client/NOTI-0x03D4.md) |
| `0x00` NOTI | `0x03D5` | `WeddingLetterNotification` | 仅证明 encoder 可产生该 identity | [0x03D5](game/server-to-client/NOTI-0x03D5.md) |
| `0x00` NOTI | `0x03D6` | `WeddingInvitedGuestsNotification` | 仅证明 encoder 可产生该 identity | [0x03D6](game/server-to-client/NOTI-0x03D6.md) |
| `0x00` NOTI | `0x03D7` | `WeddingBeginNotification` | 仅证明 encoder 可产生该 identity | [0x03D7](game/server-to-client/NOTI-0x03D7.md) |
| `0x00` NOTI | `0x03D8` | `CoupleRoomEmptyCompatibilityMessage`、`HousingRoomMessage` | 仅证明 encoder 可产生该 identity | [0x03D8](game/server-to-client/NOTI-0x03D8.md) |
| `0x00` NOTI | `0x03D9` | `HousingStorageMessage` | 仅证明 encoder 可产生该 identity | [0x03D9](game/server-to-client/NOTI-0x03D9.md) |
| `0x00` NOTI | `0x03DA` | `HousingMoveMessage` | 仅证明 encoder 可产生该 identity | [0x03DA](game/server-to-client/NOTI-0x03DA.md) |
| `0x00` NOTI | `0x03DB` | `HousingDeleteMessage` | 仅证明 encoder 可产生该 identity | [0x03DB](game/server-to-client/NOTI-0x03DB.md) |
| `0x00` NOTI | `0x03DC` | `HousingTreeMessage` | 仅证明 encoder 可产生该 identity | [0x03DC](game/server-to-client/NOTI-0x03DC.md) |
| `0x00` NOTI | `0x03DE` | `HousingRewardsMessage` | 仅证明 encoder 可产生该 identity | [0x03DE](game/server-to-client/NOTI-0x03DE.md) |
| `0x00` NOTI | `0x03DF` | `CapsuleStateMessage` | 仅证明 encoder 可产生该 identity | [0x03DF](game/server-to-client/NOTI-0x03DF.md) |
| `0x00` NOTI | `0x03E0` | `CapsuleEnergyMessage` | 仅证明 encoder 可产生该 identity | [0x03E0](game/server-to-client/NOTI-0x03E0.md) |
| `0x00` NOTI | `0x03E9` | `SaoCurrentFloorNotification` | 仅证明 encoder 可产生该 identity | [0x03E9](game/server-to-client/NOTI-0x03E9.md) |
| `0x00` NOTI | `0x03EA` | `SaoClearRewardNotification` | 仅证明 encoder 可产生该 identity | [0x03EA](game/server-to-client/NOTI-0x03EA.md) |
| `0x00` NOTI | `0x03EB` | `CollectionBoxContentsMessage` | 仅证明 encoder 可产生该 identity | [0x03EB](game/server-to-client/NOTI-0x03EB.md) |
| `0x00` NOTI | `0x0406` | `LuckyCharacterListMessage` | CurrentImplementation，幸运角色切片与选角／刷新／回城参与者 | [0x0406](game/server-to-client/NOTI-0x0406.md) |
| `0x00` NOTI | `0x0420` | `PairPuzzleStateMessage` | 首版候选，活动刷新自动验证 | [0x0420](game/server-to-client/NOTI-0x0420.md) |
| `0x00` NOTI | `0x042B` | `GoldSilverHornQuotaMessage` | 仅证明 encoder 可产生该 identity | [0x042B](game/server-to-client/NOTI-0x042B.md) |
| `0x00` NOTI | `0x042D` | `WeeklyAttendanceStateMessage` | CurrentImplementation，周签到切片在日历后贡献状态 | [0x042D](game/server-to-client/NOTI-0x042D.md) |
| `0x00` NOTI | `0x0465` | `EpicBookStateMessage` | 仅证明 encoder 可产生该 identity | [0x0465](game/server-to-client/NOTI-0x0465.md) |
| `0x00` NOTI | `0x0466` | `CharacterManageInfoMessage` | 仅证明 encoder 可产生该 identity | [0x0466](game/server-to-client/NOTI-0x0466.md) |
| `0x00` NOTI | `0x0499` | `CardGameStatusMessage` | CurrentImplementation，活动进度和领取状态 | [0x0499](game/server-to-client/NOTI-0x0499.md) |
| `0x00` NOTI | `0x04B8` | `JoustStateMessage` | CurrentImplementation，比武入场及生命周期状态 | [0x04B8](game/server-to-client/NOTI-0x04B8.md) |
| `0x00` NOTI | `0x04B9` | `JoustInfoMessage` | CurrentImplementation，比武资料及入场／刷新快照 | [0x04B9](game/server-to-client/NOTI-0x04B9.md) |
| `0x00` NOTI | `0x04BA` | `JoustBetsMessage` | CurrentImplementation，比武投注及入场／刷新快照 | [0x04BA](game/server-to-client/NOTI-0x04BA.md) |
| `0x00` NOTI | `0x04BB` | `JoustResultsMessage` | CurrentImplementation，比武生命周期赛果 | [0x04BB](game/server-to-client/NOTI-0x04BB.md) |

<!-- rks:server-coverage:end -->

## 2026-09-21 复活币实现候选

2026-10-19：普通消耗品42由001E（本次实机入口）与兼容002C共用扣物品与加币事务；每日免费领取CMD00CF已接线，NOTI00B1统一投影当日领取状态。规则为每角色每业务日一次且余额必须为0。来源等级为PVF + ClientStatic + CurrentImplementation及现场日志；修正后流程待实机验收。见[实施与边界](../Document/ReviveCoins-20261019.md)。

CMD [0029 USE_COIN](game/client-to-server/0x0029.md)：请求 2B，成功 ACK 4B；事务扣付款人一枚币、NOTI 0020 state=1 广播并取消全灭计时。ACK flag 首轮取 1，业务值与实机复活尚待验证，不标记 ClientVerified。

## 虚弱投影（2026-09-21）

[NOTI 0x0021](game/server-to-client/NOTI-0x0021.md)：登录 32/100 单值实验经用户实机确认；已接内存虚弱与自然恢复，完整生命周期待用户实机验收。CMD 0009 付费恢复仍未实现。

- 2026-09-21：`0x0022` 转职任务奖励实现与候选17B特殊ACK，规则/事务测试通过；A21实机验收待完成，详见 [FINISH_QUEST](game/client-to-server/0x0022.md)。
- 2026-10-13：`0x0022` 增加一次觉醒奖励结算，保留已学技能并合并新增免费技能；chain=2回完整两页技能，真实PVF任务977与回滚/发帧测试通过，A21实机验收待完成。二觉最终奖励暂拒绝，详见 [FINISH_QUEST](game/client-to-server/0x0022.md)。

- 2026-09-22：黄金翻牌第10次免费及额度用尽后的付费入口经用户验收；服务日志扣费0，持久化已用次数9→10，见 [SELECT_CARD](game/client-to-server/0x0047.md)。

### 2026-09-22 PREMIUM_SERVICE 使用上报

CMD036F category1/slot3（BUFF）、slot4（HP/MP恢复）使用上报已接入完整权威快照应答。slot3按PVF每日10次、同角色同实例最多消费一次；234已实测9→10、下一图无BUFF且保持10，ClientVerified。slot4不额外回血、不新增每日用量，回包后及再次入图恢复已用户验收；到期/跨日刷新仍为自动化验证。见[上报与应答](game/client-to-server/0x036F.md)。

## 2026-09-22 普通袖珍罐崩溃纠正

原13B开始包造成A21越界，撤回两阶段/00D9设计。普通模式0一次事务并返回62B结果；补齐两个嵌套读取字段（3B），真实读取载荷61/61。三种普通装备罐的显示、入包、数量及重登已由用户验收。[请求](game/client-to-server/0x001B.md)、[响应](game/server-to-client/CMD-0x001B.md)。7110/7120/7150基础闭环及#121随机开罐已ClientVerified；启动预加载1569种定义，按实际PVF权重抽取，六次随机实机提交成功。区间概率依自动化验证，契约模式和其他罐型未扩大验收。

## 2026-09-23 双倍开罐与续购验收

CMD001B mode1双倍显示/发奖、CMD0040购买后036F slot1刷新、每日累计30次后续购不恢复已ClientVerified。只读数据库最终累计30/本轮8；跨日与事务回滚由154项相关自动化测试覆盖。普通开罐与双倍仍使用62B成功应答。NOTI0353比较提示经0/30及29/30普通开罐差分验证，维持0/0兼容部署，文案语义问题留#122；不把0353解释为实际额度校验。上述30次业务为用户确认的本服规则。

> 2026-09-23 技能配置：领域支持N套及Reset/ResetAll，首次转职重置；CMD001D遗忘河之水退点与CMD0104双页切换候选实现完成，实机验收待执行。参见Document/技能配置与重置实施.md。

### 2026-09-24 技能槽位调整

`CMD 0x001C CHANGE_SKILLSLOT` 读取页与两槽，在选中角色的技能组中事务交换，提交后 ACK。2026-09-24 用户确认普通 PVE 四种拖放及重选后布局持久化。2026-12-03 更新受理条件后，用户确认 CH60 拖放通过。见 [协议记录](game/client-to-server/0x001C.md#2026-12-03-换槽受理规则)。

### 2026-09-24 无色消耗与空槽投影验收

- [CMD 0x0012](game/client-to-server/0x0012.md)：无色技能正常消费账号材料、不再断线，用户实机验收通过。
- [NOTI 0x000E](game/server-to-client/NOTI-0x000E.md)：最后一瓶遗忘河之水消耗后立即清槽，用户实机验收通过。

上述具体路径标记 ClientVerified；未扩展到其他材料或容器场景。

### 2026-09-24 角色设置原样持久化（过渡态）

[CMD 0x01C0](game/client-to-server/0x01C0.md) 接入角色设置 blob 保存，NOTI 0187 登录回放。实现及自动化验证完成，待实机验收；内部逐字段语义解析由 [#129](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/129) 跟踪。

## 2026-12-03 写信「我的角色」（#44，本服名单已实机）

[CMD 0x0314](game/client-to-server/0x0314.md) 查询当前入场角色所属账号的本服存活角色，[NOTI 0x02CE](game/server-to-client/NOTI-0x02CE.md) 仅回请求连接。A21 静态确认空请求体、帧头区服组及通知读取形状。隔离 TCP 验证本服与其他组、名单范围和普通收件人查询。用户确认本服名单显示及删除后重新查看的结果。填名和原生往返逐字段抓包待补。邮资、退信和跨世界寄件独立跟踪。[实机记录](../Document/tasks/a21-issue-44-mail-recipient-roster/user-test.md)

## A21 浮潜活动（#510，已定位客户端静态路径）

活动身份 `2361` 控制城镇 HUD，原生窗口发送 [CMD `0x04DF`](game/client-to-server/0x04DF.md) 查询和潜水动作。[NOTI `0x006C`](game/server-to-client/NOTI-0x006C.md#a21-浮潜活动入口510) 传入身份和活动扩展数据，[NOTI `0x049D`](game/server-to-client/NOTI-0x049D.md) 投影进度。萌萌鲨采用 PVF 原生点位和 `[open visible event] 2361`。一期已在寂静城 `22:0` 实机验证萌萌鲨开关；1123 的实机推荐地下城四次通关已记入浮潜进度。[活动取证与验收路径](../Document/tasks/a21-activity-510/README.md)

## 2026-09-25 邮箱基础闭环补充

005E/013B发送、0144收件人查询、0060打开、005F逐附件领取、0086已读与幂等删除已接入；NOTI0061用于登录/打开投影，0063用于在线提醒。用户已验收文字、装备、材料、金币与混合附件正常收发领取；不将未测试拒绝提示、非ASCII姓名、时装/宠物、保存/退回升级ClientVerified。逐消息人工区和 `Document/tasks/mailbox-protocol/verification/closeout-20260925.md` 提供证据边界。

2026-09-25：NOTI0063双账号双向在线通知、保留旧邮件后再次收信提醒均由用户实机验收，具体行为标ClientVerified；计数口径仍未差分定案。

## 2026-09-26 晶之契约选择接入

CMD [0218](game/client-to-server/0x0218.md)：选择保存、3B成功ACK及036A即时投影已实现并通过自动测试。NOTI [036A](game/server-to-client/NOTI-0x036A.md)复用登录投影。ClientStatic/ServerImplemented，战斗消费待实机，未标ClientVerified。

## 2026-09-26 特效材料消费接入

CMD [0012](game/client-to-server/0x0012.md)增加operation=3特效消费；晶之契约通过独立0170兼容插件恢复原生消费上报。无服务端消费timer；自动测试通过，ClientStatic/ServerImplemented，待用户实机验证，不标ClientVerified。

## 2026-09-26 晶之契约最终验收

#131本轮收口：0218选择、036A投影、0012 operation3特效消费与0170兼容插件已交付。金色效果、正常扣料、耗尽停止和归零不出现获取图标均由用户确认；对应路径ClientVerified。账号余额为0仅消费ACK，非零仍补000E；普通携带物清槽不变。购买/期限边界有自动测试，其他晶体及组队未逐项实测。详见[最终验收与限制](../Document/晶之契约最终验收-20260926.md)，替代上方晶之契约“待用户实机”的阶段状态。


## 2026-09-29 黑钻阶段收尾

[CMD00D7](game/client-to-server/0x00D7.md)普通/高级黑钻售货机连续单抽已实机验收；[CMD0047](game/client-to-server/0x0047.md)单人、多人黄金牌内容显示已验收。姓名黑钻图标、疲劳扣点/重登/零疲劳拒绝及疲劳药次数显示均按用户实测记录验收。黑钻5%通关经验仍为已实现/自动验证，尚无专项实机确认。公告延期到聊天系统#61。完整边界见[阶段收尾](../Document/黑钻最终验收-20260929.md)。

## 2026-10-01 普通设计图制作

[COMPOUND_ITEM 0x0019](game/client-to-server/0x0019.md)新增1287设计图9B实帧，接入PVF需求/产物规则、同事务消费/入包、[CMD结果](game/server-to-client/CMD-0x0019.md)及库存刷新。WireCaptured + ClientStatic + 70Reference + ContentStatic + CurrentImplementation；[人工验收](../Document/tasks/recipe-crafting/Human-Test-List.md)待执行，未标ClientVerified。

### 2026-10-05 累计周签到实施补充

| 族 | Type | 本服映射 | 证据边界 | 记录 |
|---|---|---|---|---|
| NOTI | 0x042D | WeeklyAttendanceStateMessage | ClientStatic 450B及偏移；CurrentImplementation 状态刷新及推荐次数封顶，未ClientVerified | [042D](game/server-to-client/NOTI-0x042D.md) |
| CMD | 0x0441 | WeeklyAttendanceRequest / WeeklyAttendanceResponse | ClientStatic 请求14B opaque / 响应4B；CurrentImplementation 原子奖励，未ClientVerified | [0441](game/client-to-server/0x0441.md) |
| CMD | 0x0447 | AvatarCompoundPlusRequest / AvatarCompoundPlusResponse | WireCaptured 两种请求145B；两种成功及 10007246 通用拒绝 ClientVerified | [0447](game/client-to-server/0x0447.md) |

### 随时出席活动 2370（#544）

**ClientStatic**。国服「随时出席」活动 2370 的 `0x01FD` 窗口由
[NOTI 0x049D](game/server-to-client/NOTI-0x049D.md#a21-随时出席活动-2370) 推进，
累计奖励请求为 [CMD 0x04E9](game/client-to-server/0x04E9.md#a21-随时出席累计领奖)。
旧 [NOTI 0x03A4](game/server-to-client/NOTI-0x03A4.md#a21-签到窗口) 和
[CMD 0x03C2](game/client-to-server/0x03C2.md#a21-签到窗口) 共用另一窗口 `0x01B1`。
**CurrentImplementation / WireTest**。2370 独立启用，推荐图达标自动发日奖，累计档通过
`0x04E9` 领取。 [活动扩展行](game/server-to-client/NOTI-0x006C.md#随时出席活动扩展行)
提供当日目标，`0x049D` 投影账号累计天数和领取情况。正常进城的原生图标、领奖实帧及显示均待实机。
日服旧日签与补签规则仍为 **Unknown**。
见 [活动版本与验收路径](../Document/tasks/a21-activity-544/README.md)。

| 协议族 | Type | 本服映射 | 证据 | 记录 |
|---|---|---|---|---|
| `0x01` | `0x04E9` | `DailyAttendanceClaimDecoder` | ClientStatic 14B，CurrentImplementation | [请求](game/client-to-server/0x04E9.md) |
| `0x01` CMD | `0x04E9` | `DailyAttendanceClaimResponse` | CurrentImplementation 空 ACK | [回执](game/client-to-server/0x04E9.md) |
| `0x00` NOTI | `0x049D` | `DailyAttendanceStateMessage` | ClientStatic 短形，CurrentImplementation 2370 状态 | [状态](game/server-to-client/NOTI-0x049D.md) |

## 2026-10-10 配额职责与镜像次数同步

[NOTI0279](game/server-to-client/NOTI-0x0279.md)为两个u32快照，第二字段Confirmed为已入场数，第一字段Unknown且保守写0。补入统一配额投影，保持加载仅NOTI001E；本次实机待验收，未标ClientVerified。[021E](game/server-to-client/NOTI-0x021E.md)和[CMD036F](game/server-to-client/CMD-0x036F.md)复用原编码，由提交后变化投影读取当前次数。消耗品、权益、镜像计数经直接事件进入中央服务，同一业务事务更新，异步订阅不再承担扣次。[职责与验收](../Document/tasks/usage-quota-direct-events-20261010/spec.md)。

## 2026-10-11 绝望之塔初次实现（待实机）

2026-10-20 `CurrentImplementation`：下一层按1→100→1循环，100层结算仍按冻结的100层实例发奖，每日资格不因循环重置；原有NOTI001B选图状态投影读取循环后的下一层。当前服务PVF的100层→下一业务日第1层入场、结算和幂等自动回归通过。用户同日确认客户端通关100层后循环到1层正常，该正常路径记为有限范围`ClientVerified`，#174已验收关闭；未将奖励重放、回滚等边界升级为实机已验证，也未新增逐字段抓包证据。见[实现规则](../Document/DespairTower.md)。

2026-10-13 `ClientStatic / CurrentImplementation`：修复场景楼层牌一直显示 1。NOTI001C 小地图组后的第一个字段实际为 u16 场景楼层（无图标时 offset 12），客户端物件 10386 由该值组合数字动画；现在写入已冻结的实际入场层数，普通报文保持。见[协议更正](game/server-to-client/NOTI-0x001C.md#2026-10-13-更正场景楼层不是固定标记)及[取证](../Document/outputs/despair-floor-sign-20261013/evidence.md)。未部署，无新增实帧或 ClientVerified。

[NOTI015B](game/server-to-client/NOTI-0x015B.md) 动态层 APC 资料、[NOTI015C](game/server-to-client/NOTI-0x015C.md) 专用通关奖励已编码并接入。布局为 ClientStatic 前缀 + UpstreamReference 完整结构；服务器入场、楼层和每日记录为 CurrentImplementation，尚未取得 ClientVerified。见 [实现规则](../Document/DespairTower.md)。

## 2026-10-13 黄金蜜蜡再封装（待实机）

2026-10-13 黄金蜜蜡 CurrentImplementation：CMD0051 按材料进入独立再封装领域，读取 PVF reseal 费用表，扣料和原装备封装／次数增长同事务；成功操作类型1，原调级为2。Attribute高三位记录0..7次，保留强化与其他装备属性。已观察旧服务拒绝请求的日志，未归档原始请求帧，尚非 ClientVerified。见[请求](game/client-to-server/0x0051.md)、[结果](game/server-to-client/CMD-0x0051.md)及[验收清单](../Document/EquipmentReseal-20261013.md)。

## 2026-10-13 设置blob持久化

C5／C6／170事务保存接线完成，C0补选角生命周期保护；AD／1C7／187在登录／选角恢复。
1C7从旧二进制槽表改为当前A21文本。当前为ServerImplemented、ClientStatic，未新增ClientVerified。
详见[设置族](patterns/game-settings.md)及[静态证据](patterns/data/traces/a21-settings-text-static-20261013.md)。

## 角色心情 #410（同屏刷新及观察者重选回区实机通过）

ClientStatic / ContentStatic / CurrentImplementation。城镇普通心情经双向
[CMD 0x00FE](game/client-to-server/0x00FE.md) 保存并回执，
[NOTI 0x0002 subtype 0](game/server-to-client/NOTI-0x0002.md#角色心情) 向当前可见会话投影同一心情。
已有普通心情实时刷新 WireCaptured，且「幸福」从设置端到同屏旁观端有 ClientVerified。
拒绝、并发、入场字段和重连重读有隔离自动验证。旧构建已复现旁观端重选角色后进区丢失心情特效，
并抓到正确心情值在对方位置及区域名册之前发送。
区域现身在名册之后补发非普通心情。修订版已确认「2222」重选后回到同一区域时能看到「111」的「伤心」。
本人普通城镇登录在入场名册后补发已保存心情，用户确认 17:21 双端冷启动恢复通过。
17:17 的冷启动失败样本仍保留在验收记录中。
还原普通及聊天表情对照待实机。
[双端验收](../Document/tasks/a21-issue-410/user-test.md)。

## 2026-11-07 券开光 0x010F（镇魂释魂，待实机）

[UPGRADE_CHRONICLE 0x010F](game/client-to-server/0x010F.md) 从"布局已闭合、未实现"变为已实现：19B 请求按主背包槽读券和目标，
券 19（释魂之真灵转换书 10150749）把镇魂武器按 `[emancipate]` 块原位转换为 `[output]` 模板，UID 不变，同事务扣券 1 与 `[input]` 材料。
[CMD 结果](game/server-to-client/CMD-0x010F.md)只含扣减行，新模板以 NOTI 0x000E 先清后填下发。ClientStatic + ContentStatic + 70Reference + CurrentImplementation；
自动测试覆盖成功、拒绝不扣资源、写库失败回滚与重放。尚无实帧，未 ClientVerified。其余券值未启用（龙跃 2/3 由 #281 接入）。
方案与证据见 [镇魂任务资料](../Document/tasks/requiem-weapon/design.md)。

2026-11-07 同日补充：转换书开光经用户在默认端口测试服实测"符合预期"，该流程记为有限范围 ClientVerified，仍无归档实帧。
[COMPOUND_ITEM 0x0019](game/client-to-server/0x0019.md) 接入 31 张释魂设计图：成功率按万分比（用户决定），
成功原位换模板并封装、失败留武器发浓缩的灵魂；0x0019 失败码改按客户端表（满包 0x04、异界 0x13、未修理 0xD9）。
CurrentImplementation + 自动测试，待实机。


## 远古每日任务与每日挑战状态（#144，实机准备）

现行 dev 和 release PVF 未登记艾丽丝旧常驻远古每日任务 ID。普通远古循环保有自己的 [#144 任务清单与实机步骤](../Document/tasks/a21-issue-144/acceptance.md)。

## 每日挑战快照与组领奖（#90）

[NOTI 0x0286](game/server-to-client/NOTI-0x0286.md#a21-快照布局) 的 A21 五标记快照已有非空条目显示及同账号角色隔离实机结果。普通远古诺伊佩拉自然通关已实机确认推进挑战，对应出站顺序 `0x0286 → 0x0287`。[CMD 0x02BC](game/client-to-server/0x02BC.md#a21-组领奖) 已实机确认远古组奖 ×5、镇魂曲组奖 ×15。日切和组奖拒绝待实机。见 [#90 实机领奖](../Document/tasks/a21-issue-90/acceptance.md#实机领奖)。

[CMD 0x0026](game/client-to-server/0x0026.md#a21-诺伊佩拉技能对照2026-12-01) 已采集剑神一觉与普通技能对照，并接入一觉挑战计数。[CMD 0x0012](game/client-to-server/0x0012.md#a21-每日挑战无色技能计数2026-12-01) 的无色技能计数覆盖角色材料栏和账号共享材料栏。被击和连击各九条采用 A21 结算后的 [CMD 0x0021](game/client-to-server/0x0021.md#每日挑战) 减一请求，服务端核对已结算副本与游戏日并去重。见 [#90 当前实现与待取证项](../Document/tasks/a21-issue-90/acceptance.md#当前实现与待取证项)。

## 众神之墓（#517，本地候选）

`ContentStatic / UpstreamStatic / CurrentImplementation`。GM 活动 `10002` 通过 [NOTI 006C](game/server-to-client/NOTI-0x006C.md#众神之墓517) 投影客户端身份 `2285`，候选 PVF 注册议会厅和独立世界图。沿用 [CMD 0024](game/client-to-server/0x0024.md)、[CMD 000F](game/client-to-server/0x000F.md)、[CMD 0010](game/client-to-server/0x0010.md) 进入普通 `4112` 或公会 `4113`。A21 实机验证两版入场和公会版单刷结算，自动验证两版通关与碎片兑换。[候选与实机步骤](../Document/tasks/a21-activity-517/README.md)

## 四天一挑战（#543，跨区活动候选）

`ClientStatic` / `ContentStatic` / `CurrentImplementation`。[NOTI `0x006C`](game/server-to-client/NOTI-0x006C.md#四天一挑战入口与周期) 的活动 220 对应城镇信息按钮 `0x5B` 和窗口 `0x1F3`，窗口按起始日历时间展示四天一轮。[CMD `0x02CE`](game/client-to-server/0x02CE.md) 选挑战，[CMD `0x02CF`](game/client-to-server/0x02CF.md) 查状态及领普通／累计奖，[NOTI `0x029E`](game/server-to-client/NOTI-0x029E.md) 消费 19 字节状态。首版按轮共享账号进度，使用推荐地下城通关和普通副本经验推进，邮件和领奖位一并提交。日服原服规则及 A21 候选实机待验。见 [#543 首版与实机步骤](../Document/tasks/a21-activity-543/README.md#首版服务端规则)。

国服原生窗口以当前挑战 ID 和首字节判断能否选择。普通领奖区在当前挑战 ID 非零时显示，并比较进度与门槛判断能否领取。已领奖位图控制目标列表标记和累计奖。候选服在本轮普通奖已领时清除客户端当前挑战并锁定本轮选择，保留已领奖位图。见 [选择请求](game/client-to-server/0x02CE.md) 和 [状态快照](game/server-to-client/NOTI-0x029E.md#四天一挑战状态快照543)。

## 不死鸟的恩泽（#542，原生面板）

**ClientVerified（角色名和等级档） / WireCaptured / CurrentImplementation。** 2015 成长支援窗口 `0x334` 接收 [NOTI 0x045F](game/server-to-client/NOTI-0x045F.md)，读取参与资格、等级、通关数和角色名。1123 实机点击领取采得 [CMD 0x0477](game/client-to-server/0x0477.md) 的两条等级档请求。候选服已接通七档等级奖励，按账号期次通过邮件结算并刷新等级领取位，实际领奖画面待验。见 [#542 实机步骤](../Document/tasks/a21-activity-542/README.md#2026-12-07-原生面板)。

**ClientStatic / CurrentImplementation。** `0x045F` 正文偏移 17 直接控制末行强化奖励状态，点击发送 `0x0477` 组 3 档 0。隔离服务端用既有 +14 武器验证了可领、已领状态与光环礼盒邮件去重。画面待实机确认。[#542 验证记录](../Document/tasks/a21-activity-542/README.md#2026-12-07-强化达成与通关计数)

**ClientStatic / CurrentImplementation。** `0x0477` 组 2 领取五个当日和一个累计通关档，`0x045F` 正文偏移 13 的位 0–5 回传领取状态。隔离服务端以 15 次当日、99 次累计逐档领取并重发，只发五个强化器与一张永久兑换券。[#542 通关领取验证](../Document/tasks/a21-activity-542/README.md#2026-12-07-原生通关档领取)

**WireCaptured / CurrentImplementation。** 1123 点击永久兑换捕获 [CMD 0x0424](game/client-to-server/0x0424.md)，正文末尾为主背包武器槽和券槽。隔离服重放后原 UID 原位转永久，强化和锻造保留，只扣一张永久券。原生客户端结果待复测。

**WireCaptured / ClientVerified / CurrentImplementation。** 1123 实机点击兑换发出 [CMD 0x0425](game/client-to-server/0x0425.md)，正文末尾为主背包武器槽 32。用户确认从原生 NPC 用 +15 永久武器兑换终极镇魂武器礼盒符合预期，隔离库记录原武器移除、兑换完成和一条 `10005172` 兑换邮件。邮件去重由独立自动演练覆盖。

**CurrentImplementation / 本服真实 TCP。** 首次 [选角入场](game/client-to-server/0x0004.md) 按账号期次寄发自选武器礼盒 `10005151`，由收件角色走 [邮件领取](game/client-to-server/0x005F.md) 与 [自选开盒](game/client-to-server/0x00A0.md)。开盒事务登记武器 UID，重登不会补寄。见 [首次进游戏发放武器礼盒](../Document/tasks/a21-activity-542/README.md#首次进游戏发放武器礼盒)。

## 勇士与魔豆（#534）

2026-12-05 实机菜单提示材料不足后，复核 [NOTI 0x006C](game/server-to-client/NOTI-0x006C.md#勇士与魔豆-extra-行534) 的 extra 数据流并纠正药剂和副本顺序。豆藤菜单已实机确认，配套新版 PVF 的背包使用走 [CMD 0x0204 动作 0x83](game/client-to-server/0x0204.md#魔豆藤叶合成动作-0x83)，待实机复测。

`ClientStatic` / `ContentStatic` / `CurrentImplementation`。活动 2334 以 [NOTI 0x006C extra 行](game/server-to-client/NOTI-0x006C.md#勇士与魔豆-extra-行534) 配置 DGN4122 和咻咻药剂，使用 [CMD 0x0019](game/client-to-server/0x0019.md#勇士与魔豆材料合成534) 合药、[CMD 0x04C5](game/client-to-server/0x04C5.md#a21-魔豆藤培育534) 培育、[NOTI 0x049D](game/server-to-client/NOTI-0x049D.md#a21-魔豆藤阶段534) 同步阶段，成熟后走现有选图和副本流程。奖励由本地规则和 PVF 商店承接。A21 背包右键魔豆藤叶实收 [CMD 0x0204 动作 0x83](game/client-to-server/0x0204.md#魔豆藤叶合成动作-0x83)，接入同一配方，成功显示待实机复验。见 [首版规则及实机步骤](../Document/tasks/a21-activity-534/README.md)。
## 原生网吧在线点数（#503，静态取证）
## 原生网吧在线点数（#503，候选实机待验）

| 消息族 | Type | 候选接线 | 记录 |
|---|---|---|---|
| `0x01` | `0x0279` | 活动 228 状态查询及已配置日内／周期档领奖 | [CMD 0x0279](game/client-to-server/0x0279.md) |
| `0x00` NOTI | `0x0232` | 活动 228 累计、状态及档位掩码 | [NOTI 0x0232](game/server-to-client/NOTI-0x0232.md) |

现行 PVF 只列四个周期档，候选拒绝第五个周期请求。`ClientStatic`、`ContentStatic`、`CurrentImplementation` 与隔离回归。JP A21 正常入口、资格及实际窗口显示仍待实机。[玩法规则与验收步骤](../Document/tasks/a21-activity-503/README.md)

## 完整人物刷新与换房状态（#285，单人普通副本有限验收）

[NOTI0002](game/server-to-client/NOTI-0x0002.md#完整刷新中的实时-userstate285) 的实时身份投影覆盖当前视图与重试快照；[CMD002D](game/client-to-server/0x002D.md#完整刷新与本地换房前置条件285) 保留本地状态0提前返回的静态结论。普通/幻影/Boss参与模式编码、资料不变与重试内外状态有自动化回归；#212 训练已有有限实机证据，不能替代 #285 dungeon93、本次训练及多人验收。#285 现场只有日志与只读运行时证据，无覆盖瞬间的完整双向录包。见[验收入口](../Document/tasks/285-runtime-userstate/acceptance.md)。

本轮 dungeon86/Cycle/quest15259 中换装后状态1及连续002D/START_MAP已录得，用户确认换房成功；回城后刷新为0。后续dungeon93/Cycle/quest14834与dungeon86/Cycle/quest15253的重进换装及换房也有原始帧和用户确认，记为这些路径有限 ClientVerified；本轮job1训练穿护肩后的状态1、后续换房与同连接重新选角直接入城也已取得证据；完整客户端新连接重登亦已确认直接入城，用户认可本轮验收通过；旧quest14836/原武器组合和多人不自动算通过。[本轮证据](../Document/tasks/285-runtime-userstate/实机记录-20261107.md)。

### 抽签、转盘与福引（#94，棋盘候选待 A21 实机）

**ClientStatic / CurrentImplementation（本地候选）**。托管活动 129 开放后，通过 [`0x0254`](game/client-to-server/0x0254.md) 投影账号棋盘，[`0x0255`](game/client-to-server/0x0255.md) 翻格并结算角色邮件，[`0x0256`](game/client-to-server/0x0256.md) 刷新棋盘和次数。**ClientStatic** 另证幸运签用 [`CMD 0x002C`](game/client-to-server/0x002C.md#幸运签窗口上行94) 和 [`NOTI 0x0435`](game/server-to-client/NOTI-0x0435.md#a21-幸运签结果94)，公会地下城转盘走 [`CMD 0x04CB`](game/client-to-server/0x04CB.md#a21-公会地下城转盘94)。[三方证据、规则与实机步骤](../Document/tasks/a21-activity-94/README.md)
