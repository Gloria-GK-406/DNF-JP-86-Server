# NOTI `0x01CD` `MATCHING_COMPLETE`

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
| Type | `0x01CD` | 同上 |
| 名称 | `MATCHING_COMPLETE` | upstream NotiPacketType |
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
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xe]` |
| 1 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 0xd]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00A41A50` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01CD）

**ClientStatic / Confirmed**。RVA `0x00A41A7B/86` 分别读 `u8`，`0x00A41AD2/D8` 存匹配状态 `+0x14/+0x18`。对照 CMD [`0x0209`](../client-to-server/0x0209.md) 成功分支 `0x00A426E5–0x00A42799` 与取消请求 [`0x020A`](../client-to-server/0x020A.md) 的 `0x00A3FD11–0x00A3FD2E`，字段为匹配范围／组与玩法类别。

**ClientStatic / Confirmed**。RVA `0x00A41B19` 分派事件 2，综合匹配控制器 `0x00E13AE5/EC` 注册监听，虚表入口 `0x00E0FA80` 处理事件时在 `0x00E0FB71` 调用 `0x00E0F800`。空体 [NOTI `0x01FA`](NOTI-0x01FA.md) 在 `0x00E0F8EB` 跳入该函数。共享处理访问对阵和加载窗口 `0x4C/0x4D`、大厅窗口 `0x0F`，更新完成状态。同号 [C2S CMD](../client-to-server/0x01CD.md) 独立用于角色状态回报。

**CurrentImplementation / ClientVerified**。本地已获取的主线 `5fdebb56d` 用 `0x01FA` 与 `0x011A`、准备、房间状态和开战通知收尾。既有记录覆盖普通 1vs1、擂台和巅峰王者战，现行这些模式归为复用已覆盖。[决斗验收](../../../Document/tasks/pvp-duel/verification/acceptance-review-20261126.md) · [擂台及练习实机](../../../Document/tasks/pvp-duel/练习决斗设计.md)

**Unknown**。dev 资源的综合匹配与另列的频道或僵尸匹配定义不足以把本号绑定到某一独立模式。历史路径仍需合法原生实帧，以确认入口、字段值和与 `0x01FA` 的先后关系。
