# NOTI `0x01F7` `SERVER_NOTICE_MESSAGE`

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
| Type | `0x01F7` | 同上 |
| 名称 | `SERVER_NOTICE_MESSAGE` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | 公告显示模式 mode；上游各调用点均取默认值 0 | Confirmed | 上游 Network/Builders/ServerNoticeMessageBuilder.cs:5,8 WriteByte(mode) 为 body 首字节，:9 其后为 UTF-8 dstr 正文，取自 `[ebp - 0x8ce]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D838C0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

2026-09-09 补齐 mode=0 分支：body 为 `u8 mode=0 + i32 UTF-8字节数 + UTF-8文本`。handler RVA `00D838C0` 在 `00D838EE..00D838F7` 读取模式，跳转表 `00D83BCC` 第零项进入 `00D83916`；`00D83940` 调用 dstr reader，之后进入窗口 0x209 的文本提示路径。布局置信度 Confirmed（A21 读取指令及既有 dstr 原语）；其他 mode 不作推断。

服务端复用该布局提供黑钻网页服务不可用提示，保留既有入场拒绝通知字节格式。真实 TCP 测试验证 cmd/type、mode、字节长度、中文内容与后续连接可用性；尚无该提示的实机 UI 观察，不标记 ClientVerified。来源见 [商城反馈复现](../../patterns/data/traces/a21-cera-feedback-20260909.md)。

**2026-11-29 ClientStatic（A21，固定转储 `6BD2746D…53507`）**：跳表 `0x00D83BCC` 的 `mode 2` 进入 `0x00D839A2`，在 `0x00D839E1`、`0x00D839E8` 调用 `0x0069AF50`、`0x01662DF0`。与 CMD `0x0010` 的 `0xAD` 权限不足文案分支 `0x00D0B649..0x00D0B656` 相同，写入聊天系统行。`mode 3` 进入 `0x00D839F2`，在 `0x00D83A42` 调用 `0x00A486E0`，与 `0xAD` 的次数上限文案 `0x00D0B53B` 使用同一浮动提示函数及显示参数。两项按相同 dstr 原语读正文。[选图拒绝](../client-to-server/0x0010.md)。

**ClientVerified（#102）**：固定 A21 在普通选图被拒后，队长和未开图队员均看到 `mode 2` 的点名聊天系统行。未归档实帧。`mode 3` 的浮动提示本轮未实测。[双人实机记录](../../../Document/tasks/a21-issue-102/verification.md)。

**CurrentImplementation（#541）。** 开启数字礼盒或使用定值数字道具成功后，复用 `mode 2` 发送本人可见的系统聊天行。两种道具使用同一格式，例如「开出数字 7」。拒绝使用时没有获得数字提示。
**CurrentImplementation（#321）**。泡点在奖励提交且 [钱包刷新](NOTI-0x0035.md) 已登记后，可向同一精确会话追加 mode 0，正文展示该周期实际入账的币种和数量。泡点活动的弹窗和线样本待实机验收。[泡点验收](../../../Document/tasks/a21-activity-321/README.md)。
