# NOTI `0x007A` `SP_RETURN_INFO`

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
| Type | `0x007A` | 同上 |
| 名称 | `SP_RETURN_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 23   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x151]` |
| 1 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x16c]` |
| 5 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x164]` |
| 9 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x158]` |
| 11 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x168]` |
| 13 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x160]` |
| 15 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x174]` |
| 19 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x15c]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D53600` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x007A）

**ClientStatic / Confirmed**。A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`，基址 `0x00400000`。

- 登记 RVA `0x00D5F6F7–0x00D5F707` 指向 `0x00D53600`。头依序为 `u8` 技能页、`u32` SP 汇总、`u32` TP 汇总、`u16` 条数。VA `0x01153798/0x011537A4/0x011537B0/0x011537BC` 每项读 `u16` 技能 ID、`u16` 降级数、`u32` 返还 SP 和 `u32` 返还 TP。静态消费 `11+12×条数` 字节。页值 `FF` 按页 0 处理，VA `0x0115397C` 恢复原页。
- VA `0x011536C2–0x0115377A` 显示返还汇总，`0x0115389F` 查技能名并用 DSTR `0x4B84/0x4B85` 显示逐项降级和返还，`0x011539A7` 打开汇总窗口。A21 `dstr.dat` 日文 `0x4B82` 文案说明不再符合学习条件的技能转成 SP 和 TP。

**CurrentImplementation（`86259f8a9`）**。本服已接[技能资格调整](../../../Server/src/Dfo.Server.Application/Characters/CharacterSkillStateDomainService.cs#L130)及普通洗点，无此下行通知。需要原生资格变化帧来核对附带提示与技能等级、点数账户快照的时序。
