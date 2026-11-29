# NOTI `0x00E8` `LOCK_IN_SERIA_ROOM_MESSAGE`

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
| Type | `0x00E8` | 同上 |
| 名称 | `LOCK_IN_SERIA_ROOM_MESSAGE` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：结构未知** — 静态分析无法得出字段边界。

原因：handler 的取字段调用进入了被打包/混淆的代码区，静态跟不下去。

本协议**没有可用的字段表**。上面的原因即其不可知的成因；
要取得布局，需要运行时手段（断点、真实样本）而非更多静态分析。

静态跟不下去的调用目标：`0x0581A3BD`、`0x0585D2F7`

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D8A430` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00E8）

**ClientStatic / Confirmed**。RVA `0x00D9AC95–0x00D9ACA3` 注册接收器 `0x00D8A430–0x00D8A45F`。它查询本地字符串 `70352`，通过客户端聊天对象发类型 `0x1A` 的消息后返回。此链未发现包体读取、弹窗或房间状态写入。解码日文资源 `Document/dstr_res_68_plain.bin` 的 `0xCBFC6` 有「セリア部屋から出られない状態なのでその行動をする事ができません。」。该资源 SHA-256 为 `096468298dea19b7bdeaaee15bd428743426e741062ed216b48f8670c51d8e15`。

**CurrentImplementation / Unknown**。普通登录落点由 PVF `[gate]` 提供，通常出门换区由 [CMD `0x0024`](../client-to-server/0x0024.md#L106) 及 NOTI `0x0017`、`0x0018` 完成。在 `d949b066c` 中，频道、婚房、公会基地通行拒绝经原地定位及 `GameServerNoticeMessage`，未找到 `0x00E8` 接线或发出点。日服房间限制的触发、解除、开放范围及线上正文长度仍待证，归档未找到同族原帧。

登记 b1 完整镜像基址 `0x00400000`，SHA-256 `e5a34bbfcf5f7da99a71cbe6c4a7d10dd8ed700c68059f2c7ddafa3f141c0ee8`。
