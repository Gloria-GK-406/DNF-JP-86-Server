# NOTI `0x01CE` `PVP_MATCH_INFO`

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
| Type | `0x01CE` | 同上 |
| 名称 | `PVP_MATCH_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 11   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0x14]` |
| 2 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 3 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| 5 | 2 | `u16` | unknown | — | 接收指令，取自 `[ebp - 0xc]` |
| 7 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 0x10]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00C750A0` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x01CE）

**ClientStatic / Confirmed**。A21 handler RVA `0x00C750A0` 在 `0x00C750AB/B6/BF/C8/D1` 依次读取 `u16/u8/u16/u16/u32`，共 11B。首字段经 `0x015E2EF0` 传给 `CNUserManager::getUser`。余项经 `0x015DACA0` 保存于用户对象 `+0x4EC/+0x4F0/+0x4F4/+0x4F8`。`0x00C287D9/0x00C32261` 将 `u8+1` 代入 DSTR `0x57EC`「%d阶段精通」，`0x01389508/0x0138972C` 用两个 `u16` 除以 `MatchingMode.etc` 阶段表值绘制进度条。末项业务含义待证。

**ClientStatic / Confirmed**。本人有旧快照且 `0x0123E260` 状态检查通过时，`0x00C74FB0 → 0x021D5F00 → 0x00C767B0` 将旧、新快照交给升降展示。斗兽场结果窗口也调用刷新函数 `0x00C76750`。[NOTI `0x0260`](NOTI-0x0260.md) 和 [NOTI `0x0262`](NOTI-0x0262.md) 各写独立状态。

**CurrentImplementation / High**。本地已获取的主线 `5fdebb56d` 无本号。当前报名、预加载及完成、战绩和斗兽场结算均未填该精通快照。[已有 A21 决斗实机记录](../../../Document/tasks/pvp-duel/verification/acceptance-review-20261126.md) 覆盖普通和巅峰模式。dev 的 `etc/matchingmode.etc` 将最强者战与最强者擂台设为 `off`，相关结算资源仍被斗兽场复用。启用本通知的现行模式仍待原生样本，重点对照 `0x002F`、`0x0262` 和精通界面变更。
