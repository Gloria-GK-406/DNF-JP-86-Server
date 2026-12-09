# NOTI `0x00EA` `CONDITION_EVENT_CLEAR_INFO`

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
| Type | `0x00EA` | 同上 |
| 名称 | `CONDITION_EVENT_CLEAR_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 4   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 2]` |
| 2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 3 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 2]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D61370` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 条件活动进度

**ClientStatic / Confirmed。** RVA `0x00D61370–0x00D613F5` 读 `u16 conditionType + u8 attainedTier + u8 claimedTier`。类型 `1–6` 时，将后两项分别零扩展到以类型为键的相邻槽位，之后调用窗口 `0xD5` 相关路径。该窗口在 `0x020D3F1C` 用第一槽与档位比较，在 `0x020D4A5A` 读取第二槽。[CMD 0x0103 成功回执](../client-to-server/0x0103.md) 更新第二槽。70 `CUser::SendConditionEventInfo` 的同号消息也采用这三项。

静态镜像身份、日服适用条件及待采时序见 [#530 取证和验收](../../../Document/tasks/a21-activity-530/evidence-and-acceptance.md)。
