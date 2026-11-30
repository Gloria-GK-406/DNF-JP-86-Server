# NOTI `0x039A` `BLUE_HORSE_CHARAC_DATA`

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
| Type | `0x039A` | 同上 |
| 名称 | `USE_GOLD_COUNT_FOR_PVP_SKILL` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局已闭合** — 字段序列与宽度由构包/接收指令逐条读出，无分支、无变长原语。

```text
BodyLength = 4
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00873020` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x039A）

**ClientStatic / Confirmed**。RVA `0x02B15B60–0x02B15B78` 登记 `0x00873020`，`0x00873028` 仅读 `u32 goldUseCount`，`0x00873039` 保存。`0x008730EA` 用次数加一查金币档，`0x00BB2C1A` 用结果核持有量，`0x00BB1D90–0x00BB1D96` 生成确认文案。两份登记镜像一致。

**ContentStatic / CurrentImplementation**。`SelectPaymentMethodForSkillWindow.xui` 窗 `0x303` 的确认路径经 `0x00BB1CB3 → 0x011E6910` 构 [CMD 0x001D](../client-to-server/0x001D.md)，在决斗环境附选项。dev 和 upstream 的 `Etc/Chn_PVPMode/Chn_PVPMode.etc` 仅金币档 `1 → 0`，当前客户端查表回退也回此档。日文确认文案为残缺中文。已获取主线 `c17afb271` 的普通决斗加点已有实机，无此次数投影，当前没有非零付费档证据。ServerS4A21 与第三方同版只见本号枚举，归档未定位实帧。
