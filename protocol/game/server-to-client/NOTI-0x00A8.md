# NOTI `0x00A8` `HAS_NO_GO_WITH_APC_QUEST_IN_PARTY`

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
| Type | `0x00A8` | 同上 |
| 名称 | `HAS_NO_GO_WITH_APC_QUEST_IN_PARTY` | upstream NotiPacketType |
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
| handler 入口 | `0x00D63600` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00A8）

**ClientStatic / Confirmed**。A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`，基址 `0x00400000`。

原生枚举为 `ENUM_NOTIPACKET_HAS_NO_GO_WITH_APC_QUEST_IN_PARTY`。登记 RVA `0x00D88A4E` 指向 `0x00D63600`。`0x00D6360B` 读 `u16` 任务 ID，`0x00D63620` 查任务定义，`0x00D63653–0x00D636C7` 遍历当前地图并按任务定义整数向量的第二项起匹配对象，`0x00D636D6` 将命中对象的 `+0x7F0` 清零。字段原名及清零引起的实际行为仍待证。

**ContentStatic / CurrentImplementation**。dev 任务 `12001` 的参数为 `4812,26514`，对应 APC 同行规则候选。本服 `86259f8a9` 的[任务迷宫筛选](../../../Server/src/Dfo.Server.Application/World/DungeonStructureRuleService.cs#L293)会为队伍排除单人任务迷宫，尚未接此 APC 同步。待核原生组队会话里实际入图、该帧的下发与 APC 行为。
