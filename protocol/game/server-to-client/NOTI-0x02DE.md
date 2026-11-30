# NOTI `0x02DE` `SCENARIO_MODE_DIFFICULTY_APPEAR`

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
| Type | `0x02DE` | 同上 |
| 名称 | `SCENARIO_MODE_DIFFICULTY_APPEAR` | upstream NotiPacketType |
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
| handler 入口 | `0x00D63160` |
| handler 所在区 | text |
| 注册路径 | batch:batch |


支持客户端 SHA-256：`1F8244D3F7309BBE2FDE4299E1863A894F6B28D5707BF01732980585B20B00DD`

<!-- rks:machine:end -->

<!-- 人工区：重新生成不会触碰本节及其之后的一切内容。 -->

## A21 静态复核（S2C NOTI 0x02DE）

**ClientStatic / Confirmed**。RVA `0x00D8954F–0x00D8955D` 登记 `0x00D63160`，`0x00D63166–0x00D63171` 读唯一 `u8`。状态非 `3` 时归一为布尔写 `CNSelectScenarioDifficulty+0x0C`；状态 `3` 时忽略这个值，按当前基础职业、转职、地区在 `0x00197251 → 0x025C0E60` 查表并尝试排入窗口流程。状态 `3` 的业务名待证，通知字节本身未作为难度设置。

**ClientStatic / Confirmed**。UI 更新 RVA `0x01F1CB77–0x01F1CB8C → 0x00198820` 推进窗口 `0x12D` 的 NPC 对话。玩家选择 `0/1` 后在 `0x00198993–0x001989C0 → 0x00F7FA90` 写本机配置 `0x2B` 并保存。RVA `0x012691DF–0x012691F6` 加载 `Etc/ScenarioDifficulty.etc`。dev 和 A21 参照两表均有 504 条、9 个地区，文案说明简单／困难及设置可改。地区 `22` 的 DGN `156` 蘑菇庄园有两档剧情和任务 `1814–1816`。

**CurrentImplementation**。已获取主线 `8bc0f5a7b` 未发本通知，ServerS4A21 只有枚举。普通地下城难度许可走 [NOTI `0x0005`](NOTI-0x0005.md)。同号 [CMD `0x02DE`](../client-to-server/0x02DE.md) 为独立伤害统计。现行原生发帧阈值和选择后实际进图结果待核。

## 待实机补全

- [ ] 字段真实含义（把上表中的 `unknown` 逐个换成有证据的结论）
- [ ] 用真实样本校验 `BodyLength` 规则是否闭合

## 逆向工作日志

<!-- 走过的死胡同也要写：它能避免下一个人重复同样的尝试。 -->
