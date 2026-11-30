# NOTI `0x00D6` `BLOOD_ROUND_MAX_TIME`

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
| Type | `0x00D6` | 同上 |
| 名称 | `BLOOD_ROUND_MAX_TIME` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 10   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 2]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 2 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| 6 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D47330` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00D6）

**ClientStatic / Confirmed**。A21 登记 RVA 镜像 SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，基址 `0x00400000`。RVA `0x00D5F98F–0x00D5F99B` 登记 `0x00D47330`，固定读 `u8+u8+u32+u32`。偏移 1 经 RVA `0x022D4340` 写祭坛轮次。RVA `0x022D4670` 未读取调用时传入的四个参数，在满足场景和窗口条件时调用祭坛窗口 `0x70` 的 `0x0216EC30(2,0)`。

**70Reference**。`BloodRoundMaxTimePacket` 在 VA `0x08305DC4` 有同号编码，当前参考样本没有找到直接调用。A21 有消费路径，原生服务器的独立发送仍待证。

**CurrentImplementation（`86259f8a9`）**。本服[祭坛投影](../../../Server/src/Dfo.Server.Protocol/Game/Altar/AltarProjection.cs#L40)发送 `0x00D7` 轮次及间隔、`0x00D2` 波次。A21 的 `0x00D7` 在轮次大于 1 时走同一窗口分支。待核原生首轮和第一次换轮的下行与界面，再裁定是否需要独立投影。
