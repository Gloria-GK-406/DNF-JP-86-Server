# NOTI `0x00D5` `BLOOD_CRAZY_MONSTER_SPAWN`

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
| Type | `0x00D5` | 同上 |
| 名称 | `BLOOD_CRAZY_MONSTER_SPAWN` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 5   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| 4 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D472E0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00D5）

**ClientStatic / Confirmed**。A21 登记 RVA 镜像 SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，基址 `0x00400000`。RVA `0x00D5F988` 登记 `0x00D472E0`。正文固定读取 `u32` 怪物代码和 `u8` 修饰编号。RVA `0x0224400F` 对当前副本 11007 早退，其余路径调用窗口 `0x6F`。初始化 RVA `0x0216E0D0` 查怪物定义，按修饰编号选标题前缀及副标题。此消费链负责界面。

**70Reference / CurrentImplementation**。70 参照在选中狂暴小轮调度时有独立 `0x00D5` 并将修饰同步进该怪物的 `0x00D2` actor。见[70 静态证据](../../../Document/outputs/special-solo-dungeons-20261011/70-static.md#L9)。本服 `86259f8a9` 的[祭坛波次](../../../Server/src/Dfo.Server.Protocol/Game/Altar/AltarProjection.cs#L45)已有 `0x00D2`，使用常规修饰默认值，未见独立提示。待以原版无尽祭坛 11006 的一轮狂暴怪核对 A21 实际发送关系和界面。
