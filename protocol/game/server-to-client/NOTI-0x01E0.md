# NOTI `0x01E0` `MONSTER_MOVE_SYSTEM`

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
| Type | `0x01E0` | 同上 |
| 名称 | `MONSTER_MOVE_SYSTEM` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 23   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xd]` |
| 1 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x38]` |
| 3 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x2c]` |
| 7 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x28]` |
| 9 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x24]` |
| 13 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x20]` |
| 17 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |
| 21 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x18]` |
| 22 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x17]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00A47650` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01E0）

**ClientStatic / Confirmed**。A21 RVA `0x00A47650` 读 `u8 count` 和 `count × 22B` 记录，`0x00A477DE` 进入 `CNRDObjectMoveSystem` 队列。更新经 `0x02315BDB → 0x00A47E20 → 0x00A47B90`，在当前地图与对象层存在时按 `u16` 怪物 UID 查找。首次见到的 UID 经 `0x00A47C9D` 创建怪物，`0x00A47CF9` 加入房间，已有对象经 `0x00A47DA8` 重新加入。方向 5 使用 XYZ，其他分支使用房间入口。

**ClientStatic / High**。ActionBehavior 312（RVA `0x0227EE20`）和 314（`0x0227EF30`）调用同管理器的 [C2S `0x0224`](../client-to-server/0x0224.md) 跨房上报。定位的客户端间路径 `0x01EF81D5 → 0x00A470B0` 负责从源房移除，目标房仍由本通知消费。

**ContentStatic / CurrentImplementation**。dev `dungeon/dungeon.lst` 登记拉古斯湖 3054、3056、3057。其脚本有 `[map move monster]`，示例 3054 的 61666 在 `monster/monster.lst` 指向本地矿车。待将脚本标签与原生动作、当前正常入场和服务端下发依次相连。本地已获取的主线 `5fdebb56d` 未接 `0x01E0/0x0224`，暂保留待取证。同号 [CMD `0x01E0`](../client-to-server/0x01E0.md) 属宠物任务。

**后续静态复核**。[CMD `0x0224` 的上报证据](../client-to-server/0x0224.md#a21-静态复核c2s-cmd-0x0224) 已确认拉古斯湖三个难度的起始房不在当前 dev 采用的地图索引内。起始房注册和脚本调用的两条缺口分别记录。
