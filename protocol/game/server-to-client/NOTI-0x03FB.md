# NOTI `0x03FB` `SKILL_INDEX`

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
| Type | `0x03FB` | 同上 |
| 名称 | `SKILL_INDEX` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1 + n×6   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x2d]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x2f]` |
| &nbsp;&nbsp;↳&nbsp;1 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x38]` |
| &nbsp;&nbsp;↳&nbsp;3 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x34]` |
| &nbsp;&nbsp;↳&nbsp;5 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x2e]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D97B10` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x03FB）

**ClientStatic / Confirmed**。RVA `0x00D9B109–0x00D9B117` 登记 `0x00D97B10`。正常正文 `u8 groupCount + groupCount × (u8 groupKey,u16 entryCount,entryCount × (u16 entryKey,u8 flag))`，共 `1 + Σ(3+3×entryCount)`。`0x00D97BED–0x00D97C14` 仅将非零标志的双键加入去重集合，两份登记镜像一致。

**ClientStatic / CurrentImplementation**。`0x00D97C50 → 0x0231E250 → 0x023179C0` 全量交换到 `CNSelectDungeonModule +0x60`，零组清集合，无模块则读后释放。`0x0233770C–0x0233774D` 初始化同一成员。尚未定位读表表现，PVF 通用选图资源无法对出该字段。普通 [0x001D](../client-to-server/0x001D.md) 与 [0x03B9](../client-to-server/0x03B9.md) 自有路径。已获取主线 `c17afb271` 未接，ServerS4A21 与第三方同版只见枚举，归档未定位实帧。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
