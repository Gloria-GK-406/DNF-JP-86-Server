# NOTI `0x048A` `FISHING_EVENT_ATTENDANCE`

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
| Type | `0x048A` | 同上 |
| 名称 | `FISHING_EVENT_ATTENDANCE` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 6   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 6 | `bytes` | unknown | — | 接收指令，取自 `[ebp - 3]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x002676A0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核

**ClientStatic / Confirmed（结构）**。RVA `0x002676BC` 读取 6B，`0x002676F1–0x0026770E` 依次向 `0x352` 窗口应用偏移 0 的 `u8` 状态、偏移 5 的 `i8` 阶段索引、偏移 1 的 `u32` 计时值。`0x002CA8B0` 使用鱼饵就绪提示的 DSTR `0x12B8B`。`0x002CBD2A` 跳过负索引，`0x002CBD32` 将 3 及以上夹至 2。`0x002CA906` 将计时值乘以 1000 后从本阶段窗口计时量扣除，**High** 为本段已过秒数。状态枚举及实际刷新、领取时序待证。

[CMD 0x04B0](../client-to-server/0x04B0.md) 的成功应答可以更新同一窗口。使用 [0x01B2 复核](../client-to-server/0x01B2.md#a21-静态复核c2s-cmd-0x01b2) 的登记镜像及 dev DSTR。本链暂无归档实帧和实机确认。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->

## #95 原生在线制饵候选

**CurrentImplementation。** 跟随进世界活动表，活动刷新及阶段刚完成时下发 `u8 ready + u32 stageElapsedSeconds + i8 stage`。阶段 0/1/2 分别对应 PVF 的 900/900/1800 秒；`ready=1` 为领取状态，三档已领取用 `stage=-1, ready=0`。客户端 `0x002CA8A0` 写入就绪位并按非零弹提示，`0x002CA980` 按该位切换控件。客户端静态、服务端 TCP 已验，原生图标、渲染及收工画面待实机。[原生验收](../../../Document/tasks/a21-activity-95/native-ui.md)
