# NOTI `0x02E7` `NPC_FAVOR_POINT_INFO`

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
| Type | `0x02E7` | 同上 |
| 名称 | `NPC_FAVOR_POINT_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1 + n×12   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xe]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xd]` |
| &nbsp;&nbsp;↳&nbsp;4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |
| &nbsp;&nbsp;↳&nbsp;8 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xf]` |
| &nbsp;&nbsp;↳&nbsp;9 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xd]` |
| &nbsp;&nbsp;↳&nbsp;10 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x11]` |
| &nbsp;&nbsp;↳&nbsp;11 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x11]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D64480` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02E7）

**ClientStatic / Confirmed**。RVA `0x00D64480` 先清角色的好感表和关联显示状态，再读 `u8 n`。每项为 `u32 npcId + u32 points + u8 usedGifts + u8 colorCount + colorCount × (u8 part,u8 palette)`，总长 `1+Σ(10+2×colorCount)`。选角成功另有相同清理，通知是当前角色整表。接收无地区字段，空表有效。

**ClientStatic / ContentStatic**。VA `0x01164567` 将颜色写记录 `+5+part`，`0x00555AE0` 读取四部位，`0x005568AB → 0x00556F60` 渲染遮罩，dev 的 `[npc color map]` 定义 0–47 号色。菜单检查 NPC 能力与角色等级，外观染色再检查好感阶段至少为 2，并开 `0x1F6`。 [CMD `0x032A`](../client-to-server/0x032A.md) 的操作 `1` 更新颜色和窗口，操作 `0` 负责赠礼。 [NOTI `0x00C2`](NOTI-0x00C2.md) 是旧面板独立表。

**CurrentImplementation / ClientVerified**。已获取主线包含 [PR #423](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/423)，PvE 选角 town-ready 向本人发有效 NPC 好感与当日赠礼次数，颜色数固定零。隔离 [验收](https://github.com/Gloria-GK-406/DNF-JP-86-Server/blob/e1afc1860/Document/tasks/a21-issue-420/user-test.md) 确认重登后好感称名颜色、专属台词和赠礼上限提示。NPC 外观染色仍待实现及独立线证，参照 ServerS4A21 的现有送礼仅同号回执和库存更新。

## 待实机补全

- [ ] 从兼容参考会话取得内层计数非零的样本，核对内层状态含义、长度和发帧时机。

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
