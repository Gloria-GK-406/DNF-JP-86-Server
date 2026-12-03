# NOTI `0x02CE` `SERVER_CHARACTER_LIST`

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
| Type | `0x02CE` | 同上 |
| 名称 | `SERVER_CHARACTER_LIST` | upstream NotiPacketType |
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
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x42]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x41]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x48]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D89BD0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02CE）

**ClientStatic / Confirmed**。RVA `0x00D89BD0` 读 `u8 serverGroup + u8 n + n × (u32 entryValue, dstr name)`，正常长度 `2+Σ(8+姓名字节长)`。首个 `entryValue` 在 `0x00D89C24` 只读入临时变量，本回调未消费，业务含义待证。RVA `0x00D89C31 → 0x0234FCB0 → 0x0234FC10` 读名字，非空正常长度为 1–29 字节。零条不改变已有树。首字节供 VA `0x01A3CB99` 查服务器组本地化名称，并存入条目。

**ClientStatic / Confirmed**。RVA `0x016452DC–0x0164531B` 将 `IDC_TREE_MYCHARACTER` 绑定为写信窗 `+0x17C`，与好友树独立。通知消费经 `0x01652F50 → 0x01652A80 → 0x0163CB80` 向该树追加名字。同一树在 `0x01644C11` 注册展开回调，待展开节点没有子项时从 `0x01644811` 发送 [CMD `0x0314`](../client-to-server/0x0314.md#a21-静态复核c2s-cmd-0x0314)，正文为空，帧头偏移 11 带节点区服组。dev 有 `UI/Mail/CreateMailFrame_cn.xui`。同组件支持请求与通知配对，回包与请求组号的实测对应待采。

## 服务端实现与验证

**CurrentImplementation**。`MailRecipientRosterNoticeEncoder` 写请求组号、名单计数和角色名原始字节。A21 本回调把 `entryValue` 读入局部变量，树回调实际入参只有组号与姓名，本实现将该 `u32` 填零。姓名编码为小端 `u32` 字节长度加原始字节，过滤空、内嵌 NUL 或超过 29 字节的姓名，计数上限 255。普通账号的角色槽上限为 32。

ServerS4A21 只见枚举。跨世界实际寄件能力待独立取证。同号 [CMD `0x02CE`](../client-to-server/0x02CE.md) 属于另一活动。

**ClientVerified**。2026-12-03 用户确认本服名单显示符合预期，删除另一角色后只显示剩余角色。[实机记录](../../../Document/tasks/a21-issue-44-mail-recipient-roster/user-test.md)

## 待实机补全

- [ ] 用原生往返样本核对组号、`entryValue`、姓名字节与正文总长。
- [ ] A21 客户端单独记录填名、重复展开与重开行为。

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
