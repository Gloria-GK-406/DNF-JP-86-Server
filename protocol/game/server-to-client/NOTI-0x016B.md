# NOTI `0x016B` `INVITE_MEMBER`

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
| Type | `0x016B` | 同上 |
| 名称 | `INVITE_MEMBER` | upstream NotiPacketType |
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
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x132]` |
| 1 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x158]` |
| 5 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x131]` |
| 6 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x131]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x020EB8B0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x016B）

**ClientStatic / Confirmed**。RVA `0x020EC3A5–0x020EC3B6` 注册接收器 `0x020EB8B0`。先读 `u8` 结果，`100/102` 时静默结束。其余依次读 `u32 conversationId`、两组分别由 `u8` 数量及对应名字组成的名单。RVA `0x020EBC1C–0x020EBC45` 按 ID 查已有会话，命中后 `0x020EBD14 → 0x020F1100` 将第一组加入成员容器并显示入场系统行。第二组在此路径只读弃，语义待证。未找到接收侧开窗、接受拒绝按钮或回包。日文资源 `0xB57B` 为某人入场。

**ClientStatic / Confirmed**。RVA `0x020EF91D` 读取日文 `0xB581`，说好友及公会成员可被邀请进聊天。原生邀请窗回调 `0x02192AE0 → 0x02192640` 收集选中角色，现有成员和新选名字数超过 50 显示 `0xB57D`，否则 `0x021928B7–0x02192943` 发 [CMD `0x01A4`](../client-to-server/0x01A4.md) 的会话 ID、人数、逐名 DSTR。

**CurrentImplementation / Unknown**。主线 `b18a25f96` 以 CMD `0x01A3` 和 NOTI `0x016A` 建双人会话，`ChatConversation` 固定两个成员，未见多人邀请请求或本通知发送者。当前三端完整原帧、第三人首次开窗和名单范围仍待证。

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `9377c89c378751dd49d8b34de71281b0885e3bea6b2b00ba7859e30d9c2c0584`。
