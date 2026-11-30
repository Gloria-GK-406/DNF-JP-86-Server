# NOTI `0x001B` `ENTER_SELECT_DUNGEON`

## A21 普通选图的地图开放

**ClientStatic / Confirmed**：普通选图沿 RVA `0x02339D06..0x02339D21` 读取当前
WDM 并调用列表构建器 `0x0231D490`。WDM 条目谓词 `0x00A64AC0` 对任务操作数
`-1` 放行。随后 `0x0231D735..0x0231D748` 调用 `0x00A62D90` 检查地下城定义的任务集合，
在 T01 路线下会跳过关联主线任务均未出现在当前或完成集合的地图。A21 转储 SHA-256
`6BD2746DA3858E6F29B3E2D386AF4938056269BAD6C9FFF9455E133E7D953507`。
运行时只读样本在漂流洞穴观察到相关任务集合和候选筛选，单人实机完成蜘蛛王国任务链后出现普通／冒险。
见 [选图任务门](../../../Document/outputs/issue-101/client/ordinary-dungeon-filter-evidence.md) 与
[单人转普通实机](../../../Document/outputs/issue-101/live/t04-spider-cleared-state1.md)。

**CurrentImplementation / #102**：选图沿用角色任务、等级及逐账号难度投影；上述 DGN 主线关联对应的
普通准入检查发生在 [CMD 0010](../client-to-server/0x0010.md)。`001B` 不新增权限字段。
双人各自的选图显示与 WDM 其它任务条件的消费边界仍待后续取证。

## A21 深渊关注度初始投影

