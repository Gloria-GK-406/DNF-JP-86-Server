# NOTI `0x02A8` `DISCONN_DUNGEON_INFO`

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
| Type | `0x02A8` | 同上 |
| 名称 | `DISCONN_DUNGEON_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 9   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| 8 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00331590` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

本协议尚无观察记录。取得样本后按 `<type>-<日期>-<序号>.hex` 存入同级 `samples/`，
并在此说明产生它的客户端动作。证据规则见 [evidence.md](../../evidence.md)。

## A21 重入提示

ClientStatic（Confirmed）。`0x00731590–0x007316CC` 依次读 `u32, u32, u8`。首项经 `0x019E8670` 从 [NOTI 0x0009](NOTI-0x0009.md) 使用的队伍表找对象。窗口尚未打开时，须有该对象且 `0x019E6D50` 算出的空位数为正，才能打开窗口 `0x22`。`0x019E6D50` 用队伍容量减去八个槽中非空的数量。`0x009C6E20` 将前两项分别存入 `+0x1B0`、`+0x1B4`，`0x00A26960` 将尾字节写到 `+0x1B8`。取消请求回送首项。 [CMD 0x02E1](../client-to-server/0x02E1.md)

ClientStatic（High）。尾字节进入 `0x009C84D0` 的窗口状态分支。第二个 `u32` 的业务值、尾字节取值和实际发帧时序为 Unknown。确认请求的副本定义 ID 来自队伍对象。 [确认构包与适用范围](../client-to-server/0x02E0.md#a21-重入确认的静态路径)
