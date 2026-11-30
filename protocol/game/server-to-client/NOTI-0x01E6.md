# NOTI `0x01E6` `CHURN_GRADE_ACTION`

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
| Type | `0x01E6` | 同上 |
| 名称 | `CHURN_GRADE_ACTION` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 17   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 3]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 5]` |
| 2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 4]` |
| 3 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |
| 7 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 8 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| 12 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 2]` |
| 13 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x18]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x01150690` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01E6）

**ClientStatic / Confirmed**。A21 NOTI 注册 RVA `0x011524CC–0x011524DD` 指向 `0x01150690`，首先重置旧状态。首字节为 0 时只消费 1B，关闭窗口 `0x1FA` 并清旧 HUD。非零再读两个 `u8`，第三字节等于 2 时读额外 `u32`，随后读两组 `u8 count + count × u32`。因此启用布局为 `5 + 4 × (a+b)` 字节加条件字段的 0 或 4B。

**ClientStatic / Confirmed**。RVA `0x01150936–0x01150950` 取并刷新活动窗口，`0x01150985 → 0x00F2FDE0` 更新 HUD `0x468`，`0x00F8DB10` 切换窗口。赛丽亚 NPC 2 的 `0x0135EC07–0x0135EC15` 调 `0x0114F9A0`，谓词检查 active 及虚调用返回至少 5。后者和服务端评档条件待证。

**ContentStatic / CurrentImplementation**。dev 和参照内容保留 `ui/event/chn_event_2016/churnusergrade/churnusergrade.xui`、`etc/churnusergrade.etc` 和赛丽亚、土罐活动对话。dev 配置含 R/Y/G 档和奖励，`490002820` 为「幸运的冒险家礼盒 A」。本地已获取的主线 `5fdebb56d` 未见本号或关联 [CMD `0x022D`](../client-to-server/0x022D.md) 的活动实现，当前日服启用待证。同号[抓娃娃 CMD](../client-to-server/0x01E6.md) 独立。
