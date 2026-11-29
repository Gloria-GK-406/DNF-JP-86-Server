# NOTI `0x020D` `CREATE_UPGRADE_ROOM_INFO`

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
| Type | `0x020D` | 同上 |
| 名称 | `CREATE_UPGRADE_ROOM_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 10   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| 2 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x20]` |
| 4 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xe]` |
| 5 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xd]` |
| 6 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |
| 8 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x18]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00E32210` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x020D）

**ClientStatic / Confirmed**。A21 NOTI 注册 RVA `0x00E32D78–0x00E32D89` 绑定 `0x00E32210`。`0x00E3223B–0x00E3226C` 读固定 10B，依次为 `u16 房间 ID、u16 房主 UID、u8 城镇、u8 区域、各 2B 的 X/Y`。A21 零扩展坐标。

**ClientStatic / Confirmed**。`0x00E32275` 查房主，找不到时在 `0x00E32323` 提示后返回。有角色但没有场景对象仍建缓存。有场景对象时登记房号和气泡，同城同区则由 `0x013834A0` 定位。`0x00E3230D → 0x0100D190 → 0x00A1B2C0` 按房号唯一插入，重复保留旧项。[`0x020A`](NOTI-0x020A.md) 用同形的地址及额外选装摘要补发现，[`0x0200`](NOTI-0x0200.md) 同步已入房详情。

**ServerS4A21 / CurrentImplementation**。参照端新建房先回房主 [`0x0241`](../client-to-server/0x0241.md)，然后向同监听端口、同城同区合格会话广播，再给房主详情。已有自有房时仅回执和补详情。本地已获取的主线 `2c83ccebc` 未见直播房接线，现行日服开房、同区发现及异区隔离待原生实帧。
