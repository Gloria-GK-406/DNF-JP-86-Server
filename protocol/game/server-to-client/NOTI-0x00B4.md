# NOTI `0x00B4` `ONE_DAY_LETHE_INIT`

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
| Type | `0x00B4` | 同上 |
| 名称 | `ONE_DAY_LETHE_INIT` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 2   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x406]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x405]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D67A10` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00B4）

**ClientStatic / Confirmed**。A21 登记 RVA 镜像 SHA-256 `C85A7AE834F6FC32F5AF69026690908D6A0D15C80F9DEAAEB91AE8D3AA3C9BBB`，基址 `0x00400000`。注册 RVA `0x00D88ADA–0x00D88AE6` 指向 `0x00D67A10`。RVA `0x00D67A2C/0x00D67A41` 各读一个 `u8`。首值 1 显示契约到期与保留最后确定技能状态的文案 `0x11606`；首值 2 以第二字节格式化 `0xB41B` 的技能栏位保存文案。两支在 `0x00D67AD9` 打开消息框。

**ContentStatic**。日文 DSTR `0x94F4/0x94F5` 提示技能初始化成为基本系统后停售遗忘之契约及技能确定券，在 RVA `0x01F8AF05/0x01F8AD8B/0x01F8AFCB` 仍有界面引用。type `0x21` 资格另经选角权益、[`NOTI 0x0042`](NOTI-0x0042.md) 增量及剩余期限处理。

**CurrentImplementation（`86259f8a9`）**。本服有通用权益投影和普通洗点，未见 `0x00B4` 发送或专用技能快照及到期处理。待确认目标内容有无可获得或存量有效的契约，再以自然触发记录关联此通知与技能页变化。
