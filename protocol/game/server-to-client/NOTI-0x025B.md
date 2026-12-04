# NOTI `0x025B` `SEQUENTIAL_DUNGEON_INFO`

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
| Type | `0x025B` | 同上 |
| 名称 | `SEQUENTIAL_DUNGEON_INFO` | upstream NotiPacketType |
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
| 0 | 4 | `u32` | 顺序副本（安徒恩普通征服序列）的配置 key ConfigKey | Confirmed | 上游 Network/Builders/Dungeon/DungeonNotificationBuilder.cs:318 BuildSequentialDungeonInfo 第一个 WriteInt32(configKey)；调用点 Network/Handlers/Dungeon/AntonNormalConquestNotificationSender.cs:45-49 传 state.Sequence.ConfigKey，取自 `[ebp - 8]` |
| 4 | 1 | `u8` | 该序列的当前进度序号 ProgressIndex | Confirmed | 上游 DungeonNotificationBuilder.cs:319 WriteByte(progressIndex)；调用点 AntonNormalConquestNotificationSender.cs:48 传 state.ProgressIndex，取自 `[ebp - 1]` |
| 5 | 4 | `u32` | 路线掩码 routeMask；上游恒写常量 0 | High | 上游 DungeonNotificationBuilder.cs:320 WriteInt32(routeMask)；AntonNormalConquestNotificationSender.cs:12 const int SequentialRouteMask = 0，:49 传该常量，取自 `[ebp - 0xc]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D62630` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- rks:a12:begin -->

> **本区结论得出于 A12 客户端**（SHA-256 `F78F0AEA…`），**A21 上尚未复核**。
> 按迁移规则，本协议在 A21 上重做完成后整区删除；在那之前它是脚手架，不是 A21 的记录。
> 迁移状态见[协议清单](../../catalog.md#a12-内容的退场)。

## 实测字段表（运行时读取跟踪）

客户端**实际**读取这条协议的方式，由运行时读取跟踪测得（做法见 [game-receive](../../patterns/game-receive.md#四个原语是唯一出口)）。

**本节优先于机器区的 Body 表。** 机器区那张表由静态走图产出，在 S→C 上普遍止步于打包区，给出的是下界；载荷多形时它只描述其中一形，却读起来像描述了整条协议。本节是实测，但**只给边界，不给含义**——`含义` 一列留给人填，偏移已确证之后用实机改值做差分是最便宜的填法。

### 形状 body 9 字节

| Offset | Size | Enc | 读取者 RVA | 实测值 | 含义 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | `0x0090ED7F` | 0 | — |
| 4 | 1 | `u8` | `0x0090ED8A` | 0 | — |
| 5 | 4 | `u32` | `0x0090ED93` | 0 | — |

读取 3 次，消费到偏移 **9**。


## 证据与样本

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

观察记录见上方「实测字段表」，其证据是归档的运行时读取跟踪
[read-trace-20260817-entry-batch](../../patterns/data/traces/read-trace-20260817-entry-batch.log)。
尚无单帧 hex 样本；取得后按 `<type>-<日期>-<序号>.hex` 存入同级 `samples/`。

## 服务端实现映射

原 A12 观察见上方字段表。现行服务端映射见下方。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->

<!-- rks:a12:end -->

## 圆桌骑士进度

**CurrentImplementation。** `SequentialDungeonInfoMessage` 通过 `0x025B` 写入
`u32 sequenceKey + u8 progress + u32 0`。按 [CMD 0x035D](../client-to-server/0x035D.md)
的请求组号回传对应路线，也在圆桌次数或通关记录变更后投影。发包注册继续支持登录历史使用的同号九字节消息。
自动演练检查普通竞技场结算前后组 `106` 的进度字节从 `0` 变为 `1`。公会组 `109` 的 UI
消费和原生字段语义待实机。[活动及测试](../../../Document/tasks/a21-activity-512/README.md)

## 三国活动副本（#506）

**CurrentImplementation。** 复用 A21 静态普查得到的 9 字节形状，依次写 `u32 108`、`u8` 普通线连续通关关数（0–2）、`u32` 当日四图通关掩码（低四位依次对应 `4115–4118`）。三国形状映射参考第三方 v3.3 的 `ThreeKingdomNormalProgressService.BuildState`。答复 [CMD 0x035D](../client-to-server/0x035D.md#三国活动副本506)，活动开放时也随角色次数投影发送。现有登录兼容帧仍保留其调用方式。顺序查询及通关后的帧由自动演练检查，原生菜单如何应用掩码待实机确认。
