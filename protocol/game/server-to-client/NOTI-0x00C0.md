# NOTI `0x00C0` `SERVER_MESSAGE_INFO`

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
| Type | `0x00C0` | 同上 |
| 名称 | `SERVER_MESSAGE_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 3   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x406]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x405]` |
| 2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0x40a]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D60EB0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00C0）

**ClientStatic / Confirmed**。A21 登记 RVA 镜像 SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`，基址 `0x00400000`。RVA `0x00D88B24–0x00D88B32` 登记 `0x00D60EB0`。正文读取 `u8` 操作、`u8` 数量及重复的 `u8` 留言位、两个 DString。RVA `0x013508CC` 的城镇对象以两段文本格式化留言与署名，另一对象在 `0x01EB34FC` 取首段。

原生对象交互构造 `CMD 0x00DB`，成功可以按留言位打开窗口 `0x165`；窗口在 RVA `0x020CD20E` 发送 `CMD 0x00DA`。DSTR `0xA4A7` 是留言泡泡输入窗。

**ContentStatic / CurrentImplementation**。dev PVF 保留亚洲争霸赛道具 `2680332` 和女枪手活动水笔 `2680692`，以及活动留言配置。当前可获得来源或原生对象启用仍待证。本服 `86259f8a9` 无此通知和相关查询、提交，普通文本公告是独立路径。
