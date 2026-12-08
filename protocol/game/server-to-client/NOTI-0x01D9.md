# NOTI `0x01D9` `RACING_DUNGEON_PLAY_RESULT`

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
| Type | `0x01D9` | 同上 |
| 名称 | `RACING_DUNGEON_PLAY_RESULT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1 + n×7   ← 下界，不是总长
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
| handler 入口 | `0x00D47EE0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 结算记录读取

**ClientStatic / Confirmed**。20260922 A21 RVA dump 中，`0x00D47EE0–0x00D47F56` 读取 `u8` 次数与 `n × (u16, u8, u32)`。循环中间一字节为 `0xFF` 时改写栈上局部值为 `4`。随后调用 `0x00CCBF20`，并带常量 `0x0BEF` 调用 `0x00A75B80`，这段尾部未再读正文，也未传入记录。此回调的静态消费量为 `1 + 7n`。记录字段、尾部调用的可见效果及与发奖的线序仍待原生会话验证。同号 [C→S CMD](../client-to-server/0x01D9.md) 属聊天表情配置。
