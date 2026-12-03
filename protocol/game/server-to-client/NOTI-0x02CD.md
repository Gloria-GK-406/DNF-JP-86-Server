# NOTI `0x02CD` `PROPER_DUNGEON_CLEAR_EVENT_INFO`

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
| Type | `0x02CD` | 同上 |
| 名称 | `PROPER_DUNGEON_CLEAR_EVENT_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 2   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 2]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 2]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x002B0B90` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 适正地下城通关活动信息

**ClientStatic / Confirmed。** RVA `0x002B0BA3` 和 `0x002B0BAE` 分别读取独立的首、次 `u8`。对象存在时，`0x002B0BE1–0x002B0BF6` 把第一字节零扩展写入对象 `+0x18`，第二字节按非零归一为布尔写入 `+0x1C`。登记的回调 `0x002B0B70` 在布尔值为零时返回对象 `+0x10 <= +0x18`，布尔值非零时返回假。此路径有别于 [NOTI 0x00EA](NOTI-0x00EA.md) 的条件活动窗口通用状态。

线上长度、两个值的业务语义和触发时机需用同一期活动样本确认。静态镜像身份和采样步骤见 [#530 取证和验收](../../../Document/tasks/a21-activity-530/evidence-and-acceptance.md)。
