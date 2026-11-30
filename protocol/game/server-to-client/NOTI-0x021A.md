# NOTI `0x021A` `UPDATE_MILEAGE_DATA`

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
| Type | `0x021A` | 同上 |
| 名称 | `UPDATE_MILEAGE_DATA` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 13   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x44]` |
| 1 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x40]` |
| 5 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x44]` |
| 9 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x48]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D752A0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x021A）

**ClientStatic / Confirmed**。A21 NOTI 注册 RVA `0x00D88FCC` 指向 `0x00D752A0`。`0x00D752DC/E5/EE/FA` 读四个字段，`0x00D754BD–0x00D75580` 使用新旧值之差及新余额投递普通或网吧里程奖励提示。`0x00D75585` 更新与 [NOTI `0x01AC`](NOTI-0x01AC.md) 共用的个人余额，界面 `0x0072AA59–0x0072ABEE` 显示「マイレージ」。公会贡献历史 [CMD `0x02EA`](../client-to-server/0x02EA.md) 及窗口 `0x7B` 独立。

**ContentStatic / CurrentImplementation**。dev `0.3.3-dev.1` 和 release `0.3.2` 均保留里程商品表、活动资源和开关文案。本地已获取的主线 `2c83ccebc` 未见该个人里程通知的生产实现。现行启用及到账触发待证，最后的 `u32` 口径也待原生样本与变化对照。
