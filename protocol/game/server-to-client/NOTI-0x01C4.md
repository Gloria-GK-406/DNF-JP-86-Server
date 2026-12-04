# NOTI `0x01C4` `SERIAROOM_ANIMATION_DECO_EVENT`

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
| Type | `0x01C4` | 同上 |
| 名称 | `SERIAROOM_ANIMATION_DECO_EVENT` | upstream NotiPacketType |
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
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x0101F450` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（NOTI 0x01C4）

**ClientStatic / Confirmed**。RVA `0x0101F6B5` 注册处理器 `0x0101F450`，在 `0x0101F47E` 只读 `u16 装饰进度`。房间对象存在时，把进度按对象上限截断并写 `[对象 + 0x74]`。`0x0101F4DE` 调 `0x0101F1C0` 刷新动画，后者经 `0x0101F25B–0x0101F272` 逐个显示已达到的阶段，并有完成表现分支。相同消费者也由 [CMD `0x0201`](../client-to-server/0x0201.md) 的成功回执及 `0x0101F742` 的本地场景刷新调用。[NOTI `0x0196`](NOTI-0x0196.md) 对应另一组圣诞八槽。

两份 A21 RVA 镜像 `AAAE2421…`、`C85A7AE8…` 指令一致，镜像基址 `0x00400000`。**70Reference** 的同类进度快照从 VA `0x0827B99A` 发送，NOTI 类型为 `0x01C1`。A21 的真实发包时机、房间受众和活动停用后的清除方式待原帧。[#519 证据及步骤](../../../Document/tasks/a21-activity-519/README.md)

**CurrentImplementation（#519 本地候选）**。有效期内对当前角色投影 `u16` 阶段。背包或聊天用料成功、选角、进入赛丽亚房间、回城及本活动配置刷新时发送至本人。曾配置的活动停用时投影零。真实 TCP 自动回归证实阶段递进、回房与重登复原、角色隔离和关闭后归零。房间动画是否按这些时机刷新由 A21 实机验收。[候选规则与实机步骤](../../../Document/tasks/a21-activity-519/candidate.md)
