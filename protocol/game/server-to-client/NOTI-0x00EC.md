# NOTI `0x00EC` `BLACKLIST_PROBLEM_CHILD_TIME`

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
| Type | `0x00EC` | 同上 |
| 名称 | `BLACKLIST_PROBLEM_CHILD_TIME` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 8   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x108]` |
| 4 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x108]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D8F660` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x00EC）

**ClientStatic / Confirmed**。RVA `0x00D8F660–0x00D8F7F5` 使用本地化文案格式化称号剩余时间，随后写入聊天框。日文资源 `21021–21023` 为「街の厄介者」「街の不良」「屈辱の冒険者」。`21674`、`21678`、`21679` 分别用天数、小时数和一小时以内描述称号到期，也说明在此期间被新加入黑名单可能延长。直接从 `content:upstream-ref` 的 `dstr.dat` 资源 `FILE/0x68` 复核，原件 SHA-256 `60E9857773831B341BAE0D490FCAEAF0AF184B9776717E2FCF293E1BC7F92F10`。

**ClientVerified / CurrentImplementation**。普通角色拉黑使用 CMD `0x0076`、`0x0077`、`0x0078` 完成添加、解除和查询，已验收名单、持久化和聊天，见[关系系统验收](../../../Document/tasks/friend-relations/用户测试流程.md#L121)。`d949b066c` 未找到本通知接线。客户端已证用途仅为负面称号到期提示，日服启用、触发和角色或账号归属仍为 **Unknown**。

静态使用登记 RVA 转储，基址为 `0x00400000`，SHA-256 `AAAE24216E0E260AFA528445775E767D104F658FD68FDAD21EC7BB601B9C8A3D`。
