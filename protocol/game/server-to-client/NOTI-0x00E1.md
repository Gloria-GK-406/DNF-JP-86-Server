# NOTI `0x00E1` `ITEM_LIMIT_EDITION_INFO`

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
| Type | `0x00E1` | 同上 |
| 名称 | `ITEM_LIMIT_EDITION_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 2 + n×62   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| **重复组 g1 ×n** |  |  | *以下字段按运行时计数重复；其后字段的偏移随重复次数变化* |  |  |
| &nbsp;&nbsp;↳&nbsp;0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| &nbsp;&nbsp;↳&nbsp;4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| &nbsp;&nbsp;↳&nbsp;8 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |
| &nbsp;&nbsp;↳&nbsp;12 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 3]` |
| &nbsp;&nbsp;↳&nbsp;13 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| &nbsp;&nbsp;↳&nbsp;17 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x18]` |
| &nbsp;&nbsp;↳&nbsp;21 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x1c]` |
| &nbsp;&nbsp;↳&nbsp;25 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x20]` |
| &nbsp;&nbsp;↳&nbsp;29 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x24]` |
| &nbsp;&nbsp;↳&nbsp;33 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x28]` |
| &nbsp;&nbsp;↳&nbsp;37 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x2c]` |
| &nbsp;&nbsp;↳&nbsp;41 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 4]` |
| &nbsp;&nbsp;↳&nbsp;42 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x30]` |
| &nbsp;&nbsp;↳&nbsp;44 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x34]` |
| &nbsp;&nbsp;↳&nbsp;46 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x38]` |
| &nbsp;&nbsp;↳&nbsp;50 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x3c]` |
| &nbsp;&nbsp;↳&nbsp;54 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x40]` |
| &nbsp;&nbsp;↳&nbsp;58 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x44]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D61130` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00E1）

**ClientStatic / Confirmed**。RVA `0x00D88BDD` 注册接收器 `0x00D61130–0x00D612CE`。正文先读 `u8 subtype`、`u8 count`。子类型 `0` 循环读取每行 62 字节，子类型 `1` 每行 4 字节，其他值读头部后返回。两类数据行都只读到栈上。逐行调用的 RVA `0x0246AF20` 对已存在的文件流执行刷新，底层为 `0x02867279 → 0x02867157 → 0x028670EF`。本接收链没有把行写入商品状态、界面列表或 PVF 查询。

**ClientStatic / Confirmed**。子类型 `0` 首次进入时，RVA `0x00D61163–0x00D61196` 查询 `dstr.dat` 字符串 `46028`，发送系统聊天提示并置全局标志。零行也触发此检查。ClientStore 的 dev/release `dstr.dat` SHA-256 均为 `da151f228267746221f13f598a388479266a8abf21a0ab542e62753eb5df43d7`。`FILE` 资源 `0x68` 的日文为「ポイントショップで限定販売イベントが進行中です。」。归档 loader `0x024C146E–0x024C147F` 的可见分支选择 `0x66` 或 `0x6A`，实际提示语言待实机确认。

**CurrentImplementation**。服务端对照 `d949b066c`。点券商城成交接 CMD `0x0040`，当前拒绝限购商品声明。普通 NPC 的 `[daily purchase limit]` 经普通购买错误码 `0x85` 表达。加百利个人货单使用 NOTI `0x0118`、成交使用 CMD `0x0128`，见[实机记录](../../../Document/tasks/gabriel-secret-shop/user-test.md)。如日后恢复此类点券活动，商品供给仍须另查。现无 `0x00E1` 登记抓包。

静态镜像为 `ClientEvidence/binaries/DNF.unpacked-b1-full-e5a34bbf.exe`，SHA-256 `e5a34bbfcf5f7da99a71cbe6c4a7d10dd8ed700c68059f2c7ddafa3f141c0ee8`，基址 `0x00400000`。
