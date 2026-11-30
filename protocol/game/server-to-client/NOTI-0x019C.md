# NOTI `0x019C` `EMOTICON_CONF_INFO`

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
| Type | `0x019C` | 同上 |
| 名称 | `EMOTICON_CONF_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 2 + n×4   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x418]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x420]` |
| &nbsp;&nbsp;↳&nbsp;2 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x41c]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00F7E8C0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x019C）

**ClientStatic / Confirmed**。RVA `0x00F7E905` 读 `u16 count`，`0x00F7E997/0x00F7E9A3` 读 `u16 slot/u16 emoticonId`，`0x00F7E9B6 → 0x0234FCB0 → 0x0234FC10` 读 `u32` 字节长度及宏文本。原生日志明确 `cnt/slot/emo/macro`，逐项在 `0x00F7E9D7` 应用，末尾 `0x00F7EA46/4D` 更新面板。有效布局为 `2 + Σ(8+byteLen)` 字节。

**ClientStatic / ContentStatic**。RVA `0x00F7EB6B–0x00F7EB94` 为同一对象注册此 NOTI 及 CMD `0x01D9`。保存控件 `0x4E54` 经 `0x00F7DFC1 → 0x00F7DD40` 上传表情 ID 和宏，重置控件 `0x4E52` 恢复默认，日文 `0x5698` 要求点击保存才生效。`0x00F7B7A0` 的成功回执资源 `0x5697` 明写保存聊天宏。两份 PVF 有 38 项表情，含 Lv1 等级解锁及付费、活动、婚姻来源，客户端初始化读 `ChatEmoticon/ChatEmoticon.lst`。

**CurrentImplementation / Unknown**。主线 `9412ff7c4` 已有普通聊天、快捷文本和角色选项，未接此配置下发或 [CMD `0x01D9`](../client-to-server/0x01D9.md) 保存。未找到对应原帧，首次下发时点、账号或角色归属、线上代码页仍待验收。

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。
