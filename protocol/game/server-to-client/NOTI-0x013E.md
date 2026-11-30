# NOTI `0x013E` `REGISTER_MATCH`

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
| Type | `0x013E` | 同上 |
| 名称 | `REGISTER_MATCH` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：结构未知** — 静态分析无法得出字段边界。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

本协议**没有可用的字段表**。上面的原因即其不可知的成因；
要取得布局，需要运行时手段（断点、真实样本）而非更多静态分析。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x02340A10` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x013E）

**ClientStatic / Confirmed**。RVA `0x023449D6` 注册接收器 `0x02340A10`。它取决斗对象并跳虚表 `+0x1CC`。该对象在 `0x0123CA0F` 保存，构造时在 `0x02305DF4` 安装 RVA `0x031E473C`，此槽实际指向 `0x02340AC0`。该方法自动发 [CMD `0x00C4`](../client-to-server/0x00C4.md)，已证请求有一个固定值为 `0` 的正文。所追 NOTI 路径未消费正文，实际通知线长待原帧。

**ClientStatic / High**。CMD `0x00C4` 回执入口 `0x00D19F60` 在错误 `0x0D` 时显示日文 `0x4B76`，提示切换到与决斗等级相符的频道。未找到独立赛事界面或现用综合队列键写入。旧通知与该请求的发布条件仍为 **Unknown**。

**WireCaptured / CurrentImplementation**。CH60、CH68、CH81 的归档分别有 898、1265、260 帧，均未见本 NOTI 或 CMD `0x00C4`。CH60 有 `0x0209` 申请 47 次、`0x020A` 取消 3 次，CH81 有 `0x0209` 申请 8 次，CH68 自由房未见两者。见[PvP 实机验收](../../../Document/tasks/pvp-duel/verification/acceptance-review-20261126.md)。复用覆盖限已验收匹配，原生旧通知及其他触发仍待证。
