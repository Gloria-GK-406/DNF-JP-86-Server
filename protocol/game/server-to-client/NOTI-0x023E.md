# NOTI `0x023E` `CREATABLE_HARDCORE_CHARAC`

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
| Type | `0x023E` | 同上 |
| 名称 | `CREATABLE_HARDCORE_CHARAC` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D68C10` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x023E）

**ClientStatic / Confirmed**。A21 RVA `0x00D68C1D` 读一个 `u8`，`0x00D68C41–0x00D68C64` 将零/非零归一化并存状态对象 `+0x3C0`。入口 `0x00D2BB5E` 调 `0x015DD0C0`，读同一字段。零值打开 `0x209` 显示 DSTR `0x580D`，非零打开 `0x263` 显示 `0x580E` 确认，回调 `0x015DAF90` 发送 [`CMD 0x0287 REBIRTH_HARDCORE_CHARAC`](../client-to-server/0x0287.md)。

**CurrentImplementation / Unknown**。本地已获取的主线 `2c83ccebc` 未见本号下发及重生接线。普通建角走 [CMD `0x0005`](../client-to-server/0x0005.md)。首次硬核建角是否也消费该状态、现行模式启用和资格来源仍待证。
