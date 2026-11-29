# NOTI `0x009B` `TOTAL_POWER_WAR_POINT`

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
| Type | `0x009B` | 同上 |
| 名称 | `TOTAL_POWER_WAR_POINT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 8   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| 4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D46E30` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x009B）

**ClientStatic / Confirmed**。A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`，基址 `0x00400000`。注册 RVA `0x00D5F845` 指向 `0x00D46E30`。handler 依序读两个 `u32`，调用 RVA `0x01608F60` 写入势力战单例 `+0x0C/+0x10`。构造器 RVA `0x01608DF0` 加载 `etc/power.etc`。明确的界面字段读取点仍待证。

**70Reference / Confirmed，A21 字段语义 / High**。70 ELF SHA-256 `CF45F4E8514C3BF560DD322C146F8441249F6C28246EC8566DCF9EBC4E1B2EB7` 的 `Inter_ReplyPowerWarScore::dispatch_sig` 在 VA `0x084D4713` 构头并依序写两个 dword，广播后以相同顺序交给 `CPowerManager::SetPowerWarPoint`。VA `0x08480E78` 将首值用于枚举侧 1，次值用于另一侧。支持双方总分的解释，A21 显示阵营映射仍未闭合。

**ContentStatic / CurrentImplementation**。dev PVF 有势力战配置、报名窗口及有关 NPC。本服 `86259f8a9` 无此通知。待用日服可达的原生轨迹对照一次双方计分变化与下发。
