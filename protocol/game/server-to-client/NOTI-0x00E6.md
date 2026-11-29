# NOTI `0x00E6` `ASK_LEAVE_PARTY`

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
| Type | `0x00E6` | 同上 |
| 名称 | `ASK_LEAVE_PARTY` | upstream NotiPacketType |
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
| handler 入口 | `0x00D475A0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00E6）

**ClientStatic / Confirmed**。RVA `0x00D5FA27–0x00D5FA33` 注册 `0x00D475A0`。接收器读取一个 `u8`，在本次追到的路径交给 `0x022D20F0` 后无其他正文读取。该函数检查队伍谓词 `0x015E3DF0`，成立时打开 QuickConfirm `0x263`。选择值 `1` 使用 DSTR `0x4AF5`，表示加载超时被移出决斗，随后询问是否等待队伍结束。值 `2` 使用 `0x4AF6`，原因改为网络不稳。其余值沿用初始空正文。窗口也传入 `0x5307`「脱退」。

**ClientStatic / Confirmed**。回调表 RVA `0x031E14EC` 首槽指向 `0x022D11F0`。QuickConfirm 同意等待返回 `0`，回调保留队伍。取消等待返回 `1`，走 `0x01607BF0` 再查队伍，随后于 `0x01607C04` 发空正文 C2S CMD `0x000D`。「脱退」文字的具体控件槽尚未单独定位。普通队伍主动离队已有独立的 [CMD `0x000D` 实机记录](../client-to-server/0x000D.md#L54)。

**ContentStatic / High**。当前 `dstr.dat` SHA-256 `da151f228267746221f13f598a388479266a8abf21a0ab542e62753eb5df43d7`，`FILE/102/1042` 的两条注释都指向城镇决斗，`FILE/104/1042` 的日文明确描述队伍决斗。实际发帧频道与势力战内部是否复用仍待证，未找到登记原帧。静态反汇编使用登记 b1 镜像，基址 `0x00400000`，SHA-256 `e5a34bbfcf5f7da99a71cbe6c4a7d10dd8ed700c68059f2c7ddafa3f141c0ee8`。
