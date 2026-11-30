# NOTI `0x038F` `HELP_GROWTH`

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
| Type | `0x038F` | 同上 |
| 名称 | `UPDATE_SP_TEAM_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 7   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| 4 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| 6 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00C6F460` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x038F）

**ClientStatic / Confirmed**。RVA `0x00C6FB0B–0x00C6FB1E` 注册 `0x00C6F460`，`0x00C6F46A/73/7E` 读 `u32 teamId + u16 teamValue + u8 removeFlag`，正文固定 7 字节。两份登记 A21 镜像相关指令一致。

**ClientStatic / Confirmed**。标志为零经 `0x00C6DC20` 查 [NOTI 0x038E](NOTI-0x038E.md) 的登记树，命中才在 `0x00C6DC7F` 写队伍数值并刷新已开窗 `0x48`。非零经 `0x00C6F250` 删除整队，刷新并弹 DSTR `0x8E44`「3:3 最强者战队伍信息已变更」，此时 `teamValue` 读后未用。[NOTI 0x0223](NOTI-0x0223.md) 单独更新成员频道。

**ContentStatic / CurrentImplementation**。两套 PVF 的登记窗一致，数值只以 `%d` 显示于控件 `100/200/300`，量纲待证。最强者战及接力均关闭。已获取主线 `c17afb271` 无接线，ServerS4A21 与第三方同版只见枚举，归档未定位本号实帧。
