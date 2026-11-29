# NOTI `0x02C4` `LIST_GUILD_SUPPORT_CHARAC`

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
| Type | `0x02C4` | 同上 |
| 名称 | `LIST_GUILD_SUPPORT_CHARAC` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 19 + n×13   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x11]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x11]` |
| 2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |
| 3 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| 4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |
| 8 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 9 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 10 | 1 | `u8` | unknown | — | 接收指令，取自 `[esi + 4]` |
| 11 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xf]` |
| 12 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x15]` |
| 13 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x16]` |
| 14 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x30]` |
| 16 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x12]` |
| 17 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |
| 18 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x13]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x2c]` |
| &nbsp;&nbsp;↳&nbsp;1 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x20]` |
| &nbsp;&nbsp;↳&nbsp;5 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x3c]` |
| &nbsp;&nbsp;↳&nbsp;9 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x2c]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x012154B0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

**WireCaptured · Confirmed（v3.3 隔离参照服）**。空名单 `01 00 00`，非空以 `01 00 count:u8` 开头，后接序号、名称、角色 ID、职业等级、技能、装备、剩余可租用次数。移除为 `01 02 characterId:u32`。样本装备数为 0，候选装备序列按 v3.3 对照实现，仍待实机对照。

**ClientStatic · Confirmed。** `0x012154B0` 开始顺读两个 `u8`。第二字节为 2 时跳到
`0x012158E3`，读一个 `u32` 后走单条记录处理分支。另一分支再读一个 `u8`（`0x01215522`），
用其控制条目迭代。采样需覆盖空／非空名单和移除单条记录，确认分支标记、条目布局和刷新时机。
