# NOTI `0x02E8` `EPIC_PIECE_EXCHANGE_NPC`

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
| Type | `0x02E8` | 同上 |
| 名称 | `EPIC_PIECE_EXCHANGE_NPC` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D484F0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02E8）

**ClientStatic / Confirmed**。RVA `0x00D60049` 登记 `0x00D484F0`，`0x00D484FE` 唯一读 `u8`。日志名 `isEnableHellGbriel`。重置交易状态后零值不尝试生成，非零在 `0x000CD2F0` 进入生成。该路径检查地下城及地图对象，去重现有交换角色，在 `0x000CD3FD–0x000CD407` 读配置模板并登记地图实体。RVA `0x001175F0` 加载兑换窗 `0x362`，用户从图鉴选择目标碎片。

**ContentStatic / Confirmed**。dev `Etc/EpicPieceShop.etc` 的 `[npcIndex]` 为 `1130`，对应 `Gabriel_EpicPiece.npc` 的 `[epicpiece Trade]` 及 `[visible on dungeon clear]`。扫描 dev 导出的 14,475 张地图未在其封闭 NPC 段找到固定摆放。出场概率原值 `1`，提供与收取 `5/10`，候选种类 `5`，刷新费用 `100000` 与次数容量 `5`。服务端概率分母、适用地图及深渊条件仍未知。

**CurrentImplementation**。普通加百利金币商店有独立 `0x0117/0x0118`，已验 [CMD `0x0313`](../client-to-server/0x0313.md) 为图鉴制作。交换走 [CMD `0x032E`](../client-to-server/0x032E.md) 等独立链，已获取主线 `8bc0f5a7b` 未接本通知，ServerS4A21 仅有枚举。#36 保留交换，#71 仅作为深渊条件关联。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
