# NOTI `0x01C0` `COMBO_SKILL_INFO`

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
| Type | `0x01C0` | 同上 |
| 名称 | `COMBO_SKILL_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 9   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | 通知头，上游恒写 0 | Confirmed | 上游 Game/Skills/DarkKnightComboSkillInfoCodec.cs:79 output.Add(0) 为 body 首字节，取自 `[ebp - 0x10]` |
| 1 | 1 | `u8` | 技能页块数量（normalizedBlocks.Count） | Confirmed | 上游 Game/Skills/DarkKnightComboSkillInfoCodec.cs:80 output.Add((byte)normalizedBlocks.Count) 为 body 第二字节，取自 `[ebp - 0xd]` |
| 2 | 1 | `u8` | 第 1 个块的技能页索引 pageIndex（合法值 0/1） | High | 上游 Game/Skills/DarkKnightComboSkillInfoCodec.cs:81-82 紧随头部追加块；块内 :22 output.Add(pageIndex)，:140-141 解析同一字节为 pageIndex 且限制 <= 1，取自 `[ebp - 0x19]` |
| 3 | 1 | `u8` | 该页的连招根技能条目数量 rootCount | High | 上游 Game/Skills/DarkKnightComboSkillInfoCodec.cs:23 output.Add((byte)roots.Count)，:144 解析为 rootCount，取自 `[ebp - 0xf]` |
| 4 | 2 | `u16` | 第 1 个根技能 id（RootSkillId） | High | 上游 Game/Skills/DarkKnightComboSkillInfoCodec.cs:27 WriteUInt16(root.RootSkillId)，:154 解析为 RootSkillId，取自 `[ebp - 0x3c]` |
| 6 | 1 | `u8` | 该根技能的子技能数量 childCount | High | 上游 Game/Skills/DarkKnightComboSkillInfoCodec.cs:41 output.Add((byte)children.Count)，:158 解析为 childCount，取自 `[ebp - 0xe]` |
| 7 | 2 | `u16` | 第 1 个子（连招衔接）技能 id | High | 上游 Game/Skills/DarkKnightComboSkillInfoCodec.cs:43 WriteUInt16(child)，:164 解析为 ChildSkillIds 元素，取自 `[ebp - 0x40]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D5B0C0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 连段恢复通知

**ClientStatic，Confirmed。** 同 [0x01FD](../client-to-server/0x01FD.md#a21-连段页写入) 的客户端和 b1 证据。
VA `0x0115B10A`–`0x0115B122` 先读 `u8 refresh` 和 `u8 pageCount`。
`0x0115B180`–`0x0115B1BE` 逐页读预设索引、切到该页，再读根记录数。
`0x0115B1D2`、`0x0115B267`、`0x0115B284` 依次读根 ID、子项数和有序子 ID，走到
`0x0115B420` 将向量赋给该根技能。结束时 `0x0115B455` 恢复原活动页。刷新标志非零时还走
`0x0115B45A`–`0x0115B4A0` 的技能与窗口刷新。

```text
u8 refresh
u8 pageCount
pageCount × {
    u8 pageIndex
    u8 rootCount
    rootCount × { u16 rootSkillId, u8 childCount, childCount × u16 childSkillId }
}
```

**CurrentImplementation。** 选角在 [NOTI 0x0013](NOTI-0x0013.md) 后发送。沿用每页一块的 SQLite 形式，出站增加刷新标志 `0` 与有效页数，按页号拼接。合法旧页块直接读取。无有效页时发送 `00 00`。结构不合规或与行页号不符的旧块跳过出站，原行保留。

**Unknown。** 实机重登和两页恢复待验收。
