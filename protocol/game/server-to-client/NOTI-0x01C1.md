# NOTI `0x01C1` `CHARAC_QUEST_PIECE`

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
| Type | `0x01C1` | 同上 |
| 名称 | `CHARAC_QUEST_PIECE` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D61CA0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01C1）

**ClientStatic / Confirmed**。注册 RVA `0x00D8903E`，处理器 `0x00D61CA0` 读 `u8`，经 `0x01432F90` 零扩展覆盖本角色 `[this+0x5FC4]`，再调 `0x0146B5F0` 刷新属性。[USERINFO subtype 1](NOTI-0x0002.md) 在 RVA `0x00FE65FC` 读同一字节，`0x00FE6612`、`0x00FE6619` 调相同 setter 和刷新函数。以上为 RVA，基址 `0x00400000`。

**ClientStatic + PVF / Confirmed**。刷新仅用于职业 9/10（黑暗武士、缔造者），本地模式 4 跳过。RVA `0x00C83C27/39` 加载 `n_Quest/questParameter.etc`，`0x0275C2E0` 解析 `[piece reward]`，`0x0275BBC8` 筛选不高于当前碎片值的阈值，`0x0275BD3F` 合并同项属性。dev PVF 的 1–15 碎片奖励涵盖物理／魔法攻防与攻击、移动、施放速度，`etc/questpiece.etc` 配有 `[TimeDiskSideCount]` 和任务 ID 映射。

**CurrentImplementation / High**。本地已获取的主线 `9412ff7c4` 在 `StateSynchronizationPayloadCodec.Entry.cs` 的 USERINFO 初始化中固定写 `0x6F`，超过 dev PVF 所有阈值。现行服务端有初始投影，缺少真实角色进度及独立更新。原服何时随任务提交或补发这个通知仍待取证。
