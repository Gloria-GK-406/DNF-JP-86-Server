# NOTI `0x025F` `RECENT_FRIEND_LOGIN_INFO`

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
| Type | `0x025F` | 同上 |
| 名称 | `RECENT_FRIEND_LOGIN_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 4 + n×3   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x250]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x249]` |
| &nbsp;&nbsp;↳&nbsp;1 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x254]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x020112E0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x025F）

**ClientStatic / Confirmed**。handler VA `0x024112E0` 对应上表 RVA `0x020112E0`。代码在 VA `0x0241131C` 读 `u32 count`，循环经 `0x0241134F/0x0241137C/0x0241138E` 读 `u8 serverGroup + dstr name + u16 channel`。正常非空名字是 `1–255` 字节，带 `u32` 长度。空表 4 字节，正常总长 `4 + Σ(7 + nameByteLength)`。VA `0x02411444` 的客户端日志逐项写明 `server/name/channel`。VA `0x0108D740` 按服务器组和名字在 `RecentPartnerManager` 查既有行，VA `0x0108D813` 写 `+0x54`，未命中跳过。

**ClientStatic / Confirmed**。资源字符串 `33086`「直近の仲間」、`36349`「状態」对应 `TodayPartner.cpp` 窗口 `0x09`。命中名单行后，VA `0x0108D81F` 检查窗口是否打开，打开时在 `0x0108D82E` 触发重绘。状态绘制 VA `0x02413D35 → 0x02410C20` 优先使用本地已知角色图标，其余按无符号 `u16` 频道号绘制。频道为 0 时无频道数字，原生离线是否始终发送 0 仍待抓包。

**ClientStatic / Confirmed**。开窗发空体 [CMD `0x02A3`](../client-to-server/0x02A3.md)，同号成功应答重建名单并写入同玩时间。提前到达的通知无法为尚未创建的条目补频道。已知角色可能走本地图标分支，验收时需同时核对报文字段与 UI。

**CurrentImplementation**。核对远端主线 `4fe47b35b`，本通知尚未接入。普通好友用 [NOTI `0x0111`](NOTI-0x0111.md) 和 [NOTI `0x0112`](NOTI-0x0112.md) 与独立管理对象。ServerS4A21、旧 86JP、第三方 S4A21 v3.3 对本通知仅有枚举。现有归档中未找到可确认为本 NOTI 的样本。游戏服何时发送、是否在开窗时补发，以及上线、换频道、回选、正常下线或断线如何改变帧序和字段为 **Unknown**。[#60 任务契约与待实机取证](../../../Document/tasks/a21-followup-60/TaskContract.md)
