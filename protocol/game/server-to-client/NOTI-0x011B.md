# NOTI `0x011B` `ONLIE_PRELIMINARY_TEAM`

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
| Type | `0x011B` | 同上 |
| 名称 | `ONLIE_PRELIMINARY_TEAM` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 6   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x210]` |
| 2 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x20c]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D682A0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x011B）

**ClientStatic / Confirmed**。A21 原生枚举拼写 `ENUM_NOTIPACKET_ONLIE_PRELIMINARY_TEAM`。RVA `0x00D88DBD–0x00D88DCB` 注册 `0x00D682A0`。接收读取 `u16` 会话用户 ID、`u32` 队伍键和队名。RVA `0x00D68309 → 0x0234FCB0 → 0x0234FC10` 读 `u32` 字节长度与正文，正常名字正文总长 `10 + N`。命中用户时将队伍键写入 `CNUser` 内嵌资料 `+0x2C8`，并以同一键在公会索引记录存队名。

**ClientStatic / Confirmed**。登录接收 RVA `0x00D0FBEC/FA` 读两项 `u8`，日志字符串称 `isOnlinePreliminaryID` 和 `teamCount`。HUD RVA `0x00F3AE30` 在 `teamCount > 1` 时遍历房间队员，通过队伍键读队名并按战斗队别绘制两行颜色。旧房间列表 `0x02161FD0–0x0216202D` 也据队名比较。静态频道枚举中 `CHANNEL_ONLINE_PRELIMINARY_PVP` 为 14，`CHANNEL_PRE_TOURNAMENT_PVP` 为 31。两种入口及其 `0x0227/0x0228` 相关帧序仍待验证。

**CurrentImplementation / Unknown**。主线 `d949b066c` 同号已登记的是 C2S CMD `PI`。常规 1vs1 和 3v3 擂台有独立匹配与进度协议及[实机验收](../../../Document/tasks/pvp-duel/verification/acceptance-review-20261126.md#L13)。现行线上预选的开放条件、当前 JP 频道映射和通知原帧待证。

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。
