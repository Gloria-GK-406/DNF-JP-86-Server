# NOTI `0x01AA` `SKILL_INIT`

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
| Type | `0x01AA` | 同上 |
| 名称 | `SKILL_INIT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：结构未知** — 静态分析无法得出字段边界。

原因：handler 的取字段调用进入了被打包/混淆的代码区，静态跟不下去。

本协议**没有可用的字段表**。上面的原因即其不可知的成因；
要取得布局，需要运行时手段（断点、真实样本）而非更多静态分析。

静态跟不下去的调用目标：`0x0539F153`

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D61B40` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01AA）

**ClientStatic / Confirmed**。RVA `0x00D88F98–0x00D88FA6` 注册 `0x00D61B40`。入口解码本地 RVA `0x02E46CC0` 的固定韩文，意为 SP、TP、QP 重置改为免费，所以已将这些点数全部初始化。经 `0x01F04C70` 打开系统窗 `0x209`，`0x00D61B60` 返回。机器区的不透明目标是弹窗跳板。无正文读取或技能状态写回，线长待原帧。

**CurrentImplementation / ClientVerified**。本服常规退点 [CMD `0x001D`](../client-to-server/0x001D.md#L166) 已处理遗忘河之水，并有最后一瓶重置后即时清槽的实机记录。重登技能状态用 NOTI `0x0013`。常规退点、首次转职及改版公告各有独立职责，未见现行该 NOTI 生产者或原帧。

登记 A21 RVA 镜像基址 `0x00400000`，SHA-256 `aaae24216e0e260afa528445775e767d104f658fd68fdad21ec7bb601b9c8a3d`。
