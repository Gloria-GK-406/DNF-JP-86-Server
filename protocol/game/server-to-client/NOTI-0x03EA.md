# NOTI `0x03EA` `SAO_CLEAR_REWARD`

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
| Type | `0x03EA` | 同上 |
| 名称 | `SAO_CLEAR_REWARD` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 6   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x20]` |
| 4 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x24]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00A15850` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 正常读取路径

**ClientStatic / Confirmed。** 地址均为 VA，绑定 `ClientEvidence/binaries/DNF.unpacked-b1-debug-ca7eca4e.exe`，
SHA-256 `CA7ECA4E7A3701B7FC8E259115AEB28502778A33DF73EED3D501DDEEAE388D14`。处理器 `0x00E15850` 的可见主路径如下。

| 顺序 | 字段 | 读取与消费证据 |
|---|---|---|
| 1 | `u32`、`u16` | `0x00E158E6/EF` 读入局部 `-0x20/-0x24`。主路径未见再次取用这两个局部，发送侧含义未知。 |
| 2 | 八槽。每槽 `u8 count`，接 `count × (u32 itemId, u32 amount)` | `0x00E15A46/69/72` 读取，普通结算面板以 `kind=0` 添加到相应槽。特定 UI 分支在 `0x00E15A96` 转交另一个界面。 |
| 3 | `u32` 费用物品 ID、`u16` 费用数值 | `0x00E15AC4/CD` 读取。`0x025EF3B0` 写 `panel+0x7AC`，`0x025EF2E0` 写 `panel+0x660`。 |
| 4 | 八槽。每槽 `u8 count`，接 `count × (u32 itemId, u32 amount)` | `0x00E15AF6/B09/B12` 读取，`0x00E15B27` 以 `kind=3` 添加到付费牌容器。 |

可见读序长度是 `28 + 8 × 两组全部 count 之和`。两组共 16 个计数字节。
奖励对的第一个数进入 `0x025F8DC0` 的物品查询 `0x00EE9BF0`，第二个数在 `0x025F8ED9..0x025F8EDD` 写入表现条目的数量。
`0x025EF2D0` 固定面板列数为 4。普通面板的 kind 可与 [NOTI 0x0023 实机证据](NOTI-0x0023.md#实机证据2026-09-02)对照。

费用检查 `0x025EF3F0` 在 ID 为正时，用 `0x016EF410` 查持有对应物品并与费用比较。
ID 为 0 时，正费用可通过这层检查。界面 `0x025F06F5..0x025F0782` 检查 SAO 标志并绘制该数值。
这一段提供报价消费和显示证据。服务器扣除资产、失败回执及持久化需要独立证据。

## 接收条件与待补证据

**ClientStatic / Confirmed。** `0x00E158F4..0x00E1599B` 要求结算模块及相关状态对象已经存在，
且 `0x0163E1E0` 返回 `0x0B`，否则跳过奖项解析。两组数据写入结算 UI，尾部调用
`0x025F21B0` 刷新。同一个面板也被 `NOTI 0x0023` 调用。两帧到达顺序和共存方式待取证。

[CMD 0x0045](../client-to-server/0x0045.md)、[0x0046](../client-to-server/0x0046.md)、
[0x0047](../client-to-server/0x0047.md) 的结算构包点提供取样位置。
`0x0047` 的两处已读构包点分别发送二字节免费牌形状及带特殊门槛的一字节形状。
后一处在 `0x0046` 应答处理器内。当前本服普通结算的 SAO 下排点击已采到
[CMD 0x0047 `02 00`](../client-to-server/0x0047.md#艾恩葛朗特下排点击)。
专属牌面启用后的确认请求、该通知的完整实帧、拒绝界面和发奖顺序待补。

[内容与取样步骤](../../../Document/tasks/a21-followup-159/evidence.md) · [既有指令摘录](../../../Document/evidence/sao-client-static-20261014.txt)
