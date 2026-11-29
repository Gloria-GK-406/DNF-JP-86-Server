# NOTI `0x020A` `UPGRADE_ROOM_LIST_INFO`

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
| Type | `0x020A` | 同上 |
| 名称 | `UPGRADE_ROOM_LIST_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 18   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x18]` |
| 2 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| 4 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x24]` |
| 6 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xe]` |
| 7 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xd]` |
| 8 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x20]` |
| 10 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |
| 12 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xf]` |
| 13 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x2c]` |
| 17 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00E32A20` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x020A）

**ClientStatic / Confirmed**。A21 NOTI 注册 RVA `0x00E32E47–0x00E32E58` 绑定 `0x00E32A20`。正文 `2 + 16 × count`，首 `u16` 是数量，每项依次是 `u16 房间 ID、u16 房主 UID、u8 城镇、u8 区域、各 2B 的 X/Y、u8 状态、i32 装备模板、u8 强化等级`。A21 零扩展坐标。

**ClientStatic / Confirmed**。RVA `0x00E32A5C–0x00E32A60` 在空表返回，`0x00E32AC3` 查不到房主时跳过该项。`0x00E32B78 → 0x0100D190 → 0x00A1B2C0` 按房间 ID 唯一插入，重复键保留已有记录。入表前设置地图气泡，同城镇和区域时经 `0x013834A0` 定位。气泡读取房间的状态、模板和强化等级。完整预览见 [NOTI `0x0207` 的关联链](NOTI-0x0207.md)。

**ServerS4A21 / CurrentImplementation**。参照端 `Reconcile` 向新满足条件的会话发同监听端口、同区有效房间，无房时跳过，已结算房间另补 [`0x0201`](NOTI-0x0201.md)。建房和关房分别走 `0x020D/0x020E`。本地已获取的主线 `2c83ccebc` 有普通强化，未见直播接线。同号[决斗取消 CMD](../client-to-server/0x020A.md) 独立。
