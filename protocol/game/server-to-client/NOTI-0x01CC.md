# NOTI `0x01CC` `JUMPING_CHARACTER_INFO`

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
| Type | `0x01CC` | 同上 |
| 名称 | `JUMPING_CHARACTER_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 4   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x465]` |
| 1 | 2 | `u16` | unknown | — | 接收指令，取自 `[0x3a3b81c]` |
| 3 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x46d]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00DD9990` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 活动建角资料

**ClientStatic / Confirmed。** 以 [#525 的 A21 RVA 镜像](../../../Document/tasks/a21-activity-525/README.md#取证来源)复核，
handler `0x00DD9990` 的直接读路径为：

```text
u8 flag
u16 entryCount
repeat entryCount:
  u8 key
  dstring first
  dstring second
```

`0x00DD9A11` 将首字节写入 VA `0x03A3B81C`。`0x00DD9A2E` 与 `0x00DD9B8C` 使用
同一 `u16` 控制循环。每行先读键，再调用两次字符串 helper（`0x00DD9A6D`、
`0x00DD9A9A`），最后向编号 `5` 的客户端对象追加一行。helper `0x0234FCB0` 调用
`0x0234FC10`，后者先读 `u32` 字节长度，有效非空字符串再读相应数量的字节。两处调用的
客户端缓冲上限参数均为 `0x104`。空表分支会清空对象的列表。

**ClientStatic / High。** 创建界面路径 `0x00EA3A4C` 查询同一编号与类型的对象，
`0x00EA3A74` 取得其列表供界面使用。首标志的业务含义、行键与两个字符串的含义，
以及通知发送时机与账号资格消耗仍为 **Unknown**。尚无本活动的 A21 双向实帧。
