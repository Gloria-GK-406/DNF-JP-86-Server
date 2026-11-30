# NOTI `0x036E` `COUPLE_ROOM`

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
| Type | `0x036E` | 同上 |
| 名称 | `SUCCESS_CHAMPION_BREAK_SYSTEM` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：结构未知** — 静态分析无法得出字段边界。

原因：handler 的取字段调用进入了被打包/混淆的代码区，静态跟不下去。

本协议**没有可用的字段表**。上面的原因即其不可知的成因；
要取得布局，需要运行时手段（断点、真实样本）而非更多静态分析。

静态跟不下去的调用目标：`0x05800213`

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x008EF480` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x036E）

**ClientStatic / Confirmed**。RVA `0x008EF578–0x008EF593` 注册 `0x008EF480`，回调读零字节正文，在 `0x008EF4DB` 置本局成功位，经 `0x02443E10` 置小地图计量对象成功位。`0x00DF6878` 依据它切换显示。相关指令在两份登记镜像一致。

**ClientStatic / Confirmed**。[NOTI 0x001C](NOTI-0x001C.md) 在 `0x00D52C93–0x00D52CC5` 按副本取目标数、清状态，再读 `u8`，恰为 1 时开启。本位由 [NOTI 0x0023](NOTI-0x0023.md) 在 `0x00D5DF7A–0x00D5DFA2` 检查以设置结算状态，[CMD 0x0047](../client-to-server/0x0047.md) 的回执在 `0x00D052F6–0x00D05336` 另走特定翻牌显示。

**ContentStatic / CurrentImplementation**。两套 PVF 的 `etc/dungeonetc/championbreaksystem.etc` 相同，首组 78 个副本要求 10 个，含瘟疫之源 71 和昔日悲鸣 75。第二组寂静城 190–194 要求 6 个。均有翻牌参数、奖励索引和计量动画。已获取主线 `c17afb271` 的普通进图尾字段为零，已接的冠军击杀评分与本链分开。[NOTI 0x025B](NOTI-0x025B.md) 原生回调进入顺序副本管理器。ServerS4A21 仅枚举，归档未定位本通知实帧。
