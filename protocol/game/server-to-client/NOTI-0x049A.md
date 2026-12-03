# NOTI `0x049A` `ACCOUNT_DUNGEON_INOUT_COUNT`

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
| Type | `0x049A` | 同上 |
| 名称 | `ACCOUNT_DUNGEON_INOUT_COUNT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 5   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| 4 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D63260` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x049A）

**ClientStatic / Confirmed**。RVA `0x00D89575–0x00D89583` 注册 `0x00D63260`，固定 `u32 dungeonId + u8 remainingEntries` 共 5 字节。`0x00CCD290` 按号插入或覆盖绝对余量，`0x00351C1C` 查询以 DSTR `0xA684` 显示剩余次数，资格检查亦查同一表。正常选图将同一副本 ID 交 [CMD 0x000F](../client-to-server/0x000F.md)。两份登记镜像指令一致。

**ClientStatic / ContentStatic**。`0x02642DCA–0x02642E06` 解析 NPC `[account dungeon incount display]`，`0x015AAC8F–0x015AAC95` 投影实例，`0x01351761–0x01351800` 查同表。两套账号配置均列 `8014/8015/8016/6001/6003/6004/3524`，普通 NPC 索引均有 `207→3524` 异次元攻坚战与 `1125→6004` 史诗之路破碎森林，日文索引未定位该标签。

**CurrentImplementation**。已获取主线 `8cdeef153` 未接。选角 02C1、一般配额 0227 已有独立投影，0432 写另一角色状态。ServerS4A21 与第三方同版只见枚举，归档未定位本号实帧。

## #504 勇士酷跑余次候选

**ClientStatic / ContentStatic**。账号次数配置含 DGN6001，已确认 `runninggameevent.evt` 的 `[enter dungeon index]` 同为 6001。普通 WDM 中未找到 DGN6001，两个专用 NPC 的入口通过 `[enter yundy run]` 声明。配置成员身份还不足以证明该菜单消费 `0x049A` 的余额。等待有入口的选角、点击和跨次样本。

**Upstream / Unknown**。ServerS4A21 `5ea893b60` 和第三方 v3.3 另列 NOTI `0x04A2` `YUNDY_DUNGEON_INCOUNT`，当前 A21 的 NOTI 注册普查无该项。相同数字的 [CMD `0x04A2`](../client-to-server/0x04A2.md) 用于图像资源优化。依实际方向和样本确定次数投影，玩家路径见 [#504](../../../Document/tasks/a21-activity-504/README.md)。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
