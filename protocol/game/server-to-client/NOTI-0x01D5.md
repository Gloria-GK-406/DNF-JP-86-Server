# NOTI `0x01D5` `REWARD_ITEMS`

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
| Type | `0x01D5` | 同上 |
| 名称 | `REWARD_ITEMS` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1 + n×8   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xcd]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xd4]` |
| &nbsp;&nbsp;↳&nbsp;4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xdc]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D5CDC0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01D5）

**ClientStatic / Confirmed**。NOTI 注册 RVA `0x00D5FD2B` 绑定 `0x00D5CDC0`。`0x00D5CDF7` 读 `u8 count`，`0x00D5CE67/73` 逐行读 `u32 itemId + u32 itemValue`，该入口共消费 `1 + 8 × count` 字节。`0x00D5CE8C/9F` 构造临时道具，`0x00D5CEC2 → 0x0206D450 → 0x0206CCA0` 写窗口 `0xF3` 展示条目，`0x00D5CED4` 释放临时对象。该链无背包槽更新。对普通堆叠物品，第二值作数量使用（High），其他类型保留 `itemValue`。

**ClientStatic / Confirmed**。同号[圣诞培养 CMD](../client-to-server/0x01D5.md) 回执自行读带槽位的奖励记录，`0x0101D908/941` 更新现有槽位对象，奖励分支 `0x0101D80E/813` 打开同一窗口。[开包 CMD `0x00A0`](../client-to-server/0x00A0.md) 也在 `0x00D3A911` 开该窗口。共享展示的发送关系仍为 **Unknown**。

**CurrentImplementation / High**。本地已获取的主线 `5fdebb56d` 未见本通知。开包由同号应答展示，普通任务入包由现有资产同步覆盖。仍需原服样本限定此独立通知的触发、收件者及是否伴随背包更新。
