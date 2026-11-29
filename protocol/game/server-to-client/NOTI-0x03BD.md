# NOTI `0x03BD` `MONSTER_CATCH`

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
| Type | `0x03BD` | 同上 |
| 名称 | `MONSTER_CATCH` | upstream NotiPacketType |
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
| 0 | 1 | `u8` | unknown | — | 接收指令，取自 `[ebp - 1]` |
| 1 | 4 | `u32` | unknown | — | 接收指令，取自 `[ebp - 8]` |

`可能含义` 为 `unknown` 表示**字段边界已确定但含义无证据**——这类未知靠实机改值做差分即可解决，与上面的「结构未知」不是一回事。

## 定位

| 项 | 值 |
|---|---|
| handler 入口 | `0x00D47FF0` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x03BD）

**ClientStatic / Confirmed**。RVA `0x00D5FE01–0x00D5FE0F` 注册 `0x00D47FF0`。`0x00D47FFC` 读 `u8 result`，恰为 1 才在 `0x00D4800E` 再读 `u32 monsterTemplateId`，分别消费 1 或 5 字节。仅模板 `61733` 经 `0x00A53B80 → 0x00C7EC90` 触发任务 `20703` 的 [CMD 0x0021](../client-to-server/0x0021.md) 普通任务回报，无角色抓动作或背包写入。两份登记镜像指令一致。

**ContentStatic / CurrentImplementation**。两套 PVF 的 `event/chn_event/chn_ghostseria.evt` 配对幽灵赛丽亚 61733、每日任务 20703、罗网 10002130。任务要求捕获三次，罗网对象 12081 无伤害、仅配这一捕获目标。upstream 道具到期 2013-09-03，dev 说明仍写删除日期，索引未见普通静态摆放。已获取主线 `c17afb271` 无本通知，普通狩猎另有规则。ServerS4A21 与第三方同版只见枚举，归档未定位本号实帧。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
