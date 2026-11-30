# NOTI `0x020B` `UPGRADE_JOIN_SPECTATOR_USER_INFO`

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
| Type | `0x020B` | 同上 |
| 名称 | `UPGRADE_JOIN_SPECTATOR_USER_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 2   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00E32100` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x020B）

**ClientStatic / Confirmed**。A21 NOTI 注册 RVA `0x00E32E02–0x00E32E13` 指向 `0x00E32100`。`0x00E3210A` 只读一个 `u16` 观众 UID。本地玩家对象不存在、UID 为本人或当前房查找失败时跳过。`0x00E3212F–46` 使用管理器当前房键 `+0x2C`，`0x00E3214F → 0x017F01E0` 将 UID 追加到房记录 `+4` 向量，未按 UID 去重。

**ClientStatic / Confirmed**。窗口绘制经 `0x00E36BE4 → 0x00E36780` 读取窗口 `+0x2B0` 绑定房间的同一向量，`0x00E368B2–0x00E368B6` 按 UID 查玩家，`0x00E3696B–0x00E36977` 用向量长度格式化人数。重复项的实机显示待证。

**ServerS4A21 / CurrentImplementation**。参照端 `Join` 成功后先给新观众 [CMD `0x0243`](../client-to-server/0x0243.md) 回执，给房主和原有观众本通知，再向新观众发送 [房况 `0x0200`](NOTI-0x0200.md)。本地已获取的主线 `2c83ccebc` 未见直播房接线。日服启用及实际收件范围待证。同号[僵尸匹配退出 CMD](../client-to-server/0x020B.md) 独立。
