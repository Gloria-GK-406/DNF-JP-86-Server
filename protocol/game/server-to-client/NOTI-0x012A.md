# NOTI `0x012A` `DUNGEON_INOUT_MESSAGE`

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
| Type | `0x012A` | 同上 |
| 名称 | `DUNGEON_INOUT_MESSAGE` | upstream NotiPacketType |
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
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 4 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D47830` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x012A）

**ClientStatic / Confirmed**。RVA `0x00D5FB2F–0x00D5FB3D` 注册接收器 `0x00D47830–0x00D478A3`。依次读小端 `u32 DungeonId`、`u8` 展示选择，固定消费 5 字节。选图模块存在时，选择值 `0` 经 `0x02318B90` 将 ID 加入隐藏列表，任一非零值经 `0x02317000` 移除该 ID 的隐藏项，其他选图条件仍照常生效。

**ClientStatic / Confirmed**。`CNSelectDungeonModule::addDisplayDungeon` RVA `0x02336B90` 的方法名和源文件字面位于 `0x031E67D8/0x031E6100`。RVA `0x0233738C` 恢复地下城 ID，`0x02337407–0x0233743A` 查同一隐藏表。命中跳到 `0x023375BF`，跳过展示记录追加。接收器未立即重建或发聊天，界面实际刷新时点待证。

**CurrentImplementation / Unknown**。主线 `b18a25f96` 选图发 `0x0005` 地下城进度及权限，部分活动另有入场时段校验，未接本通知。原生触发、收件范围及线上长度仍待原帧。

登记 A21 RVA 镜像基址 `0x00400000`，所核窗口在 SHA-256 `52a9d002eb15ab6301069a954d84b77a122b9b6928f8886a1b0653054428ac72` 与 `aaae24216e0e260afa528445775e767d104f658fd68fdad21ec7bb601b9c8a3d` 两份一致。
