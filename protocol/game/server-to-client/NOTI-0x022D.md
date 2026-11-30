# NOTI `0x022D` `GAUGE_OBJECT_BAR_DATA`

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
| Type | `0x022D` | 同上 |
| 名称 | `GAUGE_OBJECT_BAR_DATA` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局已闭合** — 字段序列与宽度由构包/接收指令逐条读出，无分支、无变长原语。

```text
BodyLength = 4
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | 特殊副本计量槽（gauge）当前值 | Confirmed | 上游 Network/Builders/Dungeon/SpecialDungeonNotificationBuilder.cs:13 WriteInt32(value)；调用链 Network/Handlers/Dungeon/SpecialDungeonNotificationSender.cs:37,93 传 SpecialDungeonEffectKind.GaugeChanged 的 Value（Game/Dungeon/SpecialDungeonMechanismApplicationService.cs:447-449），取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D61D20` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x022D）

**ClientStatic / Confirmed**。A21 NOTI 注册 RVA `0x00D890F0–0x00D890FC` 指向 `0x00D61D20`，在 `0x00D61D2F` 读一个 4B 值，`0x00C71CD6` 写全局 RVA `0x0362B7E8`。独立 [CMD `0x0274 USE_PVP_DOLL_SKILL`](../client-to-server/0x0274.md) 成功回执 `0x00D0CD40` 读两个 `u32`，第二项在 `0x00D0CD6E` 走同一 setter。

**ClientStatic / ContentStatic**。控偶 HUD 在 `0x00C72BBC` 据该值显示准备态技能持续时间，`0x00C72CE6` 计算条宽。技能入口 `0x00C74865` 检查计量为正，未充能使用 DSTR `0xAD7E`，提示先取得地图 Buff。`0x00C74D12` 清零。dev 有控偶资源，活动门和模式 7 见 [NOTI `0x01DC`](NOTI-0x01DC.md)。

**ServerS4A21 / CurrentImplementation**。dev 有时空裂隙 2007、夺金 2011 的任务入口及配置。参照端将同号用于两图计量，本次 A21 已证的目标为控偶对战，两图仍须独立核对。本地已获取的主线 `2c83ccebc` 未见控偶技能或计量通路。同号[幸运冒险家 CMD](../client-to-server/0x022D.md) 独立。
