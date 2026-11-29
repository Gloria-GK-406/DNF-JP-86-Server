# NOTI `0x005C` `CLEAR_WARAREA_REWARD`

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
| Type | `0x005C` | 同上 |
| 名称 | `CLEAR_WARAREA_REWARD` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 34   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x24]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 2 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| 6 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| 10 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |
| 14 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| 18 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x18]` |
| 22 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |
| 26 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x20]` |
| 30 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x24]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D46600` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x005C）

**ClientStatic / Confirmed**。A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`，基址 `0x00400000`。

- 登记 RVA `0x00D5F669–0x00D5F672` 指向 `0x00D46600`。VA `0x01146632/0x0114663D` 连续读两个 `u8` 到同一个临时字节，后续未消费该字节。`0x01146646–0x01146685` 读取八个 `u32`。该 handler 固定读取 34 字节。
- VA `0x0114668A–0x0114674B` 将八个数字写入界面对象 `+0xC8/+0xE8/+0xCC/+0xD0/+0xD4/+0xDC/+0xE0/+0xE4`，另将 `+0xD8` 置零。VA `0x0114675F` 启动展示。界面加载 `battleDungeon_resultBG.img`，在 `0x025B89C1–0x025B8A81` 插值显示数字，`0x025B692C–0x025B6B80` 逐项绘制，`0x025B63B0–0x025B63EF` 计算合计。

**CurrentImplementation（`86259f8a9`）**。本服无该通知或 WARROOM 专用结算。A21 活动入口、原生发送时序、各数值对应的奖励类型及实际资产更新仍待证。
