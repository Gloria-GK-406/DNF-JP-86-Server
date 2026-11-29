# NOTI `0x02C3` `RENT_GUILD_SUPPORT_CHARAC`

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
| Type | `0x02C3` | 同上 |
| 名称 | `RENT_GUILD_SUPPORT_CHARAC` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 65 + n1×4 + n2×4   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x5e]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x5e]` |
| 2 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x94]` |
| 4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x9c]` |
| 8 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 9 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 10 | 1 | `u8` | unknown | — | 接收指令，取自 `[esi + 4]` |
| 11 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x80]` |
| 13 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x13e]` |
| 14 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x140]` |
| 15 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x148]` |
| 19 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x184]` |
| 23 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x194]` |
| 24 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x1b8]` |
| 26 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x14c]` |
| 30 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x17c]` |
| 34 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x170]` |
| 35 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x13f]` |
| 36 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x190]` |
| 38 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x14c]` |
| 42 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x180]` |
| 46 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x141]` |
| 47 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x1a4]` |
| 48 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x143]` |
| 49 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x19c]` |
| 51 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x142]` |
| 52 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x1c0]` |
| 53 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x1a8]` |
| 54 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x1a0]` |
| 55 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x198]` |
| 56 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x188]` |
| 57 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x5d]` |
| 58 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x6a]` |
| 59 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 60 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp + 8]` |
| 64 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x61]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x69]` |
| &nbsp;&nbsp;↳&nbsp;1 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x88]` |
| &nbsp;&nbsp;↳&nbsp;3 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x5f]` |
| **重复组 g2 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x012159D0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02C3）

**ClientStatic / Confirmed**。本身份在 A21 是公会志愿兵租约投影。RVA `0x0121698A–0x0121699B` 登记 `0x012159D0`，首 `u8` 为零时直接返回，非零再读 `u8 n`。每条依次读 `u16` 租客会话 UID、`u32` 登记者角色 ID、姓名 `dstr`、等级／职业／转职觉醒三个 `u8`、所选技能 `u16`、带长度的战斗属性、变长装备列表、称号外观 `u32`、技能数与技能树页各 `u8`、逐项 `(u8 槽,u16 技能,u8 等级)`、宠物等级 `u8`、特殊奖励任务数 `u32` 与逐项 `u32`、剩余出战次数 `u8`。角色 ID 和技能页等命名来自参照与实现对照。装备复用 [NOTI `0x0002`](NOTI-0x0002.md) 的解析器。

**ClientStatic / Confirmed**。VA `0x019E2EF0` 查租客，`0x018367B0` 取志愿兵控制器，`0x01615F9C` 写剩余次数，`0x01615FC5 → 0x01614FC0` 更新角色、外观及技能。 [CMD `0x0300`](../client-to-server/0x0300.md) 成功路径也更新该控制器。空条目仅早退，不能独立证明取消或清除投影。 [NOTI `0x02C4`](NOTI-0x02C4.md) 和 [`0x02C5`](NOTI-0x02C5.md) 各自负责相邻状态。

**参照服发送日志 / CurrentImplementation / ClientVerified**。#389 的隔离 v3.3 参照服发送日志在两次真实 A21 租用操作后记录 139 字节正文，含姓名 9、属性 88 和两项技能各 4 字节，末尾为 25，另见 `01 00`。客户端独立入站日志未定位。JP86 [PR #430 合入实现](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/430)；[候选验收](https://github.com/Gloria-GK-406/DNF-JP-86-Server/blob/9412ff7c4/Document/tasks/a21-issue-389/verification.md#详情与出战验证) 已确认召唤、施放、次数由 25 变 24 及重登保持。服务端发送日志与该客户端实机记录分别保留。最后有证据的线上标签 `v0.3.5` 早于该合并。