**ClientStatic / Confirmed。** b1 `VA 0x01190202` 从正文 offset 0 读取 `u32`，写入与 [NOTI 0x00CF](NOTI-0x00CF.md#a21-队伍深渊关注度) 相同的关注度标量 `VA 0x03A5CEC0`。`0x011902A7–0x0119034A` 还原当前队伍人数后，人数 ≤1 时以 0 覆盖该值。`VA 0x01190358` 从 offset 4 读取下一 `u32`，写入 [古代之门关注度](NOTI-0x02FC.md) 的保护标量 `VA 0x03A5CEC8`。深渊的人数覆盖发生在读取第二个标量前。随后两个 `u8` 计数分别控制 `u16` 数组，两个数组的业务语义待验证。镜像与指令依据见 [NOTI 0x00CF](NOTI-0x00CF.md#a21-队伍深渊关注度) 和 [A21 地图通知前缀](../../../Document/abyss-research-20261007/client.md#地图通知真实前缀)。

**CurrentImplementation。** 首字段写本次选图队伍的深渊关注度整数部分，虚拟队伍写 0。第二字段写 0。真实服的非零深渊与古代之门关注度，以及相应独立推送 `0x00CF` 与 `0x02FC` 的先后，仍待成对抓包。[当前编码器](../../../Server/src/Dfo.Server.Protocol/Game/DungeonSelection/DungeonSelectionSlice.cs)

<!-- rks:machine:begin -->

> **本区由静态分析自动生成，重新运行会整体覆盖；请勿手工编辑。**
> 需要修正字段含义时改 `patterns/data/meanings/*.tsv`，需要修正布局请改提取器。
> 本区之外的一切内容属于人工区，重新生成不会触碰。

## 身份

| 项 | 值 | 来源 |
|---|---|---|
| Endpoint | Game | 帧协议基线 |
| Direction | Server → Client | 接收注册表普查 |
| Command 族 | `0x00`（NOTI） | 客户端两张注册表的分表证据 |
| Type | `0x001B` | 同上 |
| 名称 | `ENTER_SELECT_DUNGEON` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 4   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | 上游恒写常量 1，无任何参数参与 | Confirmed | 上游 Network/Builders/Dungeon/EnterSelectDungeonStateBuilder.cs:42 BuildEnterSelectDungeon 第一个 WriteInt32(0x01)；调用点 Network/Handlers/Dungeon/DungeonEntryHandler.cs:129-134，取自 `[ebp - 0x480]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D90190` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- rks:a12:begin -->

> **本区结论得出于 A12 客户端**（SHA-256 `F78F0AEA…`），**A21 上尚未复核**。
> 按迁移规则，本协议在 A21 上重做完成后整区删除；在那之前它是脚手架，不是 A21 的记录。
> 迁移状态见[协议清单](../../catalog.md#a12-内容的退场)。

## 证据与样本

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

进图选择界面自身的状态。转录自参照实现的
`EnterSelectDungeonStateBuilder.BuildEnterSelectDungeon`，单人 19 字节：

```text
i32 1
u16 0
u8  count = 1
  per user: u16 userId, u8 0
i32 0
u16 towerOfDespairFloor    ← 单人时位于 body 偏移 14
3 个零字节
```

参照实现在注释里明确说明"单人时客户端从 body 偏移 14 读这个 u16，每多一名队员后移 3 字节"。
我们只产出单人形状。绝望之塔层数暂固定为 1。

## 服务端实现映射

同 [`DungeonSelectionSlice.cs`](../../../Server/src/Dfo.Server.Protocol/Game/DungeonSelection/DungeonSelectionSlice.cs)。

## 待实机补全

- [ ] 开头 `i32 1` 与 `u16 0` 的含义
- [ ] 绝望之塔层数的真实来源（参照实现有 `TowerOfDespairProgress`）
- [ ] 多人形状

## 逆向工作日志

**2026-08-17**：随进入世界流程打通而记录。机制背景见[进入世界](../../patterns/world-entry.md)。

> **本条尚无任何客户端侧证据，不要按"已确认"读。** 布局全部转录自参照实现的 builder；
> 同批的 [`0x0017`](NOTI-0x0017.md) / [`0x0003`](NOTI-0x0003.md) / [`0x001A`](NOTI-0x001A.md)
> 都出现在运行时读取跟踪里（客户端确实读了它们），**本条没有**——这与
> [进入世界](../../patterns/world-entry.md)记载的"`0x000F` 那条路径至今没被实机执行过"
> 一致：那三条另有别的投递路径，而只在 `ENTER_SELECT_DUNGEON` 上出现的本条一次也没发出去。
> 因此"首次发出/确认"这个说法在本条上不成立。

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->

<!-- rks:a12:end -->

## A21

**2026-08-26。** 上面的机器区由 **A12** 客户端（SHA-256 `F78F0AEA…`）的静态普查生成。
本节记录 **A21** 客户端（SHA-256 `1F8244D3…`）上不同的部分。判据是 A21 参照会话的字节
（[原始字节](../../patterns/data/traces/a21-reference-entry-bytes-20260825.md)）与本仓的线级重放
（[副本段对照](../../patterns/data/traces/a21-dungeon-wire-20260826.md)），以及产出那份参照的
服务端自己的构包器。

**37 字节，不是 19。**

本仓此前那 19 字节来自旧客户端的构包器，与 A21 的形状**在任何偏移上都对不齐**。
A21 的顺序是：两个零 `i32`、地狱任务封禁槽位数、一个零字节、用户数，随后每个用户
`{u16 userId, u8 0}`，再是一个零 `i32`、绝望塔当前层数 `u16`、一个零 `u16`、一个零 `i32`、
两个零字节、两个零 `i32`、最后一个零字节。

一个用户的参照样本正好 37 字节，**非零位只有三处：10、11、18**——用户数、用户 id 的低字节、第一层。
参照会话的这一帧非零位恰好也是 10、11、18，其余全零。

**发送时机也变了。** 本仓此前在 `ENTER_SELECT_DUNGEON` 的回包里发它；参照是在
`SELECT_DUNGEON` 的回包里发，紧跟在第二个 CMD `0x000F` 接受字节之后。

**2026-10-11 更正（ClientStatic，High）：** A21 仍有绝望塔层数字段，单人 body offset 18 的 `u16`，每增加一个用户偏移增加 3。handler RVA `0xD90190` 读到该字段后调用塔模块 setter RVA `0xA13E20`，clamp 到 1..100，存入对象 `+0x1CC`。此前把参照样本的 1 误当成常量，导致服务端进度推进而 UI 一直第一层。当前构包改为角色下一层，其他未知字段仍保持原值；只在选图流程发此包，不用于战斗中刷新次数。

复核 dump SHA-256：`aaae24216e0e260afa528445775e767d104f658fd68fdad21ec7bb601b9c8a3d`，客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`。本次修改后仍待 ClientVerified。

**2026-11-29 深渊队友任务提示（ClientStatic）**：固定转储 `6BD2746D…53507` 中，RVA `0x00D90470` 读取正文偏移 8 的计数，`0x00D90488` 循环读 `u16`。计数大于 0 且 `0x00D904B9` 的本地对象虚方法结果至少为 `0x31` 时，`0x00D904C0` 取本地化文本 `0x1537`，由 `0x00D904D4`、`0x00D904DB` 调显示。中、日文资源均说明存在未完成深渊任务的队员，深渊按钮无法激活。该提示只证实深渊专用语义；列表每项身份及普通地图前置提示仍需独立证据。
