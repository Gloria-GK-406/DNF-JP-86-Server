# NOTI `0x00FB` `ITEM_LOCK_LIST`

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
| Type | `0x00FB` | 同上 |
| 名称 | `ITEM_LOCK_LIST` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 2 + n×8   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | 锁定条目数 count，u16；上游按条目数量写出，后续为等量重复组 | Confirmed | 上游 Network/Builders/Inventory/EquipmentItemLockBuilder.cs:59 BuildLockList 首个 WriteUInt16 写 entries.Count，取自 `[ebp - 0x10]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 1 | `u8` | 该条目所在背包列表类型 ListType，按 InventoryListType 解释 | Confirmed | 上游 Network/Builders/Inventory/EquipmentItemLockBuilder.cs:64 WriteByte((byte)entry.ListType)，取自 `[ebp - 2]` |
| &nbsp;&nbsp;↳&nbsp;1 | 2 | `u16` | 该条目的装备槽位 SlotIndex，i16 | Confirmed | 上游 Network/Builders/Inventory/EquipmentItemLockBuilder.cs:65 WriteInt16(entry.SlotIndex)，取自 `[ebp - 0xc]` |
| &nbsp;&nbsp;↳&nbsp;3 | 1 | `u8` | 锁定状态 State，u8；上锁与取消解锁两条路径都写 1，写 2 时表示处于解锁倒计时 | Confirmed | 上游 Network/Builders/Inventory/EquipmentItemLockBuilder.cs:66 WriteByte(entry.State)，:67 以 State==2 决定是否追加倒计时；调用点 Network/Handlers/InventoryHandler.ItemLock.cs:54/139 传 state=1，:150-151 State==2 才带 RemainingSeconds，取自 `[ebp - 1]` |
| &nbsp;&nbsp;↳&nbsp;4 | 4 | `u32` | 解锁剩余秒数 RemainingSeconds，i32；上游仅在 State==2 时写出，故单条目实际为 4 字节或 8 字节变长 | Confirmed | 上游 Network/Builders/Inventory/EquipmentItemLockBuilder.cs:67-68 if (entry.State == 2) WriteInt32(entry.RemainingSeconds)，取自 `[ebp - 0x10]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D61450` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

## A21 取证与当前实现

**ClientStatic / Confirmed**　A21 handler `00D61450–00D614F4` 读 `count:u16`，每项为 `list:u8 slot:u16 state:u8`，仅 state=2 额外读 `remaining:u32`。读取位置 `00D6146D/86/8F/9A/D0`。每项按列表、槽位查物品，再写保护状态及可选倒计时。零条目不清空其他已存在对象的锁状态。

**WireCaptured**　A21 进角色空表 2 字节已有样本。见 [进入世界字节对照](../../patterns/data/traces/a21-entry-batch-diff-20260825.md)。

**WireCaptured / ClientVerified**　2026-11-30 隔离实测，重进同一角色时完整库存之后收到 `02 00 00 14 00 02 7F F2 03 00 00 17 00 01`。主背包槽 20 为 state 2、剩余 258687 秒，槽 23 为 state 1。两槽重新显示锁图标，槽 20 恢复倒计时。在此前的会话中，客户端两槽状态都曾清零，服务端实例锁持续有效。

**WireCaptured / ClientVerified（修复版取消交易）**　关闭交易后按 `0010 → 000D → 00FB` 到达。两槽物品对象重建后分别恢复 state 2 和 state 1。用户确认两个锁图标仍显示。

**CurrentImplementation**　选角、整理和仓库刷新复用锁列表编码。交易关闭重发主背包 `000D` 后，重放对应主背包的锁定与待解锁状态。角色部分来自当前物品 UID 的锁标记、在位坐标及绝对截止。仅 state 2 带四字节秒数，包括 0。整个装备解锁的单槽解除结果用 [00FC](NOTI-0x00FC.md)。

**Unknown**　移槽、倒计时到期及成交分支仍待实机取证。见 [#412 实测](../../../Document/tasks/a21-issue-412/Verification.md#2026-11-30-隔离环境实测)。
