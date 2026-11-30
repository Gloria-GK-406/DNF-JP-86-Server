# NOTI `0x005B` `WARROOM_MONSTER_SPAWN`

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
| Type | `0x005B` | 同上 |
| 名称 | `WARROOM_MONSTER_SPAWN` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 3 + n×8   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| 1 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| &nbsp;&nbsp;↳&nbsp;2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 4]` |
| &nbsp;&nbsp;↳&nbsp;3 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 3]` |
| &nbsp;&nbsp;↳&nbsp;4 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 2]` |
| &nbsp;&nbsp;↳&nbsp;5 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| &nbsp;&nbsp;↳&nbsp;6 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D46270` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x005B）

**ClientStatic / Confirmed**。A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`，基址 `0x00400000`。以下为 VA。

`0x0115F633–0x0115F63C` 登记 handler `0x01146270`。`0x01146286/0x0114628F` 读 `u8` 并发上限和 `u16` 条数。清旧队列后，`0x011462D6–0x0114630B` 每项读取下表字段，`0x0114633F` 入队，`0x0114637D` 启动计时。正文长度为 `3+8×条数`。

| 项内偏移 | 宽度 | 消费依据 |
|---:|---:|---|
| 0 | `u16` | 战场对象 ID，经 `0x0273F692–0x0273F6AC` 登记 |
| 2、3 | 各 `u8` | `0x0273F5AB–0x0273F5CD` 以组别和组内索引查怪物模板 |
| 4 | `u8` | `0x0273F5D0–0x0273F5DC` 的怪物工厂等级参数 |
| 5 | `u8` | `0x0273F5FC–0x0273F65F` 选地图刷怪点，越界回落到 0 |
| 6 | `u16` | `0x0273F7F2–0x0273F803` 设本项生成后到下一项的等待毫秒数 |

`CNWarRoomModule::procMakeMonster`（`0x0273F3D0`）只在阶段 3、计时器有效且队列非空时消费。当前战场怪物计数低于上限才生成，见 `0x0273F591`。

**CurrentImplementation（`86259f8a9`）**。本服无 `0x005B` 刷怪队列或 WARROOM 生成器。活动开关与当前环境下原生阶段 3 的任务脚本、模板选取和下发时序仍待取证。
