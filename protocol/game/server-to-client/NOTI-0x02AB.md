# NOTI `0x02AB` `REJOINABLE_DUNGEON`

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
| Type | `0x02AB` | 同上 |
| 名称 | `REJOINABLE_DUNGEON` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 4   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x234]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00333E10` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

本协议尚无观察记录。取得样本后按 `<type>-<日期>-<序号>.hex` 存入同级 `samples/`，
并在此说明产生它的客户端动作。证据规则见 [evidence.md](../../evidence.md)。

## A21 允许重入

ClientStatic（Confirmed）。`0x00733E68` 读一个 `u32`，`0x00733F2B–0x00733F38` 将其交给 `0x019E8670` 查本地队伍表，与 [NOTI 0x02A8](NOTI-0x02A8.md) 首项使用同一查找函数。该字段是队伍号。后续 `0x00733F4E–0x00733F62` 从队伍取领队 UID 并调用 `0x019E7CA0(uid, 12)`。

ClientStatic（Confirmed）。通过原生组队和副本前置校验后，`0x019E807A–0x019E8098` 将入场状态置为 `PARTY_REQUEST`，`0x019E80CF–0x019E8144` 发 [Game CMD 0x000A](../client-to-server/0x000A.md) 子类型 12，写 `u16 leaderUid + u8 12 + u32 peerValue + u16 tail`。后两项的业务含义与该申请之后的入场响应为 Unknown。当前 JP86 未接入子类型 12。 [适用范围与分析镜像](../client-to-server/0x02E0.md#a21-重入确认的静态路径)
