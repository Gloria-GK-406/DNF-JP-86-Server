# NOTI `0x02C4` `LIST_GUILD_SUPPORT_CHARAC`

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
| Type | `0x02C4` | 同上 |
| 名称 | `LIST_GUILD_SUPPORT_CHARAC` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 19 + n×13   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x11]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x11]` |
| 2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |
| 3 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| 4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |
| 8 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 9 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 10 | 1 | `u8` | unknown | — | 接收指令，取自 `[esi + 4]` |
| 11 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xf]` |
| 12 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x15]` |
| 13 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x16]` |
| 14 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x30]` |
| 16 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x12]` |
| 17 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |
| 18 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x13]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x2c]` |
| &nbsp;&nbsp;↳&nbsp;1 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x20]` |
| &nbsp;&nbsp;↳&nbsp;5 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x3c]` |
| &nbsp;&nbsp;↳&nbsp;9 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x2c]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x012154B0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02C4）

**ClientStatic / Confirmed**。RVA `0x012154B0` 的 A21 消费是公会志愿兵列表。首 `u8` 在本函数未参与分流。第二 `u8=2` 时 `0x012158EE` 读 `u32 characterId`，按窗口有无走移除及刷新。其他值由 `0x01215522` 读 `u8 n`，逐条按角色 ID 更新。零条直接返回，无清空旧名单。机器区的消费下界混合了分支，须按状态分别判读。

**ClientStatic / Confirmed**。普通条目依序读序号 `u8`、名称 `dstr`、角色 ID `u32`、三枚身份字节、技能数和技能树页各 `u8`、逐项 `(u8 槽,u16 技能,u8 等级)`、装备数 `u8` 和装备、剩余可租次数 `u8`。装备从 `0x012157E9` 先读 `u8+3×u32`，还经 `0x01215823 → 0x01237790 → 0x0234FBE0` 处理附加数据。主线写每件 21 字节，额外宽度仍待非空装备客户端样本。空装备形态为 `3+Σ(16+姓名字节长+4×技能数)`。

**参照服发送日志 / CurrentImplementation**。隔离 v3.3 在原生操作中发出 `01 00 00` 空表、36 字节单人表和 6 字节模式 2 移除。撤下时先发移除再发空表，租用后名单尾次数降到 99／98。样本均无装备，未定位独立客户端入站。已获取主线 `38c407fb8` 在选角、公会信息及登记、租用、撤下等变更后更新，行为依 [PR #430](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/430)。[隔离候选的详情与出战验收](https://github.com/Gloria-GK-406/DNF-JP-86-Server/blob/9412ff7c4/Document/tasks/a21-issue-389/verification.md) 只佐证相关玩法，未覆盖有装备的本名单。
