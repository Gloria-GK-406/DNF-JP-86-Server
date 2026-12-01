# NOTI `0x03E9` `SAO_CURRENT_FLOOR`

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
| Type | `0x03E9` | 同上 |
| 名称 | `SAO_CURRENT_FLOOR` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 8   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x414]` |
| 4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x414]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D84200` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态读取和状态更新

**ClientStatic / Confirmed。** `ClientEvidence/binaries/DNF.unpacked-b1-debug-ca7eca4e.exe`，
SHA-256 `CA7ECA4E7A3701B7FC8E259115AEB28502778A33DF73EED3D501DDEEAE388D14`。
VA `0x01184242/4E` 依次读取两个 `u32`，日志按相同顺序标为 `TryRound`、`TryFloor`。
当前 DGN 的 SAO 标志通过 `0x01102DC0` 控制通关公告分支。公告把 `TryFloor=1` 显示为 100，
其余显示 `TryFloor-1`。两条分支均汇入 `0x0118436F`，SAO 状态对象存在时写入 `+0x1D0/+0x1D4`。
选图对象存在时，第二个数经 `0x011843CC → 0x02714AF0` 刷新三位层数。
[入口与既有静态证据](../../../Document/SaoTowerEntrance-20261014.md)

## 当前实现与实机边界

**CurrentImplementation。** 选角登录、打开选图与首通事件提交后会产生 8 字节投影。
第一字段映射本服共享轮次（初值 1），第二字段映射下一挑战层（1–100），第 100 层通关后回 1。
首通投影只发给获奖队伍。已切到另一局时省略该层数投影，库存变化仍照常同步。
[一期实现](../../../Document/SaoTowerCore-20261015.md)

**ClientVerified（本服单人首层）**。2026-12-01 玩家确认第 1 层通关后选图显示第 2 层，隔离库的下一挑战层为 2。
[实机和资产对账](../../../Document/tasks/a21-followup-159/evidence.md#2026-12-01-单人首层基线实机)

**Unknown。** 原服 `TryRound` 的起点、单位与完整发送时机仍待确认。SAO 原生双向帧及回卷后的实机显示尚缺。
[取样步骤](../../../Document/tasks/a21-followup-159/evidence.md#待实机)
