# NOTI `0x01C6` `BINGO_MARK`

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
| Type | `0x01C6` | 同上 |
| 名称 | `BINGO_MARK` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 未知   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x119]` |
| 1 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x120]` |
| 5 | ? | `bytes` | unknown | — | 接收指令，取自 `[ebp - 0x108]` |
| ? | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp + edx - 0x108]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00DD4280` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

本协议尚无实机双向样本。证据规则见 [evidence.md](../../evidence.md)。
## A21 标记刷新

**ClientStatic / Confirmed。** A21 RVA `0x00DD4280–0x00DD4400` 依序读 `u8, u32 n, bytes[n], u32`。通过 [快照同一转换函数](NOTI-0x01C5.md#a21-棋盘快照) 将标记串重新写入 `+0xA0/+0xA8`，属于按标记串刷新状态。尾字段是否等于 `1` 改变 `+0xB8/+0xBC`。首字节交窗口 `0xD8` 回调，窗口不存在时尝试打开。首字节的业务编号、允许的实际串长度和尾字段枚举待采集。 [取证与版本](../../../Document/tasks/a21-activity-96/README.md)
