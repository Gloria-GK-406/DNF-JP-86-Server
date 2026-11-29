# NOTI `0x02AC` `PVP_CLEAR_COMBOMISSION_LIST`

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
| Type | `0x02AC` | 同上 |
| 名称 | `PVP_CLEAR_COMBOMISSION_LIST` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 3 + n×1   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 2]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 3]` |
| 2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x021CEF90` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02AC）

**ClientStatic / Confirmed**。RVA `0x021D3A65` 注册 `0x021CEF90`。入口先清已完成课题集合，读 `u8 present`，零时结束，消费 1 字节。非零且角色存在时读 `u8 job`，匹配当前职业才读 `u8 n + n × u8 课题索引`，完整分支 `3+n` 字节。集合去重，职业不符只消费头两项。真实推送和标志值待线证。

**ClientStatic / Confirmed**。 [CMD `0x019B`](../client-to-server/0x019B.md) 在发送前查同一集合，跳过已经完成的课题。成功回执新增索引后若恰达 12 项，经 `0x021CF0C0` 入队隐藏任务提示，绘制用 `Interface2/PvP02/Mission/Mission.img`。本列表通知只覆盖集合，无即时弹窗或发奖读取。 [CMD `0x0249`](../client-to-server/0x0249.md) 同用结算组件，记录受模式判定约束的最高分，和课题索引各走各的状态。

**ContentStatic / CurrentImplementation**。dev `pvp_mission/mission.lst` 的 `551–563` 分职业配置「连击达人！」，要求索引 `0–11`，奖励配置 400 胜利徽章。已获取主线 `20673b082` 有 CH60 模式 6 进退记录，尚无原生连招页、课题与本通知接线。 [NOTI `0x0143`](NOTI-0x0143.md) 为独立决斗今日任务，ServerS4A21 对本号仅有枚举。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
