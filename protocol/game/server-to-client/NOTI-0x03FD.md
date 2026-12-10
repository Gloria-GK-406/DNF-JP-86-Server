# NOTI `0x03FD` `FISHING_2ND_BUFF_INFO`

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
| Type | `0x03FD` | 同上 |
| 名称 | `FISHING_2ND_BUFF_INFO` | upstream NotiPacketType |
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
| 0 | 5 | `bytes` | unknown | — | 接收指令，取自 `[ebp - 7]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00B2E660` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核

**ClientStatic / Confirmed（结构）**。RVA `0x00B2E677` 一次读 `u8 state + u32 timestamp`。在 `0x00B2E6F4/0x00B2E6FA` 将状态是否非零及时间值写入小池塘窗口 `0x1CB` 的 `+0x264/+0x268`。后续分支还区分状态是否等于 1。RVA `0x0209F468` 经 getter `0x00B2E650` 取该时间值，减客户端当前时间基准并将正差换算为分钟，用 DSTR `0x11CF5/0x11CF6` 展示护符剩余时间。时间字段为增益截止值（**High**），线上的时基和状态值含义仍待证。

使用 [0x01B2 复核](../client-to-server/0x01B2.md#a21-静态复核c2s-cmd-0x01b2) 的登记镜像及 dev DSTR。同号 [CMD 0x03FD](../client-to-server/0x03FD.md) 属婚房。本通知暂无归档实帧或实机确认。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
