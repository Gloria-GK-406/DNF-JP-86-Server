# NOTI `0x005F` `WARROOM_DIE_STATE`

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
| Type | `0x005F` | 同上 |
| 名称 | `WARROOM_DIE_STATE` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 7   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xb0]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x87]` |
| 2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x86]` |
| 3 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x98]` |
| 5 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0xb0]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D4DCE0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x005F）

**ClientStatic / Confirmed**。A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`，基址 `0x00400000`。

- 注册 RVA `0x00D5F689–0x00D5F692` 指向 `0x00D4DCE0`。找房前固定消费 7 字节，依序为 `u8` 目标座号、`u8` 阵亡或复活状态、`u8` 恢复分支、`u16` 积分增量、`u16` 积分接收者用户 ID。
- VA `0x0114DEE6` 按首字段查座。第二字段为 1 时清除死亡标志，显示日文 `0x287`「復活しました」并播放 `COIN_INSERT`。为 0 时置死亡标志并显示 `0x288`「倒れました」。VA `0x0114DFB2–0x0114E03D` 在复活时根据第三字段选择直接用最大值（值为 1）或乘 0.8。
- VA `0x0114DD79–0x0114DD94` 按最后的用户 ID 在六座中找积分接收者。相关两座都可找到时，VA `0x0114DDD0/0x0114DDEC` 更新与 [`NOTI 0x005E`](NOTI-0x005E.md) 同一套积分并刷新 HUD。积分接收者与击杀者的关系待证。

**CurrentImplementation（`86259f8a9`）**。本服普通决斗阵亡使用 NOTI `0x002E`，无此 WARROOM 投影。待确认日服活动激活条件、与 [`CMD 0x005C`](../client-to-server/0x005C.md) 的实际帧序、复活触发者及积分发放条件。
