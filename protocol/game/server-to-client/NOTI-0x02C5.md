# NOTI `0x02C5` `GUILD_SUPPORT_CHARAC_RENT_INFO`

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
| Type | `0x02C5` | 同上 |
| 名称 | `GUILD_SUPPORT_CHARAC_RENT_INFO` | upstream NotiPacketType |
| 身份说明 | notification (server push only) | 普查 |

## Body

**状态：布局部分可得** — 已读出部分字段，但存在下列因素使其不完整。

原因：handler 的调用图上有跟不下去的地方——间接调用（经函数指针或虚表）、超出跟进深度、或递归重访。取字段可能就发生在跟不到的那一侧，因此本表**可能不完整**。**这不等于「载荷是多态的」**——它只说明静态走到此为止。

```text
BodyLength = 未知（字段集合已知不完整）
已读出字段合计 = 5   ← 下界，不是总长
```

| Offset | Size | Enc | 可能含义 | 置信度 | 证据 |
|---:|---:|---|---|---|---|
| 0 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |
| 4 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x01214320` |
| handler 所在区 | text |
| 注册路径 | forwarder |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

**WireCaptured · Confirmed（v3.3 隔离参照服）**。正文为登记者 `u32` 角色 ID 和 `u8` 剩余可租用次数。样本同一角色依次为 100、99、98，分别对应登记和两次成功租用。候选实现在名单后按登记者发送。

**ClientStatic · Confirmed。** `0x01214333`、`0x0121433E` 依次读 `u32`、`u8`，
按前值查找客户端条目，并将后值写入该条目（`0x01214362`、`0x01214367`）后返回。
已定位处理器消费 5 字节。

**ClientStatic + Reference · High。** 第三方 S4A21 v3.3 的 `GuildSupportPacketBuilder.RentInfo`
发送登记者角色 ID 和剩余**可被租用**次数。用两位角色租用前后比对确认这两个字段，
同时独立观察租客的剩余**可出战**次数。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->

## A21 静态复核（S2C NOTI 0x02C5）

**ClientStatic / Confirmed**。RVA `0x012169A1–0x012169B2` 登记 `0x01214320`，`0x01214333/0x0121433E` 读 `u32 characterId + u8 remainingRentals`，正文固定 5 字节。`0x01214362–0x01214367` 按登记者 ID 在 `controller+0x14` 查找或插入并覆盖次数。 [NOTI `0x02C4`](NOTI-0x02C4.md) 列表末字段写同一缓存。名单绘制在 `0x002B2479` 调 `0x012142B0` 查询，本处理器无独立立即刷新调用。

**参照服发送日志 / CurrentImplementation**。隔离 v3.3 原生操作期间，登记及两次成功租用后均在 `0x02C4` 后发本号，次数为 100／99／98。候选真实 TCP 验证登记后收到 100，租用后 99 有持久化验证。独立客户端入站样本未定位。已获取主线 `38c407fb8` 的 [PR #430](https://github.com/Gloria-GK-406/DNF-JP-86-Server/pull/430) 在选角、名单查询及有效变更后按登记者逐条发，空名单无本号。

**ClientVerified**。隔离候选另验出战、技能显示和租客剩余出战次数 25→24，重登仍为 24。该值走出战回执及租约投影，与本号登记者可租次数独立。 [候选验收](https://github.com/Gloria-GK-406/DNF-JP-86-Server/blob/9412ff7c4/Document/tasks/a21-issue-389/verification.md) 未确认本号独立即时显示。同号 [CMD `0x02C5`](../client-to-server/0x02C5.md) 属地产。
