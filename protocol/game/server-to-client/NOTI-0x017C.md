# NOTI `0x017C` `SHOW_EFFECT`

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
| Type | `0x017C` | 同上 |
| 名称 | `SHOW_EFFECT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 2 + n×2   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xd]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D6F970` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x017C）

**ClientStatic / Confirmed**。RVA `0x00D88F47` 注册 `0x00D6F970`。支持的阶段读取 `u8 stage + u8 count + count×u16 characterId`，`0x015E2EF0` 按会话角色 ID 查目标。动画统一取自 `Character/Common/Animation/Teleport/`。

| 阶段 | 可见动作 |
| --- | --- |
| 1 | RVA `0x00D6FAD5–0x00D6FDE2` 播放起始四层光效和星星 |
| 2 | RVA `0x00D6FA56 → 0x01396FC0 → 0x0138F300` 清等待并播放结束、圈与光效 |
| 3 | RVA `0x00D6F9D7 → 0x013936C0 → 0x0138F1B0` 设置等待并播放常态与闪避等待动画 |

**CurrentImplementation / Unknown**。主线 `9412ff7c4` 已有[公会来源传送位置迁移](NOTI-0x017A.md#a21-静态复核s2c-noti-0x017a)实机证据，未查到本通知发送或原始动画时序。S4A21 的同名构包器实际写 `0x017B`，现行适用来源和向谁发动画仍待原帧。

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。
