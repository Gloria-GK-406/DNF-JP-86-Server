# NOTI `0x01D8` `RACING_DUNGEON_GOAL_IN_PLAYER`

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
| Type | `0x01D8` | 同上 |
| 名称 | `RACING_DUNGEON_GOAL_IN_PLAYER` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局已闭合（含计数重复组）** — 存在按计数重复的字段组，长度为 `固定部分 + n×组宽`。

原因：字段组按运行时计数重复，重复次数需由样本或计数字段确定。

```text
BodyLength = 1 + n×7
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 2]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| &nbsp;&nbsp;↳&nbsp;2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| &nbsp;&nbsp;↳&nbsp;3 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D47E80` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 抵达记录读取

**ClientStatic / Confirmed**。20260922 A21 RVA dump 中，`0x00D47E80–0x00D47EDD` 读取 `u8` 次数与 `n × (u16, u8, u32)`，每项存于栈上。循环体未把记录发布到对象或 UI，返回时没有后续分派。可以确认消费宽度，字段业务含义和可见同步效果仍为 **Unknown**。最终结果的 [NOTI `0x01D9`](NOTI-0x01D9.md) 有独立尾部调用。
