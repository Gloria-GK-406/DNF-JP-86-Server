# NOTI `0x03DD` `AIM_FOR_THE_LEGENDARY`

## A21 人工裁定：婚房/情侣树/胶囊（2026-10-18 / ClientStatic）

A21 名称 `COUPLE_SIMPLE_INFO`（本页标题为旧版本名）。handler `00893190` 读 **14B**，Confirmed（结构）：
`u32 目标角色对象 id`、`u32 配偶 id`→角色+0x380、`u8`→+0x384、`u8`→+0x386（经 `02740EF0` 映射显示，戒指级候选）、
`u32`→+0x388（婚房装饰汇总值，与本人由 03D8 计算的同一字段）。仅作用于**他人**角色，本人跳过；若该角色配偶等于本人则触发 C2S `0x03F3`。字段名为 Hypothesis。

证据与反汇编：[A21 婚房静态调查](../../../Document/outputs/marriage-housing-20261018/a21/a21.md)（`builders-disassembly.txt`、`handlers-disassembly.txt`、`switches-housing.txt`、`dstr-housing.txt`）。客户端 SHA-256 `CA7ECA4E…388D14`，镜像 `6BD2746D…953507`；构包点与机器区所绑 `1F8244D3…` 客户端一致。尚无实帧。

## #421 投影边界

CurrentImplementation：本服仍未发送该通知。ClientStatic 说明目标客户端仅向已存在的他人角色对象应用这组字段，并可能触发 [03F3](../client-to-server/0x03F3.md)。这一路径尚缺旁观接收范围、目标身份域、两个单字节的解释、关系解除后的清除方式和首发时点的实帧证据。已婚双方的个人关系列表仍由 [03D0](NOTI-0x03D0.md) 投影。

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
| Type | `0x03DD` | 同上 |
| 名称 | `COUPLE_SIMPLE_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 14   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |
| 4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| 8 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 2]` |
| 9 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 10 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00893190` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

本协议尚无观察记录。取得样本后按 `<type>-<日期>-<序号>.hex` 存入同级 `samples/`，
并在此说明产生它的客户端动作。证据规则见 [evidence.md](../../evidence.md)。
