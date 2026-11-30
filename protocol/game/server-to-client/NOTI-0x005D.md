# NOTI `0x005D` `WARROOM_GET_ITEM`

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
| Type | `0x005D` | 同上 |
| 名称 | `WARROOM_GET_ITEM` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 4   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x218]` |
| 2 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x21c]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D4A1A0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x005D）

**ClientStatic / Confirmed**。A21 2026-08-22 RVA 镜像 `dnf-dump-20260822-184128-028-16280/DNF-memory-rva.bin`，SHA-256 `9377C89C378751DD49D8B34DE71281B0885E3BEA6B2B00BA7859E30D9C2C0584`，基址 `0x00400000`。

- 注册 RVA `0x00D5F679–0x00D5F682` 指向 `0x00D4A1A0`。VA `0x0114A1C9/0x0114A1D5` 读 `u16` 地面物对象 ID 和 `u16` 拾取者用户 ID。`0x0114A1F3–0x0114A20B` 在模式 6 对象池查物，`0x0114A22B` 将其标为无效。`0x0114A2CF–0x0114A2DC` 再比较本地用户。非本地分支只读此前 4 字节。
- 本地拾取时，`0x0114A302–0x0114A31A` 检查模板 ID。模板为 0 时，`0x0114A329` 继续读 `u32`，正值更新背包 slot 0 并播放 `ITEM_PICK`，金币解释为 High。模板非零时，`0x0114A3A5` 读 `u16` 背包槽位，随后将地面物持有的道具移入或合并到目标槽。两分支分别静态消费 8、6 字节。

**CurrentImplementation（`86259f8a9`）**。本服 [普通副本拾取](../../../Server/src/Dfo.Server.Protocol/Game/GroundPickup/GroundPickupRegistration.cs#L21) 有 NOTI `0x0027`，无 WARROOM 专用拾取投影。现行活动入口、实际帧长度、金币字段是余额还是增量和入包时序仍待原生记录。
