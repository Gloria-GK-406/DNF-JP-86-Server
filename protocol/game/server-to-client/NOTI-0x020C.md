# NOTI `0x020C` `LEAVE_SPECTATOR_USER_INFO`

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
| Type | `0x020C` | 同上 |
| 名称 | `LEAVE_SPECTATOR_USER_INFO` | upstream NotiPacketType |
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
| handler 入口 | `0x00E30E70` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x020C）

**ClientStatic / Confirmed**。A21 NOTI 注册 RVA `0x00E32E19–0x00E32E2A` 指向 `0x00E30E70`。`0x00E30E78` 只读 `u16` 离场者 UID。`0x00E30E8C → 0x00E330A0` 按管理器 `+0x2C` 查当前房，遍历房记录 `+4` 的观众向量，`0x00E331A2` 删除首个匹配项。该向量亦由 [加入 `0x020B`](NOTI-0x020B.md) 更新。

**ClientStatic / Confirmed**。本地玩家存在且 UID 匹配时，`0x00E30EAF/0x00E30EB8` 清管理器状态位和当前房键。未见本 NOTI 调用窗口或删除房间缓存。主动离场 [CMD `0x0244`](../client-to-server/0x0244.md) 的成功处理 `0x00E30DF0` 另清同两字段并针对窗口 `0x1F` 调用 `0x01F04790`。[CMD `0x0244` 后续复核](../client-to-server/0x0244.md#a21-静态复核c2s-cmd-0x0244) 确认该调用将窗口加入关闭队列。

**ServerS4A21 / CurrentImplementation**。参照端主动退场先回 CMD，再给房主和留房观众发离场 UID，离场者仍为当前会话时也收本人 UID。房主移除时先向观众逐个发其自身 UID，再向同区发送房间销毁 `0x020E`。本地已获取的主线 `2c83ccebc` 未见直播房接线。日服启用和原生退场时序待证。同号[频道迁移 CMD](../client-to-server/0x020C.md) 独立。
