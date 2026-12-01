# NOTI `0x01E8` `CHARACTER_ADD_BUFF`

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
| Type | `0x01E8` | 同上 |
| 名称 | `CHARACTER_ADD_BUFF` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 17   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | 其后 buff 记录的条数；上游恒写 1，且只跟一条 16 字节记录 | Hypothesis | 上游 Network/Builders/Dungeon/SpecialDungeonNotificationBuilder.cs:38 WriteByte(1)，:39-42 随后只写一条 buffId + 3 个 i32，取自 `[ebp - 0xd]` |
| 1 | 4 | `u32` | buff id（副本临时 buff 的编号） | Confirmed | 上游 SpecialDungeonNotificationBuilder.cs:39 WriteInt32(buffId)；唯一调用点 Network/Handlers/Dungeon/DungeonBuffNotificationSender.cs:28-32 传 addedBuffIds[i]，取自 `[ebp - 0x14]` |
| 5 | 4 | `u32` | builder 形参 field1；上游唯一调用点恒传 0，语义未知 | Confirmed | 上游 SpecialDungeonNotificationBuilder.cs:35,40 WriteInt32(field1)；唯一调用点 DungeonBuffNotificationSender.cs:28-32 三个 field 均传 0，取自 `[ebp - 0x18]` |
| 9 | 4 | `u32` | builder 形参 field2；上游唯一调用点恒传 0，语义未知 | Confirmed | 上游 SpecialDungeonNotificationBuilder.cs:35,41 WriteInt32(field2)；唯一调用点 DungeonBuffNotificationSender.cs:28-32 三个 field 均传 0，取自 `[ebp - 0x1c]` |
| 13 | 4 | `u32` | builder 形参 field3；上游唯一调用点恒传 0，语义未知 | Confirmed | 上游 SpecialDungeonNotificationBuilder.cs:35,42 WriteInt32(field3)；唯一调用点 DungeonBuffNotificationSender.cs:28-32 三个 field 均传 0，取自 `[ebp - 0x20]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00908EF0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 接收循环与活动记录

**ClientStatic / Confirmed**。A21 RVA 镜像 `AAAE2421…` 的 `0x00908F1E` 读取 `u8 count`。循环 `0x00908F35–0x009092F5` 每项在 `0x00908F39/42/4B/57` 读四个 `u32`，用接收计数控制循环。计数和记录合计读取 `1 + count × 16` 字节。每项首字段为增益 ID。已存在的 ID 在 `0x009091CF` 走更新分支，未存在的 ID 在 `0x009091E5` 构建，随后 `0x009091F4` 发布至 manager。后三个操作数在巨龙卡中的值待实帧确认。

**CurrentImplementation**。本仓公会增益使用单项通知，入场组队增益发送后以 [NOTI `0x01EA`](NOTI-0x01EA.md) 激活。[巨龙结算 `0x0268`](NOTI-0x0268.md#a21-静态复核s2c-noti-0x0268) 查询共享 manager 的活动记录，巨龙的发包时点与正文需单独采样。证据规则见 [evidence.md](../../evidence.md)。
