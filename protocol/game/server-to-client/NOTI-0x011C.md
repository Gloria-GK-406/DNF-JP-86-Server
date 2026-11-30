# NOTI `0x011C` `SELECT_ROUTING`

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
| Type | `0x011C` | 同上 |
| 名称 | `SELECT_ROUTING` | upstream NotiPacketType |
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
| handler 入口 | `0x00D616E0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x011C）

**ClientStatic / Confirmed**。接收器 RVA `0x00D616E0` 在 `0x00D616EF` 读取 `u32 itemIndex`。RVA `0x00D61708` 调窗口 `0x18B`，工厂 `0x01FC219E` 进入构造器 `0x0206A1F0`，窗口打开方法 `0x0206A6E0` 在 `0x0206A72C` 将该值交给 `ItemFactory::createItem` 创建预览。工厂自身日志称参数为 `item index`。构造链加载 `UI/EpicRouting/Dot.ani` 和 `interface/newstyle/windows/EpicRuting.img`。静态只消费 4 字节，线上正文长度待原帧。

**ClientStatic / Confirmed**。两控件在 RVA `0x020685E0` 所在路径发送 [CMD `0x012C`](../client-to-server/0x012C.md) 的单字节选择值 `0` 或 `1`。RVA `0x02068700` 所在路径到时也发送 `1`。相邻 [NOTI `0x011D`](NOTI-0x011D.md) 可关闭该窗或进入结果态，具体结果布局和实际按钮行为另证。

**CurrentImplementation / Unknown**。本服 `d949b066c` 的 [组队拾取](../../../Server/src/Dfo.Server.Protocol/Game/GroundPickup/GameGetItemCommandHandler.Pickup.cs#L85) 将物品给请求者并经 NOTI `0x0027` 通知队友，史诗碎片附带图鉴同步，翻牌另用 CMD `0x0046/0x0047`。本通知与对应选择尚未接入，也未查到可归属的历史原帧。游戏内掉落资格、提示阶段、收件范围和实际结算归属须核原生场景。

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。
