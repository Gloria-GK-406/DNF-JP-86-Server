# NOTI `0x020F` `UPGRADE_ROOM_MASTER_MESSAGE`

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
| Type | `0x020F` | 同上 |
| 名称 | `UPGRADE_ROOM_MASTER_MESSAGE` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：结构未知** — 静态分析无法得出字段边界。

原因：handler 的取字段调用进入了被打包/混淆的代码区，静态跟不下去。

本协议**没有可用的字段表**。上面的原因即其不可知的成因；
要取得布局，需要运行时手段（断点、真实样本）而非更多静态分析。

静态跟不下去的调用目标：`0x05800213`、`0x05902F66`

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00E32060` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x020F）

**ClientStatic / Confirmed**。A21 NOTI 注册 RVA `0x00E32E5D–0x00E32E6F` 绑 `0x00E32060`。`0x00E3209C → 0x0234FCB0 → 0x0234FC10` 仅读 `dstr`，正常非空读取条件为 `1 ≤ N < 0x104`。RVA `0x00E320A4–0x00E320B4` 依管理器 `+0x2C` 查当前房，命中才覆盖 `room+0x18`，与[房间详情](NOTI-0x0200.md) 用同一字段。长度零由 `0x0002AD41–0x0002AD64` 清掉旧字符串。

**ClientStatic / Confirmed**。窗口更新 `0x00E3726A → 0x00E35A30` 的旁观分支 `0x00E35AF7–0x00E35B19` 把缓存标题交给 `window+0x228`。房主分支从控件取文本，经 `0x00E311F2–0x00E31225` 发 [CMD `0x0250`](../client-to-server/0x0250.md)。通知只更新缓存，实际刷新时点待证。

**ServerS4A21 / CurrentImplementation**。参照端接受房主提交的 1–80 字节有效标题，先回执再向房主及同房观众广播。本地已获取的主线 `2c83ccebc` 未见直播房接线，日服实际受众、画面刷新和清空策略待原生记录。
