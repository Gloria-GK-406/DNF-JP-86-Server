# NOTI `0x01FC` `INTEGRATED_MATCHING_MODE_CHANGE`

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
| Type | `0x01FC` | 同上 |
| 名称 | `INTEGRATED_MATCHING_MODE_CHANGE` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 3   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 1 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00E0DB30` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01FC）

**ClientStatic / Confirmed**。A21 在 RVA `0x00E13A63` 注册 `0x00E0DB30`，读 `u8 + u16`，首字节读后未使用。在综合大厅 `0x0F PVPSelectModeWindow` 存在时以 `u16` 为键，经 `0x00E997F0 → 0x00E98A80` 查询。有效且不同则更新 `this+0x1EC`，由 `0x00E98890` 写控件 `0x04/0x22` 的显示。普通 1vs1、擂台、巅峰的本地选择也调用同一函数。点击开始在 `0x00E9CA12–0x00E9CA3A` 从该对象取匹配组和类别构造 [CMD `0x0209`](../client-to-server/0x0209.md)。

**CurrentImplementation / High**。本地已获取的主线 `5fdebb56d` 有 `0x0209/0x020A` 排队和取消、`0x01FB` 预加载/取消、`0x01FA` 完成、`0x023D → 0x01FE` 更新等待人数，缺本通知和 [`0x023C`](../client-to-server/0x023C.md) 模式上报。后者在 RVA `0x00E952B0` 也读同一选项，已有队伍状态刷新触发证据。它是否导致服务端推 `0x01FC` 尚待证。

**ContentStatic / ClientVerified**。dev 规则及选择窗有 1vs1、擂台、巅峰和预选。[已有实机](../../../Document/tasks/pvp-duel/verification/acceptance-review-20261126.md) 覆盖现行匹配路径。服务端主动改变选项需另核，最小操作是仅切一次模式并观察前序请求、通知收件人与显示。
