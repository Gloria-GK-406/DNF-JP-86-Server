# #522 A21 老虎机活动取证与验收

#547 第 31 项。远端 `main` 与任务起点均为 `6352d39b21a419f3f3a3a1788d1590beac0ec2b0`。#522 开放，取证时无评论、阻塞依赖或关闭 PR，活动名、协议名和编号均未检出对应的独立实现分支或 PR。 [Issue #522](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/522)

A21 可以确认这套窗口的启动和执行协议。两份 PVF 都有国服袖珍罐入口和两代奖池。当前证据缺少日服 A21 的活动入口与奖池绑定、服务端扣次和结算样本。此轮交付协议取证和复测路径，生产接线待绑定与结算规则明确。

## 玩家流程和证据边界

| 环节 | 已确认或待查 |
| --- | --- |
| 活动入口 | **ClientStatic / Confirmed**。客户端事件表键 `184 (0xB8)` 存在时才发送启动。两份 PVF 的 NPC `20188` 都声明可见活动 `184`、角色动作 `[slot machine event chn] 1048` 和商店 `1232`。两档案各扫描 46 个 `town/*.twn` 归档文件中的数值项，均未检出 `20188`。两份 `event/ingameeventlist.etc` 都仅列停用的 `411`。这些扫描覆盖本地内容，日服会话的活动下行及 NPC 实际出现仍为 **Unknown**。 |
| 参与资格与补次 | **ContentStatic / Confirmed**。普通文件名版本标注最低等级 1，平日／周末补充 3／5，条件奖表按阈值 2、4 至 24 各设 1。地区变体标注最低等级 1，补充 1，条件奖表按阈值 4、8 至 40 各设 1。条件奖表左列的服务端计数、刷新时点、账号／角色作用域和日服启用配置为 **Unknown**。 |
| 开始、转动和结果 | **ClientStatic / Confirmed**。启动与执行均构造空正文请求，各有成功／拒绝分支。启动成功让窗口进入活动状态。执行成功带计数值、可迭代记录和转动结果数组，窗口另有列表请求。具体字段和地址见 [启动](../../../protocol/game/client-to-server/0x02A9.md#a21-活动门控与启动回执)、[执行](../../../protocol/game/client-to-server/0x02AA.md#a21-转动请求与结果载荷) 和 [列表](../../../protocol/game/client-to-server/0x02CD.md#a21-奖品列表调用)。 |
| 发奖和恢复 | **ClientStatic / Confirmed**。状态快照和追加提示各有自己的 NOTI，后者只对 `1` 触发提示及标记。普通配置另有保底和附加奖励声明。哪个阶段实际扣次、结果与奖品／Buff 的绑定、即时进包或邮件、满包和断线重进后是否延续当前轮均为 **Unknown**。 [状态](../../../protocol/game/server-to-client/NOTI-0x03F6.md#a21-活动状态投影) · [追加提示](../../../protocol/game/server-to-client/NOTI-0x03F7.md#a21-追加机会提示) |
| 现有实机 | **WireCaptured / ClientVerified**。在仓内对应协议样本、ClientHack 静态记录和共享 `ClientEvidence/traces` 文本索引以活动名及相关方向/type 检索，未定位到可归因于该原生流程的双向帧或实机记录。S2C 需同时保存族与 type，婚礼 CMD `0x03F6`、组队重入 NOTI `0x02A9/0x02AA` 使用相同数字。 |

## 地区与版本对照

- **A21 ClientStatic / ContentStatic**。dev `content:0.3.3-dev.1` 的 PVF 哈希前缀 `a97132dd`，上游参照客户端的 PVF 哈希前缀 `8fa275a3`。两份档案中下列两份 EVT 和 NPC 20188 的解码内容逐项相同，均含 `ui/event/slotmachine/slotmachine.xui` 与 `slotmachineeventwindow.xui`。日文 DSTR `42437/42438` 为数字占位，中文 DSTR 对应额外拼图机会和未完成解密提示。取证使用的 A21 二进制见 [启动协议页](../../../protocol/game/client-to-server/0x02A9.md#a21-活动门控与启动回执)。
  - `event/slotmachineevent.evt` 的六个图案映射到 `490002891–490002896`，物品说明为各色国服好运袖珍罐。附加奖励行是 `24 490002890 5 1444 1445`，其中 `490002890` 在物品表中为袖珍罐硬币。保底记录为 `1500 × 1`，该 ID 未在两份 `stackable/stackable.lst` 中解析到用途。商店 `1232` 位于 `itemshop/itemshop.lst`，货单绑定 NPC `20188`，商品 `490002882` 的 `[need material]` 声明 25 枚 `490002890`。
  - `event/chn_event/chn_slotmachineevent.evt` 的六个图案映射到 `10003902–10003907`，由 `event/chn_event_20140805_nobot/` 下的礼盒条目承接。其保底配置为 `1000 × 1`，该模板可在消耗品目录解析为野草莓。两份 EVT 的图案出率、补次表、动画计时与奖品不同。仍需确认 A21 服务端启用哪份内容和具体抽取算法。
- **日服历史参照**。2014 年丹金 VIP 活动以疲劳换球，耗球转单轴，三轴组合推进每日进度。2014 年强化券老虎机在赛丽亚房间使用金／银币，按三个数字之和邮寄强化券。2015 年 GW 活动则是赛丽亚房间的 4×4 盘面、重抽或锁定、阶段完成奖。三套规则都有各自活动期，当前资料缺少它们与 `0xB8` 及该组协议的绑定。 [丹金 VIP](https://jp.nexon.com/news/130877) · [强化券老虎机](https://jp.nexon.com/news/130911?device=pc) · [GW 活动](https://jp.nexon.com/news/131423?category=4&page=1)
- **70Reference**。对 `Research/1995chen-dnf@504b4a37` 的 70 补丁版 `df_game_r`（SHA-256 前缀 `cf45f4e8`）和容器模板版（`dd0ae672`），分别扫描 ELF 的 `.strtab`、`.rodata`、`.dynstr`，按 `slot[_ /-]?machine|blue[_ /-]?horse|allstar` 检索均无命中。检索受符号和字符串命名限制，未获得能支撑 A21 资格和结算的旧代实现。
- **上游参照**。ServerS4A21 `5ea893b6056426d3e0167963d229a2a7efb7376c` 的 `PacketTypes{,A21}.cs` 有这五个枚举。检索 Server 源码、数字协议号与注册点，未发现对应业务。第三方 v3.3 反编译同样仅命中枚举。旧单体 86JP `25e6f0af6` 使用老虎机 NOTI 枚举 `0x038C/0x038D`，对应 CMD 枚举仍在，未见老虎机处理接线。上游 `EVENT_SLOT_MACHINE_DATA (0x0422)` 仅有枚举，在本仓 A21 NOTI 普查中没有同号入口证据。
- **CurrentImplementation**。主线 #553 有 [托管活动框架](../../ManagedEvents.md)，包括活动声明、期次、活动列表和刷新投影。本仓还有 NPC 材料兑换、消耗品开包以及 `ItemDeliveryDomainService` 发物能力。未找到老虎机声明、原生窗口起转、专用扣次、结算、状态恢复或这五个身份的服务端接线。相邻 [#516](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/516) 的本地交付 `ba73c8138` 记录拼块 `229 / 0x02EE` 和翻牌 `2200 / 0x0436`，本项无需集成这个分支。蓝马在 A21 有独立 CMD `0x040C/0x040D`。强化券老虎机在 ServerS4A21 有独立枚举，其 A21 绑定待证。

## 实施条件与接手步骤

1. 取得一套启用该玩法的日服 A21 时点资料或原生会话样本。同一会话记录客户端和 PVF 版本、活动列表 `NOTI 0x006C` 中 `184` 的条目详情、NPC／活动图标实际来源及窗口奖品。用用户安排的隔离测试服和 ClientStore trace 客户端核对首次选角、赛丽亚房间和活动图标。若只有档案资源，先补齐启用期次和脚本绑定，再进入结算验证。
2. 按顺序捕获首次打开、关窗重开和启动成功／零次拒绝。比较 `0x03F6`、`0x02A9` 及 UI 的三个状态量。实际取得额外一次机会时比对 `0x03F7` 之前和之后的剩余次数，换同账号角色及跨日复核，记录其归属和重置时间。
3. 记录一次点击停止、一次自动停止，再比较一次成功组合及一次未命中。保留 `0x02AA`、可能跟随的 `0x02CD` 及物品／Buff／邮件帧，记录变化前后次数、背包、邮箱和可见结果。奖品列表中换奖项时同时保留两次 `0x02CD`，以区分它的字段和后续帧。
4. 在启动未执行、执行成功后未处理邮件两处分别重登，验证进度恢复和重复执行。补零次数、未启动、期次结束、满包和重复领奖样本。每次只改变一项，保留收发方向、族、type、正文和动作时间。
5. 日服规则与线序能闭合时，复用托管期次与事件投影。专用领域保存次数和轮次，执行器事务同时推进轮次、扣次及发放并登记投影。根据观察到的投递模式接入物品发放，持久化键覆盖查到的账号／角色归属与重试语义。隔离自动回归先覆盖正常两步、重复执行、奖励投递失败和重登，再按以上顺序实机。

## 复查

用 `Tool/PvfProbe` 在两份只读档案分别执行 `files slotmachine`、`dump event/slotmachineevent.evt`、`dump event/chn_event/chn_slotmachineevent.evt`、`lst npc/npc.lst 20188`、`lst itemshop/itemshop.lst 1232`。使用协议页所列 b1 镜像和 VA 复核构包、读序、状态写入及列表调用。

`PvfProbe` 构建零警告、零错误。以 dev PVF 运行 `Dfo.Server.Application.Tests` 的 `EventInformationIdentityTests` 和 `NpcShopPurchaseTests`，36 项通过，覆盖现有活动身份和商店规则。五份协议机器区均与基线一致，变更链接检查通过。全仓协议对账在改动前后均报 833 项，其中包括既有的入站 `ClientMessageType` 类型解析失败。老虎机业务仍待实机取证。
