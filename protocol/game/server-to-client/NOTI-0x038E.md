# NOTI `0x038E` `EVENT_CHANGE_CLASS`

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
| Type | `0x038E` | 同上 |
| 名称 | `SP_TEAM_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 12   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x241]` |
| 1 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 4]` |
| 5 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x260]` |
| 7 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 4]` |
| 8 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x2a8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00C6F640` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x038E）

**ClientStatic / Confirmed**。RVA `0x00C6FAF3–0x00C6FB06` 注册 `0x00C6F640`。正常正文 `u8 teamCount + teamCount × (u32 teamId,u16 teamValue,3 × (u8 serverGroup,u32 unused,dstring name))`，共 `1 + 33 × teamCount + Σ nameBytes` 字节。`0x00C6F784` 的成员 dword 读后即弃。首字节和名字共同用于查 `CNUser+0x374`，服务器组语义为 High。队伍 u16 显示为数值，量纲待证。

**ClientStatic / Confirmed**。`0x00C6F699–0x00C6F6D3` 先清登记树，再逐队经 `0x00C6F4E0` 插入。窗 `0x48` 已开时逐队刷新，空表只清登记树。`TheStrongestEnrollWindow.xui` 和日文 DSTR `0x8E4C` 对应最強者戦 PT 情报。注册簇关联 [CMD 0x0262](../client-to-server/0x0262.md) 的登记。关键指令两登记镜像一致。

**ContentStatic / CurrentImplementation**。dev 和 upstream 均保留窗口，最强者战和接力均配置为 off。已获取主线 `c17afb271` 未接，ServerS4A21 仅见枚举，归档未定位本号实帧。
