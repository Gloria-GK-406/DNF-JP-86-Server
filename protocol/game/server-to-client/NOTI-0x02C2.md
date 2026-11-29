# NOTI `0x02C2` `EVENT_DNFTREND_ALL_REWARD_STATE`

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
| Type | `0x02C2` | 同上 |
| 名称 | `CASH_SHOP_PURCHASE_LIMIT_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 2 + n×8   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 2]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| &nbsp;&nbsp;↳&nbsp;4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D63020` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02C2）

**ClientStatic / Confirmed**。RVA `0x00D89537` 登记 `0x00D63020`，读取 `u8 resetGroup + u8 n + n × (u32 productId, u32 countValue)`，正文 `2+8n`。`0x00722C60` 清两张商品表中匹配分组的计数，空表也清，`0x0072A530` 按商品号查表 `+0xE44/+0xEF8`、写条目 `+0x1C`。回调只更新商品表。既有静态资料称剩余购买量，本轮确认计数覆盖，实际显示口径待样本差分。

**ContentStatic / High**。商城解析器 RVA `0x0271FFAF → 0x02722BC3` 把 `[purchasing limit]` 四整数行写入同一商品表。dev 原生加载的 `Etc/CeraShop.etc` 与 `Etc/MileageShop_chn.etc` 均无该分节，加载位分别为 `0x0074762C/0x0074768A`。旁路 `etc/(r)cerashop.etc` 有七条，但未见本原生加载链引用。

**CurrentImplementation**。已获取主线 `38c407fb8` 的商城账号限制沿 [NOTI `0x0344`](NOTI-0x0344.md) 同步限制 ID、结束时间与购买标记，NPC 商店另有计数。本号属于限量商品目录条件，主线未发，ServerS4A21 仅有枚举。同号 [CMD `0x02C2`](../client-to-server/0x02C2.md) 是独立入场。
