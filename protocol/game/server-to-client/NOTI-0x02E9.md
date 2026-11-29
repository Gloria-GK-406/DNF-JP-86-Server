# NOTI `0x02E9` `PERSONAL_INFO`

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
| Type | `0x02E9` | 同上 |
| 名称 | `EPIC_PIECE_EXCHANGE_METERIAL_LIST` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1 + n×8   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xd]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x18]` |
| &nbsp;&nbsp;↳&nbsp;4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x18]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x000CCFC0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02E9）

**ClientStatic / Confirmed**。RVA `0x000CD266` 登记，`0x000CCFF3` 读 `u8 n`，`0x000CD01A/0x000CD023` 每行读两个 `u32`，共 `1+8n` 字节，五行为 41 字节。`0x000CD094` 只缓存首个碎片 ID，第二项入临时变量后不再消费。`0x000CD115–0x000CD13E` 重排五格，`0x000CD153–0x000CD16C` 刷新已有兑换窗 `0x362`。窗口从图鉴模型查持有量并以固定 10 展示需求，余额另由 [NOTI `0x0465`](NOTI-0x0465.md) 更新。目标保存在窗口采用的本地状态。

**ContentStatic / Reference**。dev `Etc/EpicPieceShop.etc` 配五种候选，同类三种及普通两种，每种需求 10，目标产出 5。换料收费 `100000`，可换五次。第三方 S4A21 v3.3 在选目标或换料的成功回执后发本通知，以第二字段写所需量，其候选筛选算法属于参照。ServerS4A21 仅见本号枚举。

**CurrentImplementation**。已获取主线 `c17afb271` 未发本通知。普通金币商店和图鉴制作各有自己的路径。 [NOTI `0x02E8`](NOTI-0x02E8.md) 已闭合碎片商人生成消费，实际日服出场、列表参数和两种刷新时序仍待 #36 的正常流程记录。
