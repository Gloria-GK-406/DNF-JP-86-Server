# NOTI `0x01DC` `GET_ITEMBOX`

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
| Type | `0x01DC` | 同上 |
| 名称 | `GET_ITEMBOX` | upstream NotiPacketType |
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
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D61BF0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01DC）

**ClientStatic / Confirmed**。A21 NOTI 入口 RVA `0x00D61BF0` 在 `0x00D61BF8` 读 `u32` 场景 UID。门控 `0x0166BA40` 要求活动开关 `0x92` 启用且当前决斗房 `+0x8C == 7`，同一门控在 `0x02301EE9` 选择 `STATE_PREPARE_DOLLMODE`。门通过后 `0x00D61C36` 按类型 `0x821` 和 UID 查找战斗房对象，`0x00D61C4B` 对命中对象调用虚表 `+0x234(1)`，未命中则记 `GENERATE_ITEMOBJECT` 的 UID 不存在日志。

**ClientStatic / High**。[NOTI `0x01DD`](NOTI-0x01DD.md) 在该模式将同类场景对象登记到同一管理器。PVF 被动对象工厂的 `0x01801090/0x01802790` 有设类型 `0x821` 的分支。[CMD `0x0208`](../client-to-server/0x0208.md) 两构包点均调用对象虚表 `+0x4C` 取回 `u32` UID，本通知自身无奖励或背包字段。具体子类副作用和到账顺序待证。

**ContentStatic / CurrentImplementation**。dev 保留控偶 UI、`etc/pvpdolls.etc` 和相关道具 `10088165`。[决斗系统总览](../../../Document/tasks/pvp-duel/PK系统总览.md#L49) 记录模式选择界面无控偶条目。本地已获取的主线 `5fdebb56d` 未见本号。普通地面拾取用 CMD `0x002B` 与 NOTI `0x0027` 的另一对象类型和 `u16` 掉落编号。同号 [CMD `0x01DC`](../client-to-server/0x01DC.md) 独立用于图片通讯。
