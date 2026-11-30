# NOTI `0x024D` `RAID_MESSAGE`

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
| Type | `0x024D` | 同上 |
| 名称 | `RAID_MESSAGE` | upstream NotiPacketType |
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
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x205]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D48180` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x024D）

**ClientStatic / Confirmed**。A21 RVA `0x00D5FE94` 注册 handler `0x00D48180`。`0x00D4819C` 读首个 `u8` 后未使用，`0x00D481AF → 0x0234FCB0 → 0x0234FC10` 读取长度前缀文本，正常非空为 1–255B。`0x00D481E8 → 0x01660850 → 0x016600C0` 按固定类别 10 投递聊天。该链不写团状态或团面板。同号[强化房选装 CMD](../client-to-server/0x024D.md) 独立。

**ContentStatic / CurrentImplementation**。dev 含安图恩两阶段与时限配置及战况 UI。本地已获取的主线 `2c83ccebc` 已接超时收尾，失败用 [NOTI `0x024C`](NOTI-0x024C.md)，未见本号公告。[既有验收记录](../../../Document/tasks/anton-raid/delivery/verification.md) 列原生失守后续为待验。

**Reference / High**。[第三方参照记录](../../../Document/tasks/anton-raid/research/01-upstream-recruitment.md#L447) 给出总时限失败的解散公告，ServerS4A21 未见同号发送。实际日服触发和受众需合法原生样本。
