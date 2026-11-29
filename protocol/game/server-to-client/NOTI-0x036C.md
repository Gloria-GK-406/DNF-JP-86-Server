# NOTI `0x036C` `WEDDING_INVITED_GUESTS`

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
| Type | `0x036C` | 同上 |
| 名称 | `MISS_TITLE` | upstream NotiPacketType |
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
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00EF7800` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x036C）

**ClientStatic / Confirmed**。RVA `0x00EF78E0–0x00EF78F3` 登记。`0x00EF7808` 只读一个 16 位小端值，`0x00EF780D` 符号扩展。`0x00EF7750` 将它作为楼层上界，从第 1 层逐项查映射。存在映射且称号成就已载入时，经 `0x00EF77CE/0x00EF77E2 → 0x00A53B80` 触发共享 [CMD 0x01A1](../client-to-server/0x01A1.md)，观察到的增量参数为 `(1,0,0)`，实际进度按服务器通关事实核对。本回调不直接开窗、删称号或改库存。两份登记镜像一致。

**ContentStatic / Confirmed**。`0x00EF799F` 定位 `etc/TowerOfDespair.etc`，`0x00EF7B16–0x00EF7BAC` 读取 `[each layer matching dungeon]` 并以楼层存三元组的第三项。dev 和 upstream 的 100 层有 49 个对应称号条件 `6600–6648`。两套任务和称号簿资源均定位到绝望之塔分类。

**CurrentImplementation**。已获取主线 `c17afb271` 读取楼层映射并推进真实通关层数。已核称号条件 `[condition under clear]` 子型 6 仅两项，如 `11008 -1`，现行通用规则要求三项。已接 01A1 权威事实校对，无本通知或按已有通关层数补记的接线。ServerS4A21 与第三方同版只见枚举，归档未定位实帧。
