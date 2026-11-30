# NOTI `0x01DD` `GENERATE_ITEMBOX`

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
| Type | `0x01DD` | 同上 |
| 名称 | `GENERATE_ITEMBOX` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 18   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |
| 4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x18]` |
| 8 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| 10 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |
| 12 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| 14 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| 16 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 4]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D63CA0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01DD）

**ClientStatic / Confirmed**。A21 handler RVA `0x00D63CA0` 在模式判断前读 18B，依次为 `u32 id/u32 po_index/u16 mapX/u16 mapY/u16 x/u16 y/u16 z`。`0x00D63E01` 引用的 `GENERATE_ITEMOBJECT` 日志逐项给出字段名，`0x00D63E14` 使用 `NOTIFUNC_ENUM_NOTIPACKET_GENERATE_ITEMBOX`。`po_index` 传入被动对象工厂 `0x017B3B60`，对象连同 `id` 交给 `CNRDObjectManager::addObject`（`0x0151E450`），局部坐标在 `0x00D63DD5` 传给虚表 `+0xAC`。

**ClientStatic / Confirmed**。`0x00D63D01` 调 `0x0166BA40`。控偶门开启且房间模式 7 时，`0x00D63D0A → 0x0123D490 → vtable +0x1E0` 取得与 [NOTI `0x01DC`](NOTI-0x01DC.md) 相同的战斗房对象管理器。否则 `0x00D63D24` 由全局指针 VA `0x03A5C9B0` 取得地下城对象，`0x00D63D4B` 用 `0x013205D0(mapX,mapY)` 确定目标格的对象管理器。[START_MAP](NOTI-0x001D.md) 在 RVA `0x00D58BE1/0x00D58E57/0x00D5930F` 调同一地图格选择器。

**ContentStatic / CurrentImplementation**。dev 保留控偶玩法资源。本地已获取的主线 `5fdebb56d` 未见该 NOTI 发送，ServerS4A21 仅有枚举。普通物品由进图 `0x001D` 或击杀 `0x0026` 投影，拾取走 `CMD 0x002B / NOTI 0x0027`。当前尚未证明哪种控偶或地下城玩家操作会令原服发送本号。
