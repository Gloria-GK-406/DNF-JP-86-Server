# NOTI `0x03D2` `WEDDING_DIVORCE`

## #421 原生离婚通知（ClientStatic）

RVA `00895A50..00895B04` 的直接读取为单个 `u8`，值 5、6、7 分别选择 dstr `0x11C4A` 退婚批准、`0x11C4B` 离婚批准、`0x11CDD` 协议离婚达成。随后关闭窗口 `0x1C5`，用该值和初始化的空快照字段调用婚姻 manager 更新函数 `00895290`。原状态为 1..4 且新状态为 5..7 时进入 `00894790`。清理分支会将已找到的配偶对象的阶段和戒指缓存清零（`008947E7..00894816`），将本地角色的婚房装饰缓存清零，并重跑属性刷新（`00894925..00894951`）。这些是客户端本地效果，直接读取和分支为 Confirmed。

**CurrentImplementation。** 主线无该 NOTI 的生产注册及已婚解除事务。完整线上长度、双方在线时的库存／关系／任务与离场线序、离线方重登反馈和第三方清除都待实帧。金币及持久化资产待核对 [原生离婚入口](../client-to-server/0x03F0.md#421-已婚解除的原生请求clientstatic) 和 [#421 任务契约](../../../Document/tasks/a21-followup-421/TaskContract.md)。

绑定镜像 SHA-256 `6BD2746DA3858E6F29B3E2D386AF4938056269BAD6C9FFF9455E133E7D953507`。[定向反汇编](../../../Document/outputs/marriage-housing-20261018/a21/handlers-disassembly.txt) · [客户端文本](../../../Document/outputs/marriage-housing-20261018/a21/dstr-housing.txt)。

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
| Type | `0x03D2` | 同上 |
| 名称 | `WEDDING_DIVORCE` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 1   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00895A50` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

本协议尚无观察记录。取得样本后按 `<type>-<日期>-<序号>.hex` 存入同级 `samples/`，
并在此说明产生它的客户端动作。证据规则见 [evidence.md](../../evidence.md)。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
