# NOTI `0x016C` `INVITE_MEMBER_LIST`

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
| Type | `0x016C` | 同上 |
| 名称 | `INVITE_MEMBER_LIST` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 5   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 4]` |
| 4 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x131]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x020EB380` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x016C）

**ClientStatic / Confirmed**。RVA `0x020EC38D–0x020EC39E` 注册 `0x020EB380`。正文消费为 `u32 conversationId + u8 count + count×DSTR`，在 `0x020EB429/0x020EB437` 读前两值，`0x020EB46C` 逐名读取。名字的 `u32` 长度为 1–127 时读取正文。

**ClientStatic / Confirmed**。RVA `0x020EB6F4–0x020EB717` 查已有会话窗口，缺窗或空表静默结束。`0x020EB738` 调 [NOTI `0x016B`](NOTI-0x016B.md#a21-静态复核s2c-noti-0x016b) 共用的 `0x020F1100`，将名字追加到 `window+0x234`，用 `0xB57B` 显示会话入场行。此路径没有打开新窗或清除成员。成员离开走 `0x016E`。同号 CMD 是独立的赛丽亚特殊委托检查。

**CurrentImplementation / Unknown**。主线 `b18a25f96` 固定双人，已有 `0x016A` 开窗、`0x016E` 离开、`0x016F` 发言。未找到该批量通知的发送或原帧。列入同一多人会话功能，三端需核发送对象和新人开窗先后。

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `9377c89c378751dd49d8b34de71281b0885e3bea6b2b00ba7859e30d9c2c0584`。
