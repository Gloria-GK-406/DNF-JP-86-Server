# NOTI `0x02E9` `EPIC_PIECE_EXCHANGE_METERIAL_LIST`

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

**ContentStatic / Confirmed**。[两份实读 PVF](NOTI-0x02E8.md) 的 `Etc/EpicPieceShop.etc` 均配置五种候选，同类三种及普通两种，每种需求 10，目标产出 5。换料收费 `100000`，可换五次。日服 Act17 玩法图显示武器目标的三格武器、两格防具示例，换料确认明示十万金币，成交确认和完成图均显示目标碎片五片。[日服 Act17 玩法图](https://arad.nexon.co.jp/campaign/2016april_other.aspx)

**Reference / Unknown**。第三方 S4A21 v3.3 的 `EpicPieceShopMaterialPlanner.Generate/Group` 将候选限于同最低等级，分武器、防具、首饰、特殊装备四组，并优先抽取余额足够的碎片。第三方选目标或换料的成功回执后发本通知，第二字段填所需量。日服 2017-05-31 公告记载候选条件曾修改，韩服 2016 年公告将同类三种加随机两种改为五种随机。日服 A21 的精确分组、等级范围及余额优先级仍待取证。[日服后续改版](https://arad.nexon.co.jp/news/update_view.aspx?no=8177) · [韩服不同版本的候选变更](https://df.nexon.com/community/news/update/439596)

**CurrentImplementation**。基线 `d51f0f5b3` 尚未发本通知。配合 [NOTI `0x02E8`](NOTI-0x02E8.md) 取自然出场、首次列表、付费换料和重开时序，并核对第二字段的实帧值。

**CurrentImplementation**。正式实现首次选定目标与成功付费换料后发五行材料列表。采样服五行列表在 A21 显示并可用于成交。候选池由 JP86 配置规则决定，原服算法待取证。 [隔离实机记录](../../../Document/tasks/epic-piece-exchange-36/Playtest.md) [JP86 服务端配置与验收](../../../Document/tasks/epic-piece-exchange-36/TaskContract.md)
