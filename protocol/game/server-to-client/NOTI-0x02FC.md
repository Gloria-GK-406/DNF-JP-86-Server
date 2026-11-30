# NOTI `0x02FC` `EVENT_LOGIN_AND_GIFT`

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
| Type | `0x02FC` | 同上 |
| 名称 | `ANCIENT_GATE_VALUE` | upstream NotiPacketType |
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
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D68E80` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02FC）

**ClientStatic / Confirmed**。RVA `0x00D8958F–0x00D89596` 注册，`0x00D68E91` 只读一个小端 dword，正文固定 4 字节。五个本地分支均写 `VA 0x03A5CEC8/CC`。`0x01F0FB25–0x01F0FBC9` 用值改变选图狮子图标，`0x01F0FF6D–0x01F100D4` 达引导阈值时显示不超过 100 的百分比。DSTR `31374/31375` 将门写作「古代の扉」，提示队伍通关增加关注、提高下次遇门机会。该显示值与实际概率的关系待证。关联指令已在两份登记 A21 镜像复核。

**ClientStatic / Confirmed**。[NOTI 0x001B](NOTI-0x001B.md) 正文偏移 4 于 `0x00D90358` 写同一值。[NOTI 0x0023](NOTI-0x0023.md) 结算 22 字节尾段第二个 dword 于 `0x00D5DDB9` 读取后也写同一值。两个位置前一个 dword 同步独立的 [深渊状态 0x00CF](NOTI-0x00CF.md)。

**ContentStatic / Confirmed**。dev 和 upstream 的 `etc/ancientgate.etc` 均有上下限 1/100、基础增量 5、引导线 83 和 28 个普通及魂远古地图 ID。dev 的王的遗迹 `5040` 与魂·王的遗迹 `5047` 均在 `(2,0)` 声明门房，分别映射 `55809/55810`，两房均摆放 `140306`，索引指向 `ActionObject/AncientGate/Gate1_front.obj`。

**CurrentImplementation**。已获取主线 `c17afb271` 的选图、结算都在深渊值后固定写零，无本通知接线。此机制与 [远古每日挑战 #144](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/144)、[普通地图和难度 #102](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/102)、[深渊 #79](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/79) 分开。ServerS4A21 仅见本通知枚举，归档未定位本通知实帧。
