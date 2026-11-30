# NOTI `0x00A2` `POWER_WAR_END_TIME`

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
| Type | `0x00A2` | 同上 |
| 名称 | `POWER_WAR_END_TIME` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 9   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 1 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| 5 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D46ED0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00A2）

**ClientStatic / Confirmed**。A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`，基址 `0x00400000`。

注册 RVA `0x00D5F891` 指向 `0x00D46ED0`。RVA `0x00D46EE7/0x00D46EF0/0x00D46EF9` 依序读 `u8 + u32 + u32`，共 9 字节。`0x00D46F06` 把两个 `u32` 按原序交给与 [`NOTI 0x009B`](NOTI-0x009B.md) 共用的计分 setter。`0x00D46F10` 将首字节传给直接返回的 `0x01E31720`。此 handler 未直接写倒计时或界面。

**70Reference / Confirmed，A21 总分语义 / High**。70 ELF SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7` 的 `Inter_NoticePowerWarEndTime::dispatch_sig`（VA `0x084D4D46`）按相同宽度构建并全服广播。双方比分解释见 `0x009B`，首字节历史语义待证。

**CurrentImplementation（`86259f8a9`）**。本服无此通知。需日服记录确认实际下发时点、双方比分与阵营画面的映射。
