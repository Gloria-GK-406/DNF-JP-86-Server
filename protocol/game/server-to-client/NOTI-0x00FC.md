# NOTI `0x00FC` `ITEM_UNLOCK`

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
| Type | `0x00FC` | 同上 |
| 名称 | `ITEM_UNLOCK` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 3   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | 被解锁装备所在背包列表类型 ListType，按 InventoryListType 解释 | Confirmed | 上游 Network/Builders/Inventory/EquipmentItemLockBuilder.cs:51 BuildUnlockNotice WriteByte((byte)listType)；发出点 Network/Handlers/InventoryHandler.ItemLock.cs:94-95 以 NOTI 0x00FC 送出，取自 `[ebp - 8]` |
| 1 | 2 | `u16` | 被解锁的装备槽位 SlotIndex，i16 | Confirmed | 上游 Network/Builders/Inventory/EquipmentItemLockBuilder.cs:52 BuildUnlockNotice WriteInt16(slotIndex)，取自 `[ebp - 8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D61500` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

## A21 取证与当前实现

**ClientStatic / Confirmed**　`00D61500–00D61547` 只读 `list:u8 slot:u16`（`00D61517/20`），调 `01248BA0` 查物品，命中后 `00D6153F` 调 `00AE9160(0)` 清锁。完整 body 3 字节。记录以所用 A21 镜像为准，早期消费者表的不同地址和读宽度不适用。

**CurrentImplementation**　`EquipmentUnlockedNotice` 只在已提交的到期操作后发给当前且目标槽可见的会话。离线结算和选角恢复通过 [00FB](NOTI-0x00FB.md) 呈现当前状态。已撤销的旧截止和换件后的陈旧槽不会产生本通知。

**Unknown**　到期实帧和倒计时结束后的界面状态待 A21 验收。见 [#412 证据](../../../Document/tasks/a21-issue-412/Evidence.md)。
